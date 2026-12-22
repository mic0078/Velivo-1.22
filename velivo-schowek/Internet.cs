using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoSchowek
{
    // 🌍 Velivo Schowek poza domem: każdy komputer w domu sam otwiera port w routerze (UPnP, 41941–41949 → 41914 tego komputera),
    // komputery w domu wymieniają adresy („jestem”: adres internetowy + port + nazwa domu), laptop poza domem łączy się sam (wszystkie adresy naraz).
    // Komputer poza domem (za cudzym routerem) trzyma 2 połączenia „zwrotne” – przez nie komputer w domu pobiera od niego pliki. Szyfrowanie to samo co w domu.
    static class Internet
    {
        const int FilmyPort = 41940;
        internal const int PortOd = 41941, PortDo = 41949;   // 41940 = Velivo Serwer filmów (stały adres domu:41940) - Schowek go nie zajmuje
        internal static int Port; internal static string IpZew;
        internal static volatile string Stan = Tr("sprawdzam router…"); internal static volatile bool Otwarty;
        static string PlikUrz => Path.Combine(Log.Dir, "urzadzenia.json");
        // nazwa domu: wpisana tutaj, a gdy pusta - ta, którą zna Velivo (wspólna pamięć modułów); zapis trafia też do wspólnej pamięci
        internal static string Dom { get { var d = Czysty(Ustawienia.Get_("dom")); return string.IsNullOrEmpty(d) ? Czysty(Velivo.VelivoWspolne.Get("Dom")) ?? "" : d; } set { var c = Czysty(value) ?? ""; Ustawienia.Put("dom", c); if (c.Length > 0) Velivo.VelivoWspolne.Put("Dom", c); } }
        // 🤝 wejście przez port serwera Velivo na tym komputerze (sprawdzone połączeniem): bez własnego portu w routerze
        internal static volatile bool PrzezVelivo;
        static string HostDomu => Dom.Length > 0 ? Dom : IpZew ?? Velivo.VelivoWspolne.Get("IpDomu");
        // nazwa domu z wpisu: bez http://, ścieżki i portu (port dokłada program); null = to nie jest nazwa ani adres
        internal static string Czysty(string v)
        {
            v = (v ?? "").Trim().ToLowerInvariant(); if (v.Length == 0) return "";
            v = Regex.Replace(v, @"^[a-z]+://", ""); int i = v.IndexOf('/'); if (i >= 0) v = v.Substring(0, i); i = v.IndexOf(':'); if (i >= 0) v = v.Substring(0, i);
            return v.Length < 120 && Regex.IsMatch(v, @"^[a-z0-9]([a-z0-9\-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9\-]*[a-z0-9])?)+$") ? v : null;
        }
        // ✅ sprawdzenie słowami: czy nazwa istnieje, czy wskazuje na dom i czy przez nią (z internetu) dochodzi się do TEGO komputera
        internal static (bool ok, string tekst) Sprawdz(string wpis)
        {
            if (SprawdzVelivo()) return (true, Tr("✅ Działa przez port serwera Velivo – ") + HostDomu + ":" + Velivo.VelivoWspolne.SerwerPort() + Tr(" prowadzi z internetu do tego komputera (sprawdzone połączeniem). Własny port w routerze niepotrzebny."));
            var w = SprawdzWprost(wpis); if (w.ok) return w;
            if (Posrednik() is string pn) return (true, Tr("✅ Działa przez ") + pn + Tr(" – z internetu dochodzi się do tego komputera przez ") + pn + Tr(" (sprawdzone połączeniem). Własny port w routerze niepotrzebny."));
            return (false, w.tekst + Czemu());
        }
        // dlaczego nie zadziałały drogi automatyczne - słowami, z tym, co zrobić
        static string Czemu()
        {
            var l = new List<string>(); int vp = Velivo.VelivoWspolne.SerwerPort();
            l.Add(vp == 0 ? Tr("Velivo na tym komputerze nie podało sprawdzonego portu serwera – zaktualizuj Velivo i w oknie 🌍 Rozmowy poza domem kliknij „Zapisz i sprawdź”") : Tr("port serwera Velivo ") + vp + Tr(" nie przekazał połączenia – zaktualizuj Velivo na tym komputerze"));
            var stare = Siec.Stare.Select(u => u.Nazwa).ToList(); var zPortem = Siec.Urzadzenia.Values.Where(x => (DateTime.UtcNow - x.Lan).TotalSeconds < 50 && x.Adresy.Count > 0).Select(x => x.Nazwa).ToList();
            l.Add(stare.Count > 0 ? Tr("przez ") + string.Join(", ", stare) + Tr(" się nie da – ma starszą wersję Schowka, zaktualizuj") : zPortem.Count > 0 ? Tr("przez ") + string.Join(", ", zPortem) + Tr(" nie przeszło – zaktualizuj tam Schowek") : Tr("żaden mój komputer w domu nie ma otwartego portu"));
            return Tr("\nDrogi automatyczne: ") + string.Join("; ", l) + ".";
        }
        static (bool ok, string tekst) SprawdzWprost(string wpis)
        {
            var dom = Czysty(wpis);
            if (dom == null) return (false, "❌ „" + wpis + Tr("” to nie jest nazwa domu – wpisz samą nazwę, np. mojdom.ddns.net (bez http:// i bez portu)."));
            int p = Port > 0 ? Port : int.Parse(Pref());
            if (dom.Length == 0) return (Otwarty, Otwarty ? Tr("✅ Działa bez nazwy – adres IP domu ") + IpZew + ":" + p : Tr("Puste – wpisz nazwę domu (np. z No-IP), żeby sprawdzić."));
            IPAddress[] ips; try { ips = Dns.GetHostAddresses(dom).Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToArray(); } catch (Exception) { ips = new IPAddress[0]; }
            if (ips.Length == 0) return (false, Tr("❌ Nazwa „") + dom + Tr("” nie istnieje w internecie – sprawdź pisownię (np. mojdom.ddns.net)."));
            string ostrz = IpZew != null && !ips.Any(a => a.ToString() == IpZew) ? Tr(" Uwaga: nazwa wskazuje na ") + ips[0] + Tr(", a router podaje adres domu ") + IpZew + Tr(" – zaktualizuj No-IP.") : "";
            try
            {
                using (var c = Polacz(dom + ":" + p, 6000))
                {
                    var s = c.GetStream(); Siec.WyslijJson(s, Siec.Zapytanie("ping")); var r = Siec.OdbierzJson(s);
                    if (r["id"] as string == Siec.MojeId) { Port = p; Otwarty = true; Ustawienia.Put("port-internet", p.ToString()); return (true, Tr("✅ Działa – ") + dom + ":" + p + Tr(" prowadzi z internetu do tego komputera.") + ostrz); }
                    var kto = Siec.Urzadzenia.TryGetValue(r["id"] as string ?? "", out var u) ? u.Nazwa : Tr("inny komputer");
                    var z = Zajete(); z.Add(p); int wolny = Enumerable.Range(PortOd, PortDo - PortOd + 1).FirstOrDefault(x => !z.Contains(x));
                    if (wolny > 0 && Port == 0) { Ustawienia.Put("port-internet", wolny.ToString()); return (false, Tr("⚠ Port ") + p + Tr(" ma już ") + kto + Tr(" (to dobrze – każdy komputer ma własny). Ten komputer dostaje port ") + wolny + Tr(": ustaw w routerze przekierowanie TCP ") + wolny + " → " + Lokalny() + ":" + Siec.Port + Tr(" (albo włącz UPnP) i kliknij „Zapisz i sprawdź” jeszcze raz.") + ostrz); }
                    return (false, "⚠ " + dom + ":" + p + Tr(" prowadzi do ") + kto + Tr(", nie do tego komputera – ustaw w routerze przekierowanie TCP ") + p + " → " + Lokalny() + ":" + Siec.Port + "." + ostrz);
                }
            }
            catch (Exception)
            {
                // port otwarty (ktoś przyjął połączenie), ale to nie ten komputer z nowym Schowkiem - inny komputer w domu albo starsza wersja
                bool otwarty = false; try { using (var t = new TcpClient()) { var ar = t.BeginConnect(dom, p, null, null); otwarty = ar.AsyncWaitHandle.WaitOne(5000) && t.Connected; } } catch (Exception) { }
                if (otwarty) return (false, Tr("⚠ Port ") + p + Tr(" jest otwarty, ale prowadzi do innego komputera albo do starszej wersji Schowka – w routerze przekierowanie TCP ") + p + Tr(" ma wskazywać ten komputer: ") + Lokalny() + ":" + Siec.Port + Tr(" (sprawdź adres i port wewnętrzny).") + ostrz);
                return (false, Tr("❌ Nazwa wskazuje na ") + ips[0] + Tr(", ale port ") + p + Tr(" nie prowadzi do tego komputera – ") + (Otwarty ? Tr("router może nie wpuszczać z domu na własny adres; sprawdź z telefonu na danych komórkowych.") : Tr("ustaw w routerze przekierowanie TCP ") + p + " → " + Lokalny() + ":" + Siec.Port + Tr(" (albo włącz UPnP).")) + ostrz);
            }
        }

        // moje adresy z internetu (do „jestem”) – tylko gdy port w routerze działa
        internal static List<string> MojeAdresy()
        {
            var l = new List<string>(); int vp = Velivo.VelivoWspolne.SerwerPort();
            if (PrzezVelivo && vp > 0) { if (Dom.Length > 0) l.Add("v@" + Dom + ":" + vp); var ip = IpZew ?? Velivo.VelivoWspolne.Get("IpDomu"); if (ip != null) l.Add("v@" + ip + ":" + vp); }
            if (!Otwarty || Port == 0) return l;
            if (IpZew != null) l.Add(IpZew + ":" + Port);
            if (Dom.Length > 0) l.Add(Dom + ":" + Port);
            return l;
        }
        internal static void Start()
        {
            Wczytaj();
            var zmianaSieci = new AutoResetEvent(false); System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += (o, e) => { Otwarty = false; zmianaSieci.Set(); };   // inna sieć (laptop wyszedł z domu) - stary adres już nie mój
            new Thread(() => { while (true) { try { Router(); } catch (Exception ex) { Otwarty = false; Stan = Tr("nie udało się sprawdzić routera (") + ex.Message + ")"; Log.Pisz("router: " + ex.Message); } zmianaSieci.WaitOne(TimeSpan.FromMinutes(Otwarty || PrzezVelivo || Posrednio != null ? 10 : 1)); Thread.Sleep(3000); } }) { IsBackground = true, Name = "Schowek router" }.Start();
            new Thread(() => { while (true) { try { Zdalne(); } catch (Exception ex) { Log.Pisz("internet: " + ex.Message); } Thread.Sleep(15000); } }) { IsBackground = true, Name = "Schowek internet" }.Start();
            new Thread(() => { while (true) { try { Zwrotne(); } catch (Exception) { } Thread.Sleep(2000); } }) { IsBackground = true, Name = "Schowek zwrotne" }.Start();
        }

        // ---------- pamięć adresów (laptop poza domem po ponownym uruchomieniu) ----------
        static void Wczytaj()
        {
            try
            {
                if (!File.Exists(PlikUrz)) return;
                foreach (var d in Siec.Json.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(PlikUrz)))
                {
                    var id = d["id"] as string; if (id == null) continue;
                    var u = Siec.Urzadzenia.GetOrAdd(id, _ => new Siec.Urz { Id = id });
                    if (u.Nazwa == null) u.Nazwa = d["n"] as string ?? "?";
                    if (d.TryGetValue("a", out var a) && a is System.Collections.ArrayList al) u.Adresy = al.OfType<string>().ToList();
                }
            }
            catch (Exception ex) { Log.Pisz("adresy: " + ex.Message); }
        }
        static string zapisane;
        internal static void Zapamietaj()
        {
            try
            {
                var t = Siec.Json.Serialize(Siec.Urzadzenia.Values.Where(u => u.Nazwa != null).Select(u => new Dictionary<string, object> { ["id"] = u.Id, ["n"] = u.Nazwa, ["a"] = u.Adresy }).ToList());
                if (t == zapisane) return; zapisane = t;
                Directory.CreateDirectory(Log.Dir); File.WriteAllText(PlikUrz + ".tmp", t); if (File.Exists(PlikUrz)) File.Replace(PlikUrz + ".tmp", PlikUrz, null); else File.Move(PlikUrz + ".tmp", PlikUrz);
            }
            catch (Exception) { }
        }
        // adresy od innego komputera (jestem): jego adresy + nazwa domu, jeśli tu jeszcze nie wpisana
        internal static void Adresy(Siec.Urz u, Dictionary<string, object> m, bool zastap = false)   // zastap: wieść z internetu - komputer poza domem bez adresu (laptop) nie zostawia starego adresu domu
        {
            if (m.TryGetValue("wan", out var w) && w is System.Collections.ArrayList al) { var l = al.OfType<string>().Where(x => x.Length < 200).Take(4).ToList(); if (l.Count > 0 || zastap) u.Adresy = l; }
            if (Dom.Length == 0 && m.TryGetValue("dom", out var d) && d is string ds && ds.Length > 0 && ds.Length < 120 && Regex.IsMatch(ds, @"^[A-Za-z0-9.\-]+$")) Dom = ds;
            Zapamietaj();
        }

        // ---------- komputer poza domem: „jestem” przez internet do każdego, kogo nie widać w sieci domowej ----------
        static void Zdalne()
        {
            if (!Siec.MaKlucz) return;
            System.Threading.Tasks.Parallel.ForEach(Siec.Urzadzenia.Values.ToList(), u =>   // każdy komputer naraz
            {
                if ((DateTime.UtcNow - u.Lan).TotalSeconds < 50 || u.Adresy.Count == 0 || (u.Zdalny && u.EpZew == null && u.Przez == null && (DateTime.UtcNow - u.Widziany).TotalSeconds < 50)) return;   // ten łączy się do mnie sam
                // wszystkie adresy naraz – pierwszy, który odpowie
                var zadania = u.Adresy.Select(a => Task.Run(() => Jestem(u, a, () => Polacz(a, 7000)))).ToArray();
                try { Task.WaitAll(zadania, 15000); } catch (Exception) { }
                var ok = zadania.Where(t => t.Status == TaskStatus.RanToCompletion && t.Result != null).Select(t => t.Result).FirstOrDefault();
                if (ok != null) { u.EpZew = ok; u.Przez = null; u.Zdalny = true; u.Widziany = DateTime.UtcNow; }
            });
            // 🔀 komputer w domu bez własnego portu (np. router nie otworzył): przez mój komputer w tym domu, który ma port - przekazuje zaszyfrowane dane, sam ich nie odczyta
            var posr = Siec.Urzadzenia.Values.Where(r => r.Zdalny && r.EpZew != null && (DateTime.UtcNow - r.Widziany).TotalSeconds < 50).ToList();
            if (posr.Count > 0)
                System.Threading.Tasks.Parallel.ForEach(Siec.Urzadzenia.Values.Where(u => u.Id != Siec.MojeId && (DateTime.UtcNow - u.Lan).TotalSeconds >= 50 && (DateTime.UtcNow - u.Widziany).TotalSeconds >= 20 && !posr.Contains(u)).ToList(), u =>
                {
                    foreach (var r in posr)
                    {
                        var ep = r.EpZew; if (ep == null) continue;
                        if (Jestem(u, ep + " przez " + r.Nazwa, () => Tunel(ep, u.Id, 7000)) != null) { u.EpZew = null; u.Przez = r.Id; u.Zdalny = true; u.Widziany = DateTime.UtcNow; break; }
                    }
                });
        }
        static string Jestem(Siec.Urz u, string adr, Func<TcpClient> polacz)
        {
            try
            {
                using (var c = polacz())
                {
                    var s = c.GetStream();
                    Siec.WyslijJson(s, Siec.Zapytanie("jestem", new Dictionary<string, object> { ["f"] = Foldery.Ogloszenie(), ["wan"] = MojeAdresy(), ["dom"] = Dom, ["w"] = Siec.Wersja }));
                    var r = Siec.OdbierzJson(s); if (!(r["ok"] is bool ok && ok) || r["id"] as string != u.Id) return null;
                    u.Nazwa = r["n"] as string ?? u.Nazwa;
                    if (r.TryGetValue("f", out var f) && f is System.Collections.ArrayList al) Foldery.OdUrzadzenia(u, al);
                    Adresy(u, r, true);
                    return adr;
                }
            }
            catch (Exception) { return null; }
        }
        // komputer w domu: przyszło „jestem” z internetu – zapamiętuję i odpowiadam swoim
        internal static void JestemPrzyszlo(Dictionary<string, object> m, Stream s)
        {
            var id = m["id"] as string; if (id == null || id == Siec.MojeId) return;
            var u = Siec.Urzadzenia.GetOrAdd(id, _ => new Siec.Urz { Id = id });
            u.Nazwa = m["n"] as string ?? "?"; u.Widziany = DateTime.UtcNow;
            if ((DateTime.UtcNow - u.Lan).TotalSeconds >= 50) u.Zdalny = true;
            if (m.TryGetValue("f", out var f) && f is System.Collections.ArrayList al) Foldery.OdUrzadzenia(u, al);
            Adresy(u, m, true);
            Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["f"] = Foldery.Ogloszenie(), ["wan"] = MojeAdresy(), ["dom"] = Dom, ["w"] = Siec.Wersja });
        }

        // ---------- połączenia zwrotne: komputer poza domem trzyma 2 gotowe, komputer w domu z nich bierze ----------
        static void Zwrotne()
        {
            foreach (var u in Siec.Urzadzenia.Values.Where(x => x.Zdalny && (x.EpZew != null || x.Przez != null) && (DateTime.UtcNow - x.Widziany).TotalSeconds < 50).ToList())
            {
                while (Interlocked.CompareExchange(ref u.ZwrotneWolne, 0, 0) < 2)
                {
                    TcpClient c;
                    try { c = DoZdalnego(u); if (c == null) break; Siec.WyslijJson(c.GetStream(), Siec.Zapytanie("zwrotne")); } catch (Exception) { break; }
                    Interlocked.Increment(ref u.ZwrotneWolne);
                    var uu = u;
                    new Thread(() => Foldery.Obsluz(c, Schowek.Przyszlo, 70000, () => { Interlocked.Decrement(ref uu.ZwrotneWolne); })) { IsBackground = true, Name = "Schowek zwrotne" }.Start();
                }
            }
        }
        // komputer w domu: odłożone połączenie zwrotne od komputera poza domem
        internal static void ZwrotnePrzyszlo(Dictionary<string, object> m, TcpClient c)
        {
            var id = m["id"] as string; if (id == null || !Siec.Urzadzenia.TryGetValue(id, out var u)) { c.Close(); return; }
            u.Zwrotne.Enqueue(Tuple.Create(c, DateTime.UtcNow));
            while (u.Zwrotne.Count > 4 && u.Zwrotne.TryDequeue(out var st)) st.Item1.Close();
        }
        internal static TcpClient WezZwrotne(Siec.Urz u)
        {
            var koniec = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < koniec)
            {
                while (u.Zwrotne.TryDequeue(out var z)) { if ((DateTime.UtcNow - z.Item2).TotalSeconds < 60 && z.Item1.Connected) { z.Item1.ReceiveTimeout = 30000; z.Item1.SendTimeout = 60000; return z.Item1; } z.Item1.Close(); }
                Thread.Sleep(250);
            }
            throw new IOException(u.Nazwa + Tr(" poza domem – brak połączenia zwrotnego"));
        }

        // id komputera, który odpowiada pod adresem z internetu (null - nikt)
        static string Ping(string host, int p) => string.IsNullOrEmpty(host) || host == "v@" ? null : PingAdr(host + ":" + p);
        static string PingAdr(string adr)
        {
            try { using (var c = Polacz(adr, 6000)) { var s = c.GetStream(); Siec.WyslijJson(s, Siec.Zapytanie("ping")); return Siec.OdbierzJson(s)["id"] as string; } } catch (Exception) { return null; }
        }
        // do mojego komputera przez internet: wprost na jego adres albo przez pośrednika w jego domu (null - nie da się wprost, zostają połączenia zwrotne)
        internal static TcpClient DoZdalnego(Siec.Urz u, int ms = 7000)
        {
            var ep = u.EpZew; if (ep != null) try { return Polacz(ep, ms); } catch (Exception) { }
            if (u.Przez != null && Siec.Urzadzenia.TryGetValue(u.Przez, out var r) && r.EpZew is string rep) try { return Tunel(rep, u.Id, ms); } catch (Exception) { }
            return null;
        }
        // 🔀 tunel: łączę się z pośrednikiem (mój komputer z portem w routerze), on otwiera połączenie do komputera „cel” w swojej sieci domowej i przepuszcza bajty w obie strony.
        // Ramki są dalej szyfrowane kluczem moich komputerów od końca do końca - pośrednik ich nie zmienia (podpis) i nie zagląda do plików.
        internal static TcpClient Tunel(string posrednik, string cel, int ms)
        {
            var c = Polacz(posrednik, ms);
            try
            {
                var s = c.GetStream(); Siec.WyslijJson(s, Siec.Zapytanie("tunel", new Dictionary<string, object> { ["cel"] = cel }));
                var r = Siec.OdbierzJson(s); if (!(r["ok"] is bool ok && ok)) throw new IOException(r.TryGetValue("e", out var e) ? e as string : Tr("pośrednik odmówił"));
                Velivo.Rdzen.Sesja.Klient(s, Siec.MacGrupy);   // 🔐 nowe klucze wprost z komputerem docelowym - pośrednik ich nie zna
                return c;
            }
            catch (Exception) { c.Close(); throw; }
        }
        // pośrednik (komputer w domu): połączenie do mojego komputera „cel” w tej sieci domowej i przepuszczanie w obie strony, aż któraś strona zamknie
        internal static void TunelPrzyszlo(Dictionary<string, object> m, TcpClient c)
        {
            using (c)
            {
                var s = c.GetStream(); var cel = m.TryGetValue("cel", out var x) ? x as string : null;
                if (cel == null || cel == Siec.MojeId || !Siec.Urzadzenia.TryGetValue(cel, out var u) || u.Ip == null || (DateTime.UtcNow - u.Lan).TotalSeconds >= 50) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("tego komputera nie ma teraz w sieci domowej") }); return; }
                TcpClient t;
                try { t = new TcpClient { NoDelay = true }; var ar = t.BeginConnect(u.Ip, Siec.Port, null, null); if (!ar.AsyncWaitHandle.WaitOne(4000)) { t.Close(); throw new IOException(u.Nazwa + Tr(" nie odpowiada")); } t.EndConnect(ar); }
                catch (Exception ex) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = ex.Message }); return; }
                using (t)
                {
                    Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true });
                    c.ReceiveTimeout = c.SendTimeout = 0; var ts = t.GetStream();
                    var a = Task.Run(() => { try { s.CopyTo(ts, 1 << 16); } catch (Exception) { } }); var b = Task.Run(() => { try { ts.CopyTo(s, 1 << 16); } catch (Exception) { } });
                    Task.WaitAny(a, b);
                }
            }
        }
        // ✅ czy z internetu dochodzi się do mnie przez mój komputer w tym domu, który ma port (sprawdzone połączeniem: tunel do siebie i odpowiedź z moim id); nazwa pośrednika albo null
        internal static volatile string Posrednio;
        internal static string Posrednik()
        {
            // pośrednik sam sprawdził, że jest dostępny z internetu (ogłasza adresy); tu sprawdzam, że przekaże do mnie - wprost w sieci domowej (bez zawracania ruchu w routerze)
            foreach (var r in Siec.Urzadzenia.Values.Where(x => x.Id != Siec.MojeId && x.W >= Siec.Wersja && x.Ip != null && (DateTime.UtcNow - x.Lan).TotalSeconds < 50 && x.Adresy.Count > 0).ToList())
                foreach (var a in new[] { r.Ip + ":" + Siec.Port }.Concat(r.Adresy))
                    try
                    {
                        using (var c = Tunel(a, Siec.MojeId, 6000)) { var s = c.GetStream(); Siec.WyslijJson(s, Siec.Zapytanie("ping")); if (Siec.OdbierzJson(s)["id"] as string == Siec.MojeId) return Posrednio = r.Nazwa; }
                    }
                    catch (Exception) { }
            return Posrednio = null;
        }
        internal static TcpClient Polacz(string adr, int ms)
        {
            bool v = adr.StartsWith("v@"); var a = v ? adr.Substring(2) : adr;   // v@ - przez port serwera Velivo na tamtym komputerze
            int i = a.LastIndexOf(':'); var host = a.Substring(0, i); int port = int.Parse(a.Substring(i + 1));
            var c = new TcpClient { NoDelay = true, ReceiveTimeout = 30000, SendTimeout = 60000 };
            var ar = c.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(ms)) { c.Close(); throw new IOException(a + Tr(" nie odpowiada")); }
            c.EndConnect(ar);
            if (v) c.GetStream().Write(new byte[] { (byte)'V', (byte)'S', (byte)'K', (byte)'1' }, 0, 4);
            try { Velivo.Rdzen.Sesja.Klient(c.GetStream(), Siec.MacGrupy); } catch (Exception) { c.Close(); throw; }   // 🔐 klucze jednorazowe (od końca do końca - serwer Velivo przepuszcza bajty)
            return c;
        }

        // ---------- router (UPnP): port 41941–41949 na ten komputer, adres internetowy ----------
        // kolejność (wszystko samo): 1) własny port Schowka przez UPnP, 2) port serwera Velivo na tym komputerze, 3) mój komputer w domu z portem (tunel)
        static bool Zapas()
        {
            if (SprawdzVelivo()) { Stan = Tr("✅ dostępny z internetu przez port serwera Velivo (") + HostDomu + ":" + Velivo.VelivoWspolne.SerwerPort() + Tr(") – sprawdzone połączeniem"); return true; }
            if (Posrednik() is string pn) { Stan = Tr("✅ dostępny z internetu przez ") + pn + Tr(" (sprawdzone połączeniem) – ten komputer nie potrzebuje własnego portu"); return true; }
            return false;
        }
        static void Router()
        {
            var location = Znajdz();
            if (location == null)
            {   // router nie odpowiada na UPnP: przekierowanie ręczne - sprawdzam przez nazwę domu
                Otwarty = false;
                if (Dom.Length > 0) { var (ok, t) = SprawdzWprost(Dom); if (ok) { Stan = "✅ " + t.Replace("✅ ", "") + Tr(" (przekierowanie w routerze)"); return; } }
                if (Zapas()) return;
                Stan = Tr("⚠ brak drogi z internetu – ") + (Velivo.VelivoWspolne.SerwerPort() == 0 ? Tr("zaktualizuj Velivo na tym komputerze (Schowek wejdzie przez port serwera Velivo, który już działa)") : Tr("port serwera Velivo nie przekazał – zaktualizuj Velivo")) + Tr("; router nie odpowiada na UPnP (pytałem: ") + pytano + ")"; Log.Pisz("UPnP: brak odpowiedzi; " + pytano); return;
            }
            string desc; using (var wc = new WebClient()) desc = wc.DownloadString(location);
            string svc = null, ctrl = null;
            foreach (Match s in Regex.Matches(desc, @"<service>(.*?)</service>", RegexOptions.Singleline))
            {
                var st = Regex.Match(s.Value, @"<serviceType>(.*?)</serviceType>").Groups[1].Value.Trim();
                if (st.Contains("WANIPConnection") || st.Contains("WANPPPConnection")) { svc = st; ctrl = Regex.Match(s.Value, @"<controlURL>(.*?)</controlURL>").Groups[1].Value.Trim(); break; }
            }
            if (svc == null || string.IsNullOrEmpty(ctrl)) { Otwarty = false; if (Zapas()) return; Stan = Tr("router nie pozwala otwierać portów (UPnP) – ustaw przekierowanie TCP ") + Pref() + " → " + Lokalny() + ":" + Siec.Port; Log.Pisz("UPnP: opis " + location + " bez WANIPConnection"); return; }
            var url = new Uri(new Uri(location), ctrl);
            (int, string) Soap(string a, string args)
            {
                var body = "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:" + a + " xmlns:u=\"" + svc + "\">" + args + "</u:" + a + "></s:Body></s:Envelope>";
                var rq = (HttpWebRequest)WebRequest.Create(url); rq.Method = "POST"; rq.ContentType = "text/xml; charset=\"utf-8\""; rq.Headers.Add("SOAPAction", "\"" + svc + "#" + a + "\""); rq.Timeout = 6000;
                var b = Encoding.UTF8.GetBytes(body); using (var o = rq.GetRequestStream()) o.Write(b, 0, b.Length);
                try { using (var r = (HttpWebResponse)rq.GetResponse()) using (var sr = new StreamReader(r.GetResponseStream())) return ((int)r.StatusCode, sr.ReadToEnd()); }
                catch (WebException ex) when (ex.Response is HttpWebResponse er) { using (er) using (var sr = new StreamReader(er.GetResponseStream())) return ((int)er.StatusCode, sr.ReadToEnd()); }
            }
            string X(string b, string t) => Regex.Match(b, "<" + t + ">(.*?)</" + t + ">").Groups[1].Value.Trim();
            var (c1, b1) = Soap("GetExternalIPAddress", ""); var ext = c1 == 200 ? X(b1, "NewExternalIPAddress") : null;
            IpZew = string.IsNullOrEmpty(ext) || ext.StartsWith("0.") ? null : ext;
            string local; using (var probe = new UdpClient(AddressFamily.InterNetwork)) { probe.Connect(url.Host, url.Port); local = ((IPEndPoint)probe.Client.LocalEndPoint).Address.ToString(); }
            // najpierw port używany ostatnio (znają go komputery poza domem), potem kolejne wolne; port innego komputera w domu – nie ruszam
            int.TryParse(Ustawienia.Get_("port-internet"), out var ost);
            var (cs, bs) = Soap("GetSpecificPortMappingEntry", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + FilmyPort + "</NewExternalPort><NewProtocol>TCP</NewProtocol>");   // dawny Schowek brał 41940 - oddaję go Serwerowi filmów
            if (cs == 200 && X(bs, "NewInternalClient") == local && X(bs, "NewInternalPort") == Siec.Port.ToString()) { Soap("DeletePortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + FilmyPort + "</NewExternalPort><NewProtocol>TCP</NewProtocol>"); Log.Pisz("UPnP: port " + FilmyPort + " oddany Serwerowi filmów"); }
            foreach (var p in new[] { ost }.Concat(Enumerable.Range(PortOd, PortDo - PortOd + 1)).Where(x => x >= PortOd && x <= PortDo).Distinct())
            {
                var (c0, b0) = Soap("GetSpecificPortMappingEntry", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + p + "</NewExternalPort><NewProtocol>TCP</NewProtocol>");
                if (c0 == 200 && !(X(b0, "NewInternalClient") == local && X(b0, "NewInternalPort") == Siec.Port.ToString())) continue;   // zajęty przez inny komputer
                var (c2, _) = c0 == 200 ? (200, "") : Soap("AddPortMapping", "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + p + "</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>" + Siec.Port +
                    "</NewInternalPort><NewInternalClient>" + local + "</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>Velivo Schowek</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>");
                if (c2 != 200) continue;
                Port = p; Otwarty = true; Ustawienia.Put("port-internet", p.ToString());
                var naz = (Dom.Length > 0 ? Dom : IpZew ?? "?") + ":" + p;
                Stan = Ping((Dom.Length > 0 ? Dom : IpZew) ?? "", p) == Siec.MojeId ? Tr("✅ otwarty i dostępny z internetu: ") + naz + Tr(" → ten komputer (sprawdzone połączeniem)")
                    : Tr("router otworzył port: ") + naz + Tr(" → ten komputer; sprawdzenie z domu nie przeszło (część routerów nie wpuszcza z domu na własny adres) – potwierdź z telefonu na danych");
                return;
            }
            Otwarty = false; if (Zapas()) return;
            Otwarty = false; Stan = Tr("router nie otworzył portu (41941–41949 zajęte?) – ustaw przekierowanie TCP ") + Pref() + " → " + local + ":" + Siec.Port; Log.Pisz("UPnP: AddPortMapping nie przeszło na 41941–41949 (" + url + ")");
        }
        // UPnP: pytanie przez każdą kartę sieciową, o kilka rodzajów routera, także wprost do bramy (część routerów nie odpowiada na rozgłoszenie)
        // ✅ z internetu przez port serwera Velivo do Schowka na tym komputerze - sprawdzone połączeniem (odpowiada moje id)
        internal static bool SprawdzVelivo()
        {
            int vp = Velivo.VelivoWspolne.SerwerPort(); var h = HostDomu;
            return PrzezVelivo = vp > 0 && !string.IsNullOrEmpty(h) && PingAdr("v@" + h + ":" + vp) == Siec.MojeId;
        }
        static string pytano = "";   // przez które karty i do której bramy szło pytanie UPnP (do napisu, gdy router nie odpowie)
        static string Znajdz()
        {
            var st = new[] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2", "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANPPPConnection:1" };
            var karty = new List<(IPAddress Ja, IPAddress Brama)>();
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                var pr = ni.GetIPProperties(); var gw = pr.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                if (gw == null) continue;
                foreach (var a in pr.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork) karty.Add((a.Address, gw));
            }
            pytano = karty.Count == 0 ? Tr("brak karty sieciowej z bramą") : string.Join(", ", karty.Select(k => k.Ja + Tr(" → brama ") + k.Brama));
            var klienci = new List<UdpClient>();
            try
            {
                foreach (var (ja, brama) in karty)
                    try
                    {
                        var u = new UdpClient(new IPEndPoint(ja, 0)); klienci.Add(u);
                        foreach (var s in st)
                        {
                            var req = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + s + "\r\n\r\n");
                            u.Send(req, req.Length, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900)); u.Send(req, req.Length, new IPEndPoint(brama, 1900));
                        }
                    }
                    catch (Exception) { }
                var end = DateTime.UtcNow.AddSeconds(4);
                while (DateTime.UtcNow < end)
                {
                    foreach (var u in klienci)
                        while (u.Available > 0)
                        {
                            try { IPEndPoint ep = null; var m = Regex.Match(Encoding.ASCII.GetString(u.Receive(ref ep)), @"(?im)^location:\s*(\S+)"); if (m.Success) return m.Groups[1].Value; } catch (Exception) { break; }
                        }
                    Thread.Sleep(100);
                }
            }
            finally { foreach (var u in klienci) u.Close(); }
            // router nie odpowiedział na rozgłoszenie (SSDP) - opis UPnP wprost z bramy: OpenWrt / GL.iNet (miniupnpd) i inne typowe miejsca
            foreach (var brama in karty.Select(k => k.Brama).Distinct())
                foreach (var adr in new[] { ":5000/rootDesc.xml", ":1900/rootDesc.xml", ":49152/rootDesc.xml", ":1780/InternetGatewayDevice.xml", ":2189/rootDesc.xml", ":5431/dyndev/uuid", ":49000/igddesc.xml", ":80/rootDesc.xml" })
                {
                    var url = "http://" + brama + adr;
                    try
                    {
                        var rq = (HttpWebRequest)WebRequest.Create(url); rq.Timeout = 2000; rq.ReadWriteTimeout = 2000;
                        using (var r = (HttpWebResponse)rq.GetResponse()) using (var sr = new StreamReader(r.GetResponseStream()))
                            if (Regex.IsMatch(sr.ReadToEnd(), "WANIPConnection|WANPPPConnection")) { pytano += " (opis wprost: " + url + ")"; Log.Pisz("UPnP: router nie odpowiedział na rozgłoszenie, opis wprost " + url); return url; }
                    }
                    catch (Exception) { }
                }
            return null;
        }
        // port tego komputera w routerze: zapisany, a bez zapisu pierwszy, którego nie używa inny mój komputer (każdy komputer w domu - własny port)
        static string Pref()
        {
            int.TryParse(Ustawienia.Get_("port-internet"), out var p); if (p >= PortOd && p <= PortDo) return p.ToString();
            var zajete = Zajete(); for (int i = PortOd; i <= PortDo; i++) if (!zajete.Contains(i)) return i.ToString();
            return PortOd.ToString();
        }
        static HashSet<int> Zajete()
        {
            var z = new HashSet<int>();
            foreach (var u in Siec.Urzadzenia.Values.Where(x => x.Id != Siec.MojeId)) foreach (var a in u.Adresy) { int i = a.LastIndexOf(':'); if (i > 0 && int.TryParse(a.Substring(i + 1), out var p)) z.Add(p); }
            return z;
        }
        static string Lokalny() { try { using (var u = new UdpClient(AddressFamily.InterNetwork)) { u.Connect("192.0.2.1", 9); return ((IPEndPoint)u.Client.LocalEndPoint).Address.ToString(); } } catch (Exception) { return Tr("ten komputer"); } }
    }
}
