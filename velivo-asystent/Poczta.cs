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

        // IMAP: LOGIN, EXAMINE (tylko odczyt - nic się nie zmienia na serwerze), SEARCH UNSEEN, nagłówki From / Subject najnowszych
        static (List<(string od, string temat)> listy, string blad) NowePoczty(int ile)
        {
            var k = KontoPoczty(); var wyn = new List<(string, string)>();
            if (k == null) return (wyn, T("brak konta"));
            try
            {
                using (var tcp = new TcpClient()) 
                {
                    if (!tcp.ConnectAsync(k.Value.serwer, 993).Wait(8000)) return (wyn, T("serwer ") + k.Value.serwer + T(" nie odpowiada"));
                    using (var ssl = new SslStream(tcp.GetStream()))
                    {
                        ssl.ReadTimeout = ssl.WriteTimeout = 15000;
                        ssl.AuthenticateAsClient(k.Value.serwer);
                        var r = new StreamReader(ssl, new UTF8Encoding(false)); r.ReadLine();
                        int nr = 0;
                        List<string> Pol(string cmd)
                        {
                            var tag = "a" + (++nr); var b = Encoding.UTF8.GetBytes(tag + " " + cmd + "\r\n"); ssl.Write(b, 0, b.Length); ssl.Flush();
                            var l = new List<string>(); string x;
                            while ((x = r.ReadLine()) != null) { if (x.StartsWith(tag + " ")) { if (!x.StartsWith(tag + " OK")) throw new IOException(x.Substring(tag.Length + 1)); break; } l.Add(x); }
                            return l;
                        }
                        string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
                        try { Pol("LOGIN " + Q(k.Value.adres) + " " + Q(k.Value.haslo)); }
                        catch (IOException ex) { return (wyn, T("serwer nie przyjął adresu lub hasła (Gmail: potrzebne hasło aplikacji)") + " – " + ex.Message); }
                        Pol("EXAMINE INBOX");
                        var nums = Pol("SEARCH UNSEEN").Where(x => x.StartsWith("* SEARCH")).SelectMany(x => x.Substring(8).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).OrderByDescending(n => n).ToList();
                        foreach (var n in nums.Take(ile))
                        {
                            var h = string.Join("\n", Pol("FETCH " + n + " (BODY.PEEK[HEADER.FIELDS (FROM SUBJECT)])"));
                            h = Regex.Replace(h, @"\r?\n[ \t]+", " ");   // nagłówki zawinięte w kilka wierszy
                            string Pole(string nazwa) { var m = Regex.Match(h, "^" + nazwa + ":\\s*(.*)$", RegexOptions.Multiline | RegexOptions.IgnoreCase); return m.Success ? Dekoduj(m.Groups[1].Value.Trim()) : ""; }
                            var od = Pole("From"); var mo = Regex.Match(od, "^\"?([^\"<]+?)\"?\\s*<"); if (mo.Success) od = mo.Groups[1].Value.Trim();
                            wyn.Add((od, Pole("Subject")));
                        }
                        try { Pol("LOGOUT"); } catch (Exception) { }
                        return (wyn, null);
                    }
                }
            }
            catch (Exception ex) { return (wyn, ex.InnerException?.Message ?? ex.Message); }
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
