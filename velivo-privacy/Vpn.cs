using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🌍 cały komputer przez VPN (WireGuard - silnik Mullvad / Proton, darmowy): każdy program i Windows, w domu i poza nim.
    // Plik .conf od dostawcy VPN albo z własnego serwera. Sieć domowa (192.168.x, 10.x, 172.16-31.x) zostaje wprost - NUCBOX, synchronizacja, drukarka działają.
    // Zmiany w sieci Windows wymagają administratora (jedno „Tak” przy włączaniu i wyłączaniu).
    static class Vpn
    {
        internal const string Nazwa = "velivo";   // nazwa tunelu = nazwa pliku
        // dane użytkownika (lokalizacje VPN z kluczami, pośrednik, ustawienia) - własny folder, NIE w %LOCALAPPDATA%\Velivo: usunięcie innych programów Velivo nie może zabrać plików, z których czyta działający tunel
        internal static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo Privacy");
        internal static string ZnakWireGuard => Path.Combine(Dir, "wireguard-od-velivo.txt");   // WireGuard zainstalował ten program - odinstalowanie usunie go (gdy nie ma innych tuneli)
        internal static string Conf => Path.Combine(Dir, Nazwa + ".conf");
        static string Wg => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WireGuard", "wireguard.exe");
        internal static bool MaConf => File.Exists(Conf);
        // tunel = usługa Windows „WireGuardTunnel$velivo”: jej stan jest prawdą (karta sieciowa bywa chwilę „w dół” przy starcie i zmianie sieci)
        internal const string Usluga = "WireGuardTunnel$" + Nazwa;
        internal static System.ServiceProcess.ServiceControllerStatus? StanTunelu() { try { using var s = new System.ServiceProcess.ServiceController(Usluga); return s.Status; } catch (Exception) { return null; } }
        internal static bool Dziala => StanTunelu() == System.ServiceProcess.ServiceControllerStatus.Running || NetworkInterface.GetAllNetworkInterfaces().Any(n => n.Name == Nazwa && n.OperationalStatus == OperationalStatus.Up);
        static bool KartaJest => NetworkInterface.GetAllNetworkInterfaces().Any(n => n.Name == Nazwa && n.OperationalStatus == OperationalStatus.Up);

        // wszystko poza sieciami domowymi (lista jak „Exclude private IPs” w WireGuard)
        const string BezDomu = "0.0.0.0/5, 8.0.0.0/7, 11.0.0.0/8, 12.0.0.0/6, 16.0.0.0/4, 32.0.0.0/3, 64.0.0.0/2, 128.0.0.0/3, 160.0.0.0/5, 168.0.0.0/6, 172.0.0.0/12, 172.32.0.0/11, 172.64.0.0/10, 172.128.0.0/9, 173.0.0.0/8, 174.0.0.0/7, 176.0.0.0/4, 192.0.0.0/9, 192.128.0.0/11, 192.160.0.0/13, 192.169.0.0/16, 192.170.0.0/15, 192.172.0.0/14, 192.176.0.0/12, 192.192.0.0/10, 193.0.0.0/8, 194.0.0.0/7, 196.0.0.0/6, 200.0.0.0/5, 208.0.0.0/4, 224.0.0.0/3, ::/0";

        // 🗺 lokalizacje: każdy wczytany plik .conf osobno (WARP, Proton w różnych krajach, własny serwer) - wybór jednym kliknięciem
        static string Lok => Path.Combine(Dir, "lokalizacje");
        internal static string[] Lokalizacje => Migruj() && Directory.Exists(Lok) ? Directory.GetFiles(Lok, "*.conf").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray() : new string[0];
        static bool Migruj()   // VPN utworzony przed listą lokalizacji - zostaje jako pierwsza
        {
            if (!Directory.Exists(Lok) && File.Exists(Conf)) { Directory.CreateDirectory(Lok); File.Copy(Conf, Path.Combine(Lok, "Cloudflare WARP (najbliższy kraj).conf")); File.WriteAllText(Path.Combine(Dir, "aktywna.txt"), "Cloudflare WARP (najbliższy kraj)"); }
            return true;
        }
        internal static string Aktywna { get { try { return File.ReadAllText(Path.Combine(Dir, "aktywna.txt")).Trim(); } catch (Exception) { return ""; } } }

        internal static string Wczytaj(string plik, bool dom, string nazwa = null)
        {
            var t = File.ReadAllText(plik);
            if (!t.Contains("[Interface]") || !t.Contains("[Peer]")) return Tr("❌ To nie jest plik WireGuard (.conf z [Interface] i [Peer]).");
            if (dom)
            {   // sieć domowa wprost, ale DNS dostawcy w adresie prywatnym (np. Mullvad 10.64.0.1) zostaje w tunelu - inaczej nazwy stron przestałyby działać
                var dns = Regex.Match(t, @"(?im)^\s*DNS\s*=(.*)$");
                var wTunelu = dns.Success ? string.Concat(dns.Groups[1].Value.Split(',').Select(x => x.Trim()).Where(x => System.Net.IPAddress.TryParse(x, out var a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && Prywatny(a)).Select(x => ", " + x + "/32")) : "";
                t = Regex.Replace(t, @"(?im)^\s*AllowedIPs\s*=.*$", "AllowedIPs = " + BezDomu + wTunelu);
            }
            nazwa = string.Concat((nazwa ?? Path.GetFileNameWithoutExtension(plik)).Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
            Directory.CreateDirectory(Lok); File.WriteAllText(Path.Combine(Lok, nazwa + ".conf"), t);
            File.WriteAllText(Path.Combine(Lok, nazwa + ".lan"), dom ? "1" : "0");   // „Sieć domowa wprost” tej lokalizacji - Kill Switch zachowuje tę samą decyzję
            Ustaw(nazwa);
            return Tr("✅ Wczytano lokalizację: ") + nazwa + (dom ? Tr(" (sieć domowa wprost)") : Tr(" (wszystko przez VPN, także sieć domowa)"));
        }
        static void Ustaw(string nazwa) { File.Copy(Path.Combine(Lok, nazwa + ".conf"), Conf, true); File.WriteAllText(Path.Combine(Dir, "aktywna.txt"), nazwa); }

        // zmiana lokalizacji: działający VPN przełączany od razu
        internal static async Task<string> Wybierz(string nazwa, Action<string> postep)
        {
            bool byl = Dziala;
            var nowe = await Endpointy(Path.Combine(Lok, nazwa + ".conf"));
            if (await KillSwitch.Aktywny() && !(await KillSwitch.Zastosuj(nowe)).ok) return Tr("❌ Kill Switch: nie udało się przygotować połączenia z nową lokalizacją – lokalizacji nie zmieniam (internet zostaje zablokowany tylko, gdy VPN padnie).");   // nowy serwer WARP musi być dozwolony ZANIM stary tunel zniknie
            if (byl) await Wylacz(postep);
            Ustaw(nazwa);
            return byl ? await Wlacz(postep) : Tr("Wybrano: ") + nazwa + Tr(" – kliknij „🟢 Włącz VPN”.");
        }
        internal static void Usun(string nazwa) { File.Delete(Path.Combine(Lok, nazwa + ".conf")); File.Delete(Path.Combine(Lok, nazwa + ".lan")); }
        // 📏 MTU lokalizacji: wielkość paczki w tunelu. 1420 - standard WireGuard (najszybciej), 1280 - najbezpieczniej (hotele, sieci komórkowe, IPv6); null = domyślne silnika
        internal static int? Mtu(string nazwa)
        {
            try { var m = Regex.Match(File.ReadAllText(Path.Combine(Lok, nazwa + ".conf")), @"(?im)^\s*MTU\s*=\s*(\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) : (int?)null; }
            catch (Exception) { return null; }
        }
        internal static async Task<string> UstawMtu(string nazwa, int? mtu, Action<string> postep)
        {
            var f = Path.Combine(Lok, nazwa + ".conf");
            var t = Regex.Replace(File.ReadAllText(f), @"(?im)^[ \t]*MTU[ \t]*=.*(\r?\n)?", "");
            if (mtu != null) t = new Regex(@"(?im)^[ \t]*\[Interface\][ \t]*(?=\r?$)").Replace(t, m => m.Value + "\nMTU = " + mtu, 1);
            File.WriteAllText(f, t);
            var opis = "MTU " + (mtu?.ToString() ?? Tr("domyślne"));
            if (nazwa != Aktywna) return "✅ " + opis + Tr(" zapisane dla „") + nazwa + "”.";
            if (!Dziala) { Ustaw(nazwa); return "✅ " + opis + Tr(" zapisane – zadziała po włączeniu VPN."); }
            await Wylacz(postep); Ustaw(nazwa);
            var w = await Wlacz(postep);
            return w.StartsWith("✅") ? "✅ " + opis + Tr(" – VPN włączony od nowa. Zmierz prędkość, żeby porównać.") : w;
        }
        static bool Prywatny(System.Net.IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31; }
        internal static bool LanAktywnej() { try { return File.ReadAllText(Path.Combine(Lok, Aktywna + ".lan")).Trim() != "0"; } catch (Exception) { return true; } }   // starsze lokalizacje: sieć domowa wprost (domyślnie)

        // „host:port” z pliku .conf (serwer WARP) - potrzebne Kill Switchowi do zestawienia tunelu
        internal static async Task<System.Collections.Generic.List<string>> Endpointy(string plik)
        {
            var w = new System.Collections.Generic.List<string>();
            try
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(plik), @"(?im)^\s*Endpoint\s*=\s*(\S+)\s*$"))
                {
                    var e = m.Groups[1].Value; var i = e.LastIndexOf(':'); if (i <= 0) continue; var h = e.Substring(0, i).Trim('[', ']');
                    if (System.Net.IPAddress.TryParse(h, out _)) { w.Add(e); continue; }
                    System.Net.IPAddress[] a; try { a = await System.Net.Dns.GetHostAddressesAsync(h); } catch (Exception) { a = await Doh(h); }
                    foreach (var x in a) w.Add(x + e.Substring(i));
                }
            }
            catch (Exception) { }
            return w;
        }

        // 🧭 sieć z filtrem DNS (np. Virgin Web Safe) nie znajduje adresów VPN - adres z szyfrowanego DNS Cloudflare (1.1.1.1, po samym IP), połączenie wprost na ten adres
        internal static HttpClient Klient(TimeSpan t)
        {
            var h = new SocketsHttpHandler
            {
                ConnectCallback = async (ctx, ct) =>
                {
                    System.Net.IPAddress[] ip;
                    try { ip = await System.Net.Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, System.Net.Sockets.AddressFamily.InterNetwork, ct); if (ip.Length == 0) throw new Exception(); }
                    catch (Exception) { ip = await Doh(ctx.DnsEndPoint.Host); }
                    var s = new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true };
                    try { await s.ConnectAsync(ip, ctx.DnsEndPoint.Port, ct); return new System.Net.Sockets.NetworkStream(s, true); }
                    catch { s.Dispose(); throw; }
                }
            };
            return new HttpClient(h) { Timeout = t };
        }
        static async Task<System.Net.IPAddress[]> Doh(string host, string typ = "A")
        {
            using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            foreach (var srv in new[] { "1.1.1.1", "1.0.0.1" })
                try
                {
                    var req = new HttpRequestMessage(HttpMethod.Get, "https://" + srv + "/dns-query?name=" + Uri.EscapeDataString(host) + "&type=" + typ);
                    req.Headers.TryAddWithoutValidation("Accept", "application/dns-json");
                    using var j = System.Text.Json.JsonDocument.Parse(await (await c.SendAsync(req)).Content.ReadAsStringAsync());
                    var l = j.RootElement.TryGetProperty("Answer", out var a) ? a.EnumerateArray().Where(x => x.GetProperty("type").GetInt32() == (typ == "AAAA" ? 28 : 1)).Select(x => System.Net.IPAddress.Parse(x.GetProperty("data").GetString())).ToArray() : new System.Net.IPAddress[0];
                    if (l.Length > 0) return l;
                }
                catch (Exception) { }
            throw new Exception(Tr("nie można znaleźć adresu ") + host + Tr(" (filtr sieci operatora?)"));
        }

        static bool Admin(string exe, string arg) => AdminKod(exe, arg) == 0;
        // kod wyjścia programu uruchomionego z prawami administratora; -1 = „Nie” w pytaniu Windows
        static int AdminKod(string exe, string arg)
        {
            try { using var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); p.WaitForExit(120000); return p.HasExited ? p.ExitCode : -2; }
            catch (System.ComponentModel.Win32Exception) { return -1; }
        }

        internal static async Task<string> Silnik(Action<string> postep)
        {
            if (File.Exists(Wg)) return null;
            postep(Tr("Pobieram silnik WireGuard (raz, ok. 3 MB)…"));
            var msi = Path.Combine(Path.GetTempPath(), "wireguard-velivo.msi");
            using (var h = Klient(TimeSpan.FromMinutes(5))) File.WriteAllBytes(msi, await h.GetByteArrayAsync("https://download.wireguard.com/windows-client/wireguard-amd64-0.5.3.msi"));
            postep(Tr("Instaluję silnik WireGuard (Windows zapyta o zgodę)…"));
            var ok = await Task.Run(() => Admin("msiexec.exe", "/i \"" + msi + "\" /qn DO_NOT_LAUNCH=1"));
            if (ok && File.Exists(Wg)) try { Directory.CreateDirectory(Dir); File.WriteAllText(ZnakWireGuard, DateTime.Now.ToString("yyyy-MM-dd HH:mm")); } catch (Exception) { }
            return ok && File.Exists(Wg) ? null : Tr("❌ Silnik WireGuard się nie zainstalował (brak zgody administratora?).");
        }

        static string WgCli => Path.Combine(Path.GetDirectoryName(Wg), "wg.exe");
        internal static string Uruchom(string arg, string wej = null)
        {
            using var p = Process.Start(new ProcessStartInfo(WgCli, arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = wej != null });
            if (wej != null) { p.StandardInput.Write(wej); p.StandardInput.Close(); }
            var o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(10000); return o;
        }

        // ✨ darmowy VPN: Velivo samo zakłada darmowe konto Cloudflare WARP (bez e-maila i opłat) i tworzy plik WireGuard - strony i dostawcy widzą adres Cloudflare
        internal static async Task<string> Utworz(bool dom, Action<string> postep)
        {
            if (await KillSwitch.Aktywny()) return Tr("❌ Kill Switch jest włączony – nie wpuszcza połączenia z Cloudflare. Wyłącz go na czas tworzenia nowego VPN, potem włącz od nowa.");
            var b = await Silnik(postep); if (b != null) return b;
            postep(Tr("Tworzę darmowy VPN (Cloudflare WARP)…"));
            var priv = await Task.Run(() => Uruchom("genkey")); var pub = await Task.Run(() => Uruchom("pubkey", priv + "\n"));
            if (priv.Length < 40 || pub.Length < 40) return Tr("❌ Nie udało się utworzyć klucza VPN.");
            using var h = Klient(TimeSpan.FromSeconds(30));
            h.DefaultRequestHeaders.TryAddWithoutValidation("CF-Client-Version", "a-6.11-2223");
            h.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "okhttp/3.12.1");
            var cia = "{\"key\":\"" + pub + "\",\"install_id\":\"\",\"fcm_token\":\"\",\"tos\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") + "\",\"model\":\"PC\",\"type\":\"Android\",\"locale\":\"pl_PL\"}";
            var r = await h.PostAsync("https://api.cloudflareclient.com/v0a2158/reg", new StringContent(cia, System.Text.Encoding.UTF8, "application/json"));
            var odp = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) return Tr("❌ Cloudflare odmówił (") + (int)r.StatusCode + Tr(") – spróbuj za chwilę.");
            using var j = System.Text.Json.JsonDocument.Parse(odp);
            var c = j.RootElement.GetProperty("config"); var peer = c.GetProperty("peers")[0]; var ad = c.GetProperty("interface").GetProperty("addresses");
            var ep = peer.GetProperty("endpoint").GetProperty("host").GetString(); var hp = ep.Split(':');   // adres VPN jako IP - WireGuard nie pyta wtedy filtrowanego DNS
            if (hp.Length == 2 && !System.Net.IPAddress.TryParse(hp[0], out _))
            {
                System.Net.IPAddress[] ips; try { ips = System.Net.Dns.GetHostAddresses(hp[0]).Where(x => x.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).ToArray(); if (ips.Length == 0) throw new Exception(); } catch (Exception) { ips = await Doh(hp[0]); }
                ep = ips[0] + ":" + hp[1];
            }
            var conf = "[Interface]\nPrivateKey = " + priv + "\nAddress = " + ad.GetProperty("v4").GetString() + "/32, " + ad.GetProperty("v6").GetString() + "/128\nDNS = 1.1.1.1, 1.0.0.1\nMTU = 1280\n\n[Peer]\nPublicKey = " + peer.GetProperty("public_key").GetString()
                + "\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = " + ep + "\nPersistentKeepalive = 25\n";
            var tmp = Path.Combine(Path.GetTempPath(), "velivo-warp.conf"); File.WriteAllText(tmp, conf);
            try { Wczytaj(tmp, dom, Tr("Cloudflare WARP (najbliższy kraj)")); } finally { File.Delete(tmp); }
            return Tr("✅ Darmowy VPN utworzony (Cloudflare WARP).");
        }

        // 📺 dostawca telewizji widzi adres domu (ten sam co u reszty domowników) - jego serwery wyjęte z VPN; reszta internetu ukryta
        static string TvDomPlik => Path.Combine(Dir, "tv-dom.txt");
        internal static bool TvDom { get => !File.Exists(TvDomPlik) || File.ReadAllText(TvDomPlik).Trim() != "0"; set { Directory.CreateDirectory(Dir); File.WriteAllText(TvDomPlik, value ? "1" : "0"); } }

        // serwery z list kanałów dostawcy (Odtwarzacz, dane Velivo) - bez dawnej darmowej listy Velivo TV
        static string[] SerweryTv()
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Dane", "iptv");
            if (!Directory.Exists(d)) return new string[0];
            var h = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(d, "*.m3u").Where(f => !Path.GetFileName(f).StartsWith("velivo", StringComparison.OrdinalIgnoreCase)))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"https?://([^/:""\s]+)")) h.Add(m.Groups[1].Value);
            return h.Take(30).ToArray();
        }

        static string Polowki(string t) => Regex.Replace(t, @"(?im)^(\s*AllowedIPs\s*=)(.*)$", m => m.Groups[1].Value + Regex.Replace(Regex.Replace(m.Groups[2].Value, @"(?<![\d.])0\.0\.0\.0/0\b", "0.0.0.0/1, 128.0.0.0/1"), @"(?<![\w:])::/0\b", "::/1, 8000::/1"));   // te same adresy co 0/0, ale WireGuard nie włącza własnej blokady
        // lista AllowedIPs bez podanych adresów IPv4 i IPv6 (każdy zakres dzielony na połowy, aż adres zostanie poza nim)
        static UInt128 Num(byte[] b) { UInt128 v = 0; foreach (var x in b) v = (v << 8) | x; return v; }
        static string Txt(UInt128 v, int p, int bity)
        {
            var b = new byte[bity / 8]; for (int i = b.Length - 1; i >= 0; i--) { b[i] = (byte)(v & 255); v >>= 8; }
            return new System.Net.IPAddress(b) + "/" + p;
        }
        static string Bez(string lista, System.Collections.Generic.IEnumerable<System.Net.IPAddress> ipy)
        {
            var zak = new System.Collections.Generic.List<(UInt128 a, int p, int bity)>(); var inne = new System.Collections.Generic.List<string>();
            foreach (var c in lista.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                var q = c.Split('/');
                if (q.Length == 2 && System.Net.IPAddress.TryParse(q[0], out var a) && int.TryParse(q[1], out var pr)) { var bb = a.GetAddressBytes(); zak.Add((Num(bb), pr, bb.Length * 8)); } else inne.Add(c);
            }
            foreach (var adr in ipy)
            {
                var bb = adr.GetAddressBytes(); var ip = Num(bb); int bity = bb.Length * 8;
                var nowe = new System.Collections.Generic.List<(UInt128 a, int p, int bity)>();
                foreach (var (a, p, bt) in zak)
                {
                    UInt128 pelna = bity == 32 ? uint.MaxValue : UInt128.MaxValue;
                    UInt128 m = p == 0 ? 0 : (pelna << (bity - p)) & pelna;
                    if (bt != bity || (ip & m) != a) { nowe.Add((a, p, bt)); continue; }
                    for (int pp = p + 1; pp <= bity; pp++)
                    {
                        UInt128 bit = (UInt128)1 << (bity - pp), mm = (pelna << (bity - pp)) & pelna;
                        nowe.Add((((ip & mm) ^ bit), pp, bity));   // połowa bez adresu
                    }
                }
                zak = nowe;
            }
            return string.Join(", ", zak.Select(x => Txt(x.a, x.p, x.bity)).Concat(inne));
        }

        // adresy serwerów dostawcy TV (IPv4 i IPv6) - z DNS operatora I z DNS Cloudflare (tunel pyta 1.1.1.1, a dostawca może tam podawać inne serwery);
        // gdy DNS nie odpowiada (np. Kill Switch przy zerwanym tunelu) - ostatni dobry zestaw z pliku
        internal static async Task<System.Collections.Generic.List<System.Net.IPAddress>> IptvAdresy()
        {
            var ipy = new System.Collections.Generic.HashSet<System.Net.IPAddress>(); var cache = Path.Combine(Dir, "iptv-adresy.txt");
            await Task.WhenAll(SerweryTv().Select(async h =>
            {
                var a = new System.Collections.Generic.List<System.Net.IPAddress>();
                if (System.Net.IPAddress.TryParse(h, out var jeden)) a.Add(jeden);
                else
                {
                    try { a.AddRange(await System.Net.Dns.GetHostAddressesAsync(h)); } catch (Exception) { }
                    foreach (var typ in new[] { "A", "AAAA" }) try { a.AddRange(await Doh(h, typ)); } catch (Exception) { }
                }
                lock (ipy) foreach (var x in a.Where(x => !x.IsIPv6LinkLocal)) ipy.Add(x.IsIPv4MappedToIPv6 ? x.MapToIPv4() : x);
            }));
            try
            {
                if (ipy.Count > 0) File.WriteAllLines(cache, ipy.Select(x => x.ToString()));
                else if (File.Exists(cache)) foreach (var l in File.ReadAllLines(cache)) if (System.Net.IPAddress.TryParse(l.Trim(), out var ip)) ipy.Add(ip);
            }
            catch (Exception) { }
            try { if (File.Exists(Dodane)) foreach (var l in File.ReadAllLines(Dodane)) if (System.Net.IPAddress.TryParse(l.Trim(), out var ip)) ipy.Add(ip); } catch (Exception) { }
            return ipy.ToList();
        }

        // 🧱 serwery dostawcy spoza listy kanałów (przekierowania) - telewizja łączem domu dopisuje je do wyjątków Kill Switcha, zanim się połączy
        static string Dodane => Path.Combine(Dir, "iptv-dodane.txt");
        static readonly SemaphoreSlim _przepusc = new SemaphoreSlim(1, 1);
        internal static async Task Przepusc(System.Net.IPAddress[] ipy)
        {
            await _przepusc.WaitAsync();
            try
            {
                var znane = File.Exists(Dodane) ? File.ReadAllLines(Dodane).ToHashSet() : new System.Collections.Generic.HashSet<string>();
                var nowe = ipy.Select(x => x.ToString()).Where(x => !znane.Contains(x)).ToList();
                if (nowe.Count == 0) return;
                Directory.CreateDirectory(Dir); File.AppendAllLines(Dodane, nowe);
                if (await KillSwitch.Aktywny()) await KillSwitch.Zastosuj();
            }
            catch (Exception) { }
            finally { _przepusc.Release(); }
        }

        static async Task<string> Przygotuj()
        {
            var t = File.ReadAllText(Path.Combine(Lok, Aktywna + ".conf"));
            if (!TvDom) { File.WriteAllText(Conf, Polowki(t)); return ""; }   // 🏠 nigdy dokładnie 0/0 – inaczej WireGuard sam blokuje sieć domową (Schowek, Pilot, synchronizacja); blokadę poza tunelem robi Kill Switch Velivo
            var ipy = await IptvAdresy();
            var m = Regex.Match(t, @"(?im)^\s*AllowedIPs\s*=(.*)$");
            if (m.Success) t = t.Replace(m.Value, "AllowedIPs = " + Bez(m.Groups[1].Value, ipy));   // nigdy dokładnie 0/0 - inaczej WireGuard sam blokuje wszystko poza tunelem (także telewizję z łącza domu)
            File.WriteAllText(Conf, Polowki(t));
            return ipy.Count > 0 ? Tr(" Telewizja od dostawcy – adres domu (") + ipy.Count + Tr(" serwerów).") : "";
        }

        internal static async Task<string> Wlacz(Action<string> postep)
        {
            if (!MaConf) return Tr("❌ Najpierw wczytaj plik .conf.");
            var b = await Silnik(postep); if (b != null) return b;
            var tv = Lokalizacje.Contains(Aktywna) ? await Przygotuj() : "";
            postep(Tr("Włączam VPN (Windows zapyta o zgodę)…"));
            if (!File.Exists(Conf)) return Tr("❌ Brak pliku tunelu (") + Conf + Tr(") – wybierz lokalizację jeszcze raz.");
            var st = StanTunelu();
            if (st == System.ServiceProcess.ServiceControllerStatus.Running) { for (int i = 0; i < 20 && !KartaJest; i++) await Task.Delay(500); return Tr("✅ VPN już działa."); }
            // wireguard.exe pokazuje okienko błędu przy każdej odmowie - wołany tylko wtedy, gdy ma co zrobić: stary, zatrzymany tunel usuwany razem z założeniem nowego (jedno „Tak”)
            var inst = "/installtunnelservice \"" + Conf + "\"";
            var kod = await Task.Run(() => st == null ? AdminKod(Wg, inst)
                : AdminKod(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\cmd.exe"), "/c \"\"" + Wg + "\" /uninstalltunnelservice " + Nazwa + " & \"" + Wg + "\" " + inst + "\""));
            if (kod == -1) return Tr("❌ VPN się nie włączył – Windows nie dostał zgody administratora („Nie” w pytaniu).");
            if (kod != 0 && !Dziala)
            {
                for (int i = 0; i < 6 && !Dziala; i++) await Task.Delay(500);
                if (!Dziala) return Tr("❌ WireGuard nie uruchomił tunelu (kod ") + kod + (kod == -2 ? Tr(", brak odpowiedzi w 2 min") : "") + Tr("). Szczegóły: aplikacja WireGuard → Dziennik.");
            }
            for (int i = 0; i < 20 && !KartaJest; i++) await Task.Delay(500);
            return KartaJest ? Tr("✅ VPN włączony – cały komputer pod adresem VPN.") + tv : Tr("⚠ Tunel uruchomiony, ale połączenie jeszcze nie wstało – sprawdź za chwilę.");
        }

        internal static async Task<string> Wylacz(Action<string> postep)
        {
            if (!File.Exists(Wg) || StanTunelu() == null) return Tr("VPN nie był włączony.");   // bez tunelu wireguard.exe pokazałby okienko „usługa nie istnieje”
            postep(Tr("Wyłączam VPN (Windows zapyta o zgodę)…"));
            await Task.Run(() => Admin(Wg, "/uninstalltunnelservice " + Nazwa));
            for (int i = 0; i < 20 && StanTunelu() != null; i++) await Task.Delay(250);
            return Dziala ? Tr("❌ VPN dalej działa – brak zgody administratora?") : Tr("⚪ VPN wyłączony – komputer pod adresem domu.");
        }
    }
}
