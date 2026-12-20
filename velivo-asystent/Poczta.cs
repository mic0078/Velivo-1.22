using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 📧 nowa poczta na głos: IMAP (port 993, szyfrowane), tylko odczyt nagłówków nieprzeczytanych listów - od kogo i temat, bez oznaczania jako przeczytane.
    // Konto raz w ⚙ (adres + hasło; Gmail - hasło aplikacji); hasło zaszyfrowane dla tego konta Windows (DPAPI), nic poza serwerem poczty.
    partial class App
    {
        static readonly string PlikPoczty = Path.Combine(Mowa.Folder, "poczta.dat");

        static string SerwerDla(string adres)
        {
            var d = (adres ?? "").Split('@').LastOrDefault()?.ToLowerInvariant() ?? "";
            switch (d)
            {
                case "gmail.com": case "googlemail.com": return "imap.gmail.com";
                case "onet.pl": case "op.pl": case "onet.eu": case "vp.pl": return "imap.poczta.onet.pl";
                case "wp.pl": return "imap.wp.pl";
                case "o2.pl": case "tlen.pl": return "poczta.o2.pl";
                case "interia.pl": case "interia.eu": case "poczta.fm": return "poczta.interia.pl";
                case "outlook.com": case "hotmail.com": case "live.com": return "outlook.office365.com";
                case "icloud.com": case "me.com": return "imap.mail.me.com";
                case "yahoo.com": return "imap.mail.yahoo.com";
                default: return "imap." + d;
            }
        }

        static (string adres, string haslo, string serwer)? KontoPoczty()
        {
            try
            {
                if (!File.Exists(PlikPoczty)) return null;
                var t = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PlikPoczty), null, DataProtectionScope.CurrentUser)).Split('\n');
                return t.Length >= 3 ? (t[0], t[1], t[2]) : ((string, string, string)?)null;
            }
            catch (Exception) { return null; }
        }

        // ⚙ konto poczty: adres, hasło, serwer (podpowiadany z adresu); „Sprawdź” łączy się od razu i mówi wynik
        void UstawPoczte()
        {
            var o = new Window { Title = T("📧 Poczta – konto"), Owner = win, Width = 960, Height = 540, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var sp = new StackPanel { Margin = new Thickness(28, 20, 28, 20) };
            sp.Children.Add(new TextBlock { Text = T("📧 Poczta – konto"), FontSize = 26, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = T("Asystent czyta tylko, od kogo jest nowy list i jaki ma temat – niczego nie zmienia. Gmail: zamiast zwykłego hasła wpisz „hasło aplikacji” (Konto Google → Bezpieczeństwo). Hasło jest zaszyfrowane na tym komputerze."), TextWrapping = TextWrapping.Wrap, FontSize = 15, Margin = new Thickness(0, 6, 0, 12), Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC) });
            var k = KontoPoczty();
            TextBox Pole(string etykieta, string w) { sp.Children.Add(new TextBlock { Text = etykieta, FontSize = 15, Margin = new Thickness(0, 4, 0, 2) }); var b = new TextBox { Text = w ?? "", FontSize = 18, Padding = new Thickness(6), Background = Velivo.VelivoTlo.Pole, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.Linia }; sp.Children.Add(b); return b; }
            var adres = Pole(T("Adres e-mail"), k?.adres);
            sp.Children.Add(new TextBlock { Text = T("Hasło"), FontSize = 15, Margin = new Thickness(0, 4, 0, 2) });
            var haslo = new PasswordBox { Password = k?.haslo ?? "", FontSize = 18, Padding = new Thickness(6), Background = Velivo.VelivoTlo.Pole, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.Linia }; sp.Children.Add(haslo);
            var serwer = Pole(T("Serwer poczty (uzupełnia się sam)"), k?.serwer);
            adres.LostFocus += (s, e) => { if (serwer.Text.Trim().Length == 0 && adres.Text.Contains("@")) serwer.Text = SerwerDla(adres.Text.Trim()); };
            var wynik = new TextBlock { FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) };
            var rz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var zap = Szeroki("✓ " + T("Zapisz i sprawdź"), async () =>
            {
              try
              {
                if (serwer.Text.Trim().Length == 0) serwer.Text = SerwerDla(adres.Text.Trim());
                var dane = adres.Text.Trim() + "\n" + haslo.Password + "\n" + serwer.Text.Trim();
                try { Directory.CreateDirectory(Mowa.Folder); File.WriteAllBytes(PlikPoczty, ProtectedData.Protect(Encoding.UTF8.GetBytes(dane), null, DataProtectionScope.CurrentUser)); } catch (Exception ex) { wynik.Text = ex.Message; return; }
                wynik.Text = T("Sprawdzam…");
                var (l, blad) = await Task.Run(() => NowePoczty(1));
                wynik.Text = blad ?? T("✓ Połączono. Nowych listów: ") + l.Count;
              }
              catch (Exception ex) { wynik.Text = ex.Message; }
            });
            zap.Width = 320; rz.Children.Add(zap);
            var zam = Szeroki(T("Zamknij"), o.Close); zam.Width = 200; zam.Margin = new Thickness(12, 0, 0, 10); rz.Children.Add(zam);
            sp.Children.Add(rz); sp.Children.Add(wynik);
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        // „poczta”, „przeczytaj pocztę”, kafelek: nowe listy (najwyżej 5 najnowszych) - nadawca i temat na głos
        async void Poczta()
        {
          try
          {
            if (KontoPoczty() == null) { Dymek(T("Najpierw podaj konto poczty – otwieram ustawienia poczty."), false, true); UstawPoczte(); return; }
            Dymek(T("Sprawdzam pocztę…"), false, false);
            var (l, blad) = await Task.Run(() => NowePoczty(5));
            if (blad != null) { Dymek(T("Nie udało się sprawdzić poczty: ") + blad, false, true); return; }
            if (l.Count == 0) { Dymek(T("Nie masz nowych listów."), false, true); return; }
            Dymek((l.Count == 1 ? T("Masz 1 nowy list. ") : T("Nowe listy: ") + l.Count + ". ") + string.Join(" ", l.Select((x, i) => (i + 1) + ". " + T("Od: ") + x.od + ". " + T("Temat: ") + x.temat + ".")), false, true);
          }
          catch (Exception ex) { Mowa.Dziennik("poczta: " + ex.Message); }
        }

        static readonly Encoding Bajty = Encoding.GetEncoding(28591);   // ISO-8859-1: każdy bajt = jeden znak - treść listu bez przekłamań, kodowanie części ustalane potem

        // IMAP tylko do odczytu: LOGIN, EXAMINE (skrzynka bez zmian), praca, LOGOUT; „p(polecenie)” zwraca wiersze odpowiedzi, błąd serwera = wyjątek
        static (W wynik, string blad) Imap<W>(Func<Func<string, List<string>>, int, W> praca)
        {
            var k = KontoPoczty();
            if (k == null) return (default(W), T("brak konta"));
            try
            {
                using (var tcp = new TcpClient())
                {
                    if (!tcp.ConnectAsync(k.Value.serwer, 993).Wait(8000)) return (default(W), T("serwer ") + k.Value.serwer + T(" nie odpowiada"));
                    using (var ssl = new SslStream(tcp.GetStream()))
                    {
                        ssl.ReadTimeout = ssl.WriteTimeout = 20000;
                        ssl.AuthenticateAsClient(k.Value.serwer);
                        var r = new StreamReader(ssl, Bajty); r.ReadLine();
                        int nr = 0;
                        List<string> P(string cmd)
                        {
                            var tag = "a" + (++nr); var b = Encoding.UTF8.GetBytes(tag + " " + cmd + "\r\n"); ssl.Write(b, 0, b.Length); ssl.Flush();
                            var l = new List<string>(); string x;
                            while ((x = r.ReadLine()) != null) { if (x.StartsWith(tag + " ")) { if (!x.StartsWith(tag + " OK")) throw new IOException(x.Substring(tag.Length + 1)); break; } l.Add(x); }
                            return l;
                        }
                        string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                        try { P("LOGIN " + Q(k.Value.adres) + " " + Q(k.Value.haslo)); }
                        catch (IOException ex) { return (default(W), T("serwer nie przyjął adresu lub hasła (Gmail: potrzebne hasło aplikacji)") + " – " + ex.Message); }
                        var ex0 = P("EXAMINE INBOX"); var me = ex0.Select(x => Regex.Match(x, @"^\* (\d+) EXISTS")).FirstOrDefault(m => m.Success);
                        var w = praca(P, me != null ? int.Parse(me.Groups[1].Value) : 0);
                        try { P("LOGOUT"); } catch (Exception) { }
                        return (w, null);
                    }
                }
            }
            catch (Exception ex) { return (default(W), ex.InnerException?.Message ?? ex.Message); }
        }

        static string Naglowek(string h, string nazwa)
        {
            h = Regex.Replace(h, @"\r?\n[ \t]+", " ");   // nagłówki zawinięte w kilka wierszy
            var m = Regex.Match(h, "^" + nazwa + ":[ \t]*(.*)$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? Dekoduj(Utf8(m.Groups[1].Value.Trim())) : "";
        }
        static string Utf8(string s) { var b = Bajty.GetBytes(s); try { return new UTF8Encoding(false, true).GetString(b); } catch (Exception) { return s; } }   // nagłówek bez kodowania, ale w UTF-8
        static string Nadawca(string od) { var m = Regex.Match(od, "^\"?([^\"<]+?)\"?\\s*<"); return m.Success ? m.Groups[1].Value.Trim() : od; }

        // nieprzeczytane: nagłówki From / Subject najnowszych (BODY.PEEK - list zostaje nieprzeczytany)
        static (List<(string od, string temat)> listy, string blad) NowePoczty(int ile) => Imap((P, ile0) =>
        {
            var wyn = new List<(string, string)>();
            var nums = P("SEARCH UNSEEN").Where(x => x.StartsWith("* SEARCH")).SelectMany(x => x.Substring(8).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).OrderByDescending(n => n).ToList();
            foreach (var n in nums.Take(ile))
            {
                var h = string.Join("\n", P("FETCH " + n + " (BODY.PEEK[HEADER.FIELDS (FROM SUBJECT)])"));
                wyn.Add((Nadawca(Naglowek(h, "From")), Naglowek(h, "Subject")));
            }
            return wyn;
        });

        internal sealed class List_ { public int Nr, Ile; public string Od, Temat, Data, Tresc, Link; }

        // jeden list (numer w skrzynce; 0 = najnowszy): nagłówki i treść (pierwsze 300 KB), bez oznaczania jako przeczytany; link do niego w poczcie w przeglądarce
        static (List_ list, string blad) Pobierz(int nr) => Imap((P, ile) =>
        {
            if (ile == 0) return null;
            int n = nr <= 0 || nr > ile ? ile : nr;
            var linie = P("FETCH " + n + " (BODY.PEEK[]<0.300000>)");
            var surowy = string.Join("\r\n", linie.Skip(1).Take(Math.Max(0, linie.Count - 2)));   // bez wiersza „* n FETCH … {rozmiar}” i końcowego „)”
            int g = surowy.IndexOf("\r\n\r\n"); var h = g < 0 ? surowy : surowy.Substring(0, g); var c = g < 0 ? "" : surowy.Substring(g + 4);
            var l = new List_ { Nr = n, Ile = ile, Od = Nadawca(Naglowek(h, "From")), Temat = Naglowek(h, "Subject"), Data = Naglowek(h, "Date"), Tresc = Tekst(h, c) };
            if (DateTime.TryParse(Regex.Replace(l.Data, @"\s*\(.*\)$", ""), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) l.Data = d.ToString("dddd, d MMMM, HH:mm", En ? System.Globalization.CultureInfo.GetCultureInfo("en-GB") : System.Globalization.CultureInfo.GetCultureInfo("pl-PL"));
            var k = KontoPoczty();
            if (k?.serwer == "imap.gmail.com")   // Gmail: identyfikator wątku = link prosto do tego listu
                try { var t = P("FETCH " + n + " (X-GM-THRID)").Select(x => Regex.Match(x, @"X-GM-THRID (\d+)")).FirstOrDefault(m => m.Success); if (t != null) l.Link = "https://mail.google.com/mail/u/0/#all/" + ulong.Parse(t.Groups[1].Value).ToString("x"); } catch (Exception) { }
            if (l.Link == null) l.Link = PocztaWww(k?.adres);
            return l;
        });

        // treść do czytania: pierwsza część text/plain (albo text/html bez znaczników), z kodowaniem przesyłania i znakami z nagłówka części
        static string Tekst(string h, string c)
        {
            var typ = Naglowek(h, "Content-Type"); var kod = Naglowek(h, "Content-Transfer-Encoding").ToLowerInvariant();
            var mb = Regex.Match(typ, "boundary=\"?([^\";]+)\"?", RegexOptions.IgnoreCase);
            if (typ.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase) && mb.Success)
            {
                var czesci = c.Split(new[] { "--" + mb.Groups[1].Value }, StringSplitOptions.None).Skip(1).Where(x => !x.StartsWith("--")).ToList();
                string html = null;
                foreach (var cz in czesci)
                {
                    var x = cz.TrimStart('\r', '\n'); int g = x.IndexOf("\r\n\r\n"); if (g < 0) continue;
                    var hh = x.Substring(0, g); var t = Naglowek(hh, "Content-Type").ToLowerInvariant();
                    if (Naglowek(hh, "Content-Disposition").StartsWith("attachment", StringComparison.OrdinalIgnoreCase)) continue;
                    if (t.StartsWith("text/plain") || t.Length == 0 || t.StartsWith("multipart/")) { var w = Tekst(hh, x.Substring(g + 4)); if (!string.IsNullOrWhiteSpace(w)) return w; }
                    else if (t.StartsWith("text/html") && html == null) html = Tekst(hh, x.Substring(g + 4));
                }
                return html ?? "";
            }
            byte[] b;
            if (kod == "base64") { try { b = Convert.FromBase64String(Regex.Replace(c, @"[^A-Za-z0-9+/=]", "")); } catch (Exception) { b = Bajty.GetBytes(c); } }
            else if (kod == "quoted-printable")
            {
                var l = new List<byte>(); c = Regex.Replace(c, "=\r?\n", "");
                for (int i = 0; i < c.Length; i++) { if (c[i] == '=' && i + 2 < c.Length && Uri.IsHexDigit(c[i + 1]) && Uri.IsHexDigit(c[i + 2])) { l.Add(Convert.ToByte(c.Substring(i + 1, 2), 16)); i += 2; } else l.Add((byte)c[i]); }
                b = l.ToArray();
            }
            else b = Bajty.GetBytes(c);
            var mc = Regex.Match(typ, "charset=\"?([^\";]+)", RegexOptions.IgnoreCase); Encoding e;
            try { e = mc.Success ? Encoding.GetEncoding(mc.Groups[1].Value.Trim()) : Encoding.UTF8; } catch (Exception) { e = Encoding.UTF8; }
            var tekst = e.GetString(b);
            if (typ.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
            {
                tekst = Regex.Replace(tekst, @"<(script|style)[\s\S]*?</\1>", "", RegexOptions.IgnoreCase);
                tekst = Regex.Replace(tekst, @"<(br|/p|/div|/tr|/h\d)[^>]*>", "\n", RegexOptions.IgnoreCase);
                tekst = System.Net.WebUtility.HtmlDecode(Regex.Replace(tekst, "<[^>]+>", ""));
            }
            return Regex.Replace(Regex.Replace(tekst, @"[ \t]+", " "), @"(\s*\n){3,}", "\n\n").Trim();
        }

        // poczta w przeglądarce (skrzynka odbiorcza dostawcy)
        static string PocztaWww(string adres)
        {
            var d = (adres ?? "").Split('@').LastOrDefault()?.ToLowerInvariant() ?? "";
            switch (d)
            {
                case "gmail.com": case "googlemail.com": return "https://mail.google.com/mail/u/0/#inbox";
                case "onet.pl": case "op.pl": case "onet.eu": case "vp.pl": return "https://poczta.onet.pl";
                case "wp.pl": return "https://poczta.wp.pl";
                case "o2.pl": case "tlen.pl": return "https://poczta.o2.pl";
                case "interia.pl": case "interia.eu": case "poczta.fm": return "https://poczta.interia.pl";
                case "outlook.com": case "hotmail.com": case "live.com": return "https://outlook.live.com/mail/0/inbox";
                case "icloud.com": case "me.com": return "https://www.icloud.com/mail";
                case "yahoo.com": return "https://mail.yahoo.com";
                default: return null;
            }
        }

        // 📧 okno listu: duże litery, od kogo, temat, kiedy, treść; czyta na głos; starszy / nowszy; ten list w poczcie w przeglądarce
        Window listWin; List_ listTeraz;
        async void OknoListu(int nr)
        {
          try
          {
            if (KontoPoczty() == null) { Dymek(T("Najpierw podaj konto poczty – otwieram ustawienia poczty."), false, true); UstawPoczte(); return; }
            var (l, blad) = await Task.Run(() => Pobierz(nr));
            if (blad != null) { Dymek(T("Nie udało się sprawdzić poczty: ") + blad, false, true); return; }
            if (l == null) { Dymek(T("Skrzynka odbiorcza jest pusta."), false, true); return; }
            listTeraz = l;
            if (listWin == null)
            {
                listWin = new Window { Owner = win.IsVisible ? win : null, Width = 1120, Height = 630, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
                listWin.Closed += (s, e) => { listWin = null; Glos.Stop(); glos?.SpeakAsyncCancelAll(); };
                listWin.KeyDown += (s, e) => { if (e.Key == Key.Escape) listWin.Close(); else if (e.Key == Key.Left) OknoListu(listTeraz.Nr - 1); else if (e.Key == Key.Right && listTeraz.Nr < listTeraz.Ile) OknoListu(listTeraz.Nr + 1); };
            }
            listWin.Title = "📧 " + l.Temat;
            var g = new DockPanel { Margin = new Thickness(24, 18, 24, 18) };
            var gora = new StackPanel(); DockPanel.SetDock(gora, Dock.Top);
            gora.Children.Add(new TextBlock { Text = T("Od: ") + l.Od, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            gora.Children.Add(new TextBlock { Text = l.Temat, FontSize = 28, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 2) });
            gora.Children.Add(new TextBlock { Text = l.Data + "  ·  " + T("list ") + (l.Ile - l.Nr + 1) + T(" od najnowszego"), FontSize = 15, Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC), Margin = new Thickness(0, 0, 0, 10) });
            g.Children.Add(gora);
            var dol = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom);
            Button B(string t, Action a) { var b = Szeroki(t, a); b.Width = 250; b.Margin = new Thickness(0, 0, 12, 0); return b; }
            dol.Children.Add(B("🔊 " + T("Przeczytaj"), () => Powiedz(T("Od: ") + l.Od + ". " + T("Temat: ") + l.Temat + ". " + l.Tresc)));
            if (l.Nr > 1) dol.Children.Add(B("◀ " + T("Starszy"), () => OknoListu(l.Nr - 1)));
            if (l.Nr < l.Ile) dol.Children.Add(B(T("Nowszy") + " ▶", () => OknoListu(l.Nr + 1)));
            if (l.Link != null) dol.Children.Add(B("🌐 " + T("Otwórz w poczcie"), () => Otworz(l.Link, T("Poczta"))));
            g.Children.Add(dol);
            g.Children.Add(new Border { Background = Velivo.VelivoTlo.Karta, CornerRadius = new CornerRadius(14), Padding = new Thickness(18), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new TextBlock { Text = string.IsNullOrWhiteSpace(l.Tresc) ? T("(list bez treści tekstowej)") : l.Tresc, FontSize = 22, TextWrapping = TextWrapping.Wrap } } });
            listWin.Content = g; Velivo.VelivoTlo.Podpis(listWin);
            listWin.Show(); listWin.Activate();
            Powiedz(T("Od: ") + l.Od + ". " + T("Temat: ") + l.Temat + ". " + T("Powiedz: przeczytaj, żebym przeczytał treść."));
          }
          catch (Exception ex) { Mowa.Dziennik("list: " + ex.Message); }
        }

        // =?UTF-8?B?…?= i =?ISO-8859-2?Q?…?= w nagłówkach
        static string Dekoduj(string s) => Regex.Replace(Regex.Replace(s, @"\?=\s+=\?", "?==?"), @"=\?([^?]+)\?([BbQq])\?([^?]*)\?=", m =>
        {
            try
            {
                var kod = Encoding.GetEncoding(m.Groups[1].Value); var t = m.Groups[3].Value;
                if (m.Groups[2].Value.ToUpperInvariant() == "B") return kod.GetString(Convert.FromBase64String(t));
                var b = new List<byte>(); t = t.Replace('_', ' ');
                for (int i = 0; i < t.Length; i++) { if (t[i] == '=' && i + 2 < t.Length) { b.Add(Convert.ToByte(t.Substring(i + 1, 2), 16)); i += 2; } else b.Add((byte)t[i]); }
                return kod.GetString(b.ToArray());
            }
            catch (Exception) { return m.Value; }
        });
    }
}
