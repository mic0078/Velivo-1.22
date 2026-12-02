using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🛡 Velivo Privacy: serwer na tym komputerze (localhost:41940) - Velivo TV i Odtwarzacz pobierają przez niego kanały, listy i program TV,
    // a on przez pośrednika SOCKS5: dostawca widzi adres pośrednika, nie domu. Reszta internetu bez zmian.
    // Pośrednik nie odpowiada albo program zamknięty = obraz staje (nigdy wprost z adresu domu).
    internal static class Posrednik
    {
        static string Plik => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Privacy", "posrednik.bin");
        internal const int Port = 41940;
        internal static string Ostatni = "";   // ostatnie zdarzenie (okno)
        internal static long Bajty;
        static string _adres;       // socks5://[user:haslo@]host:port albo null
        static bool _wczytane;
        static HttpListener _lis;
        static HttpClient _http;

        internal static string Adres
        {
            get { if (!_wczytane) { _wczytane = true; try { if (File.Exists(Plik)) _adres = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Plik), null, DataProtectionScope.CurrentUser)); } catch (Exception ex) { Log(ex.Message); } } return string.IsNullOrWhiteSpace(_adres) ? null : _adres; }
            set
            {
                _adres = string.IsNullOrWhiteSpace(value) ? null : value.Trim(); _wczytane = true; _http = null;
                try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); if (_adres == null) File.Delete(Plik); else File.WriteAllBytes(Plik, ProtectedData.Protect(Encoding.UTF8.GetBytes(_adres), null, DataProtectionScope.CurrentUser)); }
                catch (Exception ex) { Log(ex.Message); }
            }
        }
        internal static bool Wlaczona => Adres != null;

        // pośrednik z tekstu użytkownika: "host:port", "user:haslo@host:port" albo pełny adres socks5://
        internal static Uri Uri(string a, out NetworkCredential cred)
        {
            cred = null; a = a.Trim();
            if (!a.Contains("://")) a = "socks5://" + a;
            var u = new Uri(a);
            if (!string.IsNullOrEmpty(u.UserInfo)) { var p = u.UserInfo.Split(new[] { ':' }, 2); cred = new NetworkCredential(System.Uri.UnescapeDataString(p[0]), p.Length > 1 ? System.Uri.UnescapeDataString(p[1]) : ""); }
            return new Uri(u.Scheme + "://" + u.Host + ":" + (u.Port > 0 ? u.Port : 1080));
        }

        // obsługa HTTP dla telewizji: przez pośrednika, gdy włączony (bez zapasu „wprost”)
        internal static HttpMessageHandler Handler(string adres = null)
        {
            adres = adres ?? Adres;
            var h = new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
            if (!string.IsNullOrEmpty(adres)) { h.Proxy = new WebProxy(Uri(adres, out var c)) { Credentials = c }; h.UseProxy = true; }
            return h;
        }
        internal static HttpClient Klient(TimeSpan t) => new HttpClient(Handler()) { Timeout = t };

        static string Owin(string url) { var u = new Uri(url); return "http://localhost:" + Port + "/v/" + u.Scheme + "/" + u.Authority + u.PathAndQuery; }

        internal static void Start()
        {
            if (_lis != null) return;
            _lis = new HttpListener(); _lis.Prefixes.Add("http://localhost:" + Port + "/"); _lis.Start();
            var lis = _lis;
            new Thread(() => { while (lis.IsListening) { try { var c = lis.GetContext(); _ = Task.Run(() => Obsluz(c)); } catch (Exception) { if (!lis.IsListening) break; } } }) { IsBackground = true, Name = "Velivo Privacy" }.Start();
        }

        static readonly Regex Abs = new Regex(@"https?://[^\s""'<>]+", RegexOptions.Compiled);

        static async Task Obsluz(HttpListenerContext c)
        {
            var res = c.Response;
            try
            {
                var p = c.Request.RawUrl ?? "";   // /v/https/host:port/sciezka?zapytanie
                var m = Regex.Match(p, "^/v/(https?)/([^/]+)(/.*)?$");
                if (!m.Success) { res.StatusCode = 404; return; }
                if (!Wlaczona) { res.StatusCode = 503; Log("pośrednik nieustawiony - kanał zatrzymany"); return; }
                var url = m.Groups[1].Value + "://" + m.Groups[2].Value + (m.Groups[3].Success ? m.Groups[3].Value : "/");
                var http = _http ?? (_http = new HttpClient(Handler()) { Timeout = Timeout.InfiniteTimeSpan });
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                foreach (var k in new[] { "User-Agent", "Referer", "Range", "Origin", "Cookie" })
                    if (c.Request.Headers[k] is string v) req.Headers.TryAddWithoutValidation(k, v);
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                using var r = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                res.StatusCode = (int)r.StatusCode;
                var typ = r.Content.Headers.ContentType?.MediaType ?? "";
                if (typ.Length > 0) res.ContentType = typ;
                bool lista = typ.Contains("mpegurl") || typ.Contains("dash+xml") || url.Contains(".m3u8") || url.Contains(".mpd");
                if (lista)
                {   // lista odcinków: adresy pełne też przez lokalny serwer (względne działają same - ścieżka zachowana)
                    var t = Abs.Replace(await r.Content.ReadAsStringAsync(), x => Owin(x.Value));
                    var b = Encoding.UTF8.GetBytes(t); res.ContentLength64 = b.Length; await res.OutputStream.WriteAsync(b, 0, b.Length);
                }
                else
                {
                    if (r.Content.Headers.ContentLength is long n) res.ContentLength64 = n;
                    if (r.Content.Headers.ContentRange is var cr && cr != null) res.AddHeader("Content-Range", cr.ToString());
                    using var s = await r.Content.ReadAsStreamAsync();
                    var buf = new byte[65536]; int k; while ((k = await s.ReadAsync(buf, 0, buf.Length)) > 0) { await res.OutputStream.WriteAsync(buf, 0, k); Interlocked.Add(ref Bajty, k); }
                }
            }
            catch (Exception ex) { try { res.StatusCode = 502; } catch (Exception) { } Log("błąd pośrednika: " + (ex.InnerException?.Message ?? ex.Message)); }
            finally { try { res.Close(); } catch (Exception) { } }
        }

        // 🌐 cały internet: pośrednik Windows (ustawienia internetu) - przeglądarki i programy, które go używają; „socks=” bez loginu i hasła (Windows nie umie)
        const string Ie = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        [System.Runtime.InteropServices.DllImport("wininet.dll")] static extern bool InternetSetOption(IntPtr h, int opcja, IntPtr b, int d);
        internal static bool CalyInternet { get { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Ie); return k?.GetValue("VelivoPrivacy") is string && (k.GetValue("ProxyEnable") as int?) == 1; } }
        internal static string CalyUstaw(bool wl)
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Ie);
            if (wl)
            {
                var a = Adres; if (a == null) return "❌ Najpierw wpisz i zapisz pośrednika.";
                var u = Uri(a, out var c);
                if (k.GetValue("VelivoPrivacy") == null) k.SetValue("VelivoPrivacy", (k.GetValue("ProxyEnable") ?? 0) + "|" + (k.GetValue("ProxyServer") ?? ""));   // poprzednie ustawienie - wraca po wyłączeniu
                k.SetValue("ProxyServer", "socks=" + u.Host + ":" + u.Port); k.SetValue("ProxyEnable", 1, Microsoft.Win32.RegistryValueKind.DWord);
                Odswiez(); return c != null ? "⚠ Włączone, ale Windows nie obsługuje loginu i hasła pośrednika – cały internet działa tylko z pośrednikiem bez hasła (telewizja Velivo – z hasłem)." : "✅ Cały internet przez pośrednika (przeglądarki i programy korzystające z ustawień Windows).";
            }
            if (k.GetValue("VelivoPrivacy") is string st)
            {
                var p = st.Split(new[] { '|' }, 2);
                k.SetValue("ProxyEnable", int.TryParse(p[0], out var e) ? e : 0, Microsoft.Win32.RegistryValueKind.DWord);
                if (p.Length > 1 && p[1].Length > 0) k.SetValue("ProxyServer", p[1]); else k.DeleteValue("ProxyServer", false);
                k.DeleteValue("VelivoPrivacy", false);
            }
            Odswiez(); return "Cały internet – wprost, jak przed włączeniem.";
        }
        static void Odswiez() { InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0); InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0); }   // ustawienia zmienione + odśwież

        internal static void Log(string t) { Ostatni = DateTime.Now.ToString("HH:mm:ss") + "  " + t; }

        // jaki adres widzi świat: przez pośrednika i wprost (sprawdzenie w oknie)
        internal static async Task<string> Sprawdz(string adres)
        {
            async Task<string> ip(HttpMessageHandler h) { using var c = new HttpClient(h) { Timeout = TimeSpan.FromSeconds(15) }; return (await c.GetStringAsync("https://api.ipify.org")).Trim(); }
            string dom; try { dom = await ip(Handler("")); } catch (Exception) { dom = "?"; }
            try { var p = await ip(Handler(adres)); return p == dom ? ("⚠ Pośrednik działa, ale dostawca dalej widzi adres domu: ") + p : ("✅ Dostawca zobaczy adres pośrednika: ") + p + (" (dom: ") + dom + ")"; }
            catch (Exception ex) { return ("❌ Pośrednik nie odpowiada: ") + (ex.InnerException?.Message ?? ex.Message); }
        }
    }
}
