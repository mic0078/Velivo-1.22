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
using Microsoft.Win32;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 📧 poczta na głos (jedno lub kilka kont): IMAP (port 993, szyfrowane), tylko odczyt nagłówków nieprzeczytanych listów - od kogo i temat, bez oznaczania jako przeczytane.
    // Konta: najpierw znalezione w programach pocztowych tego komputera (Outlook, Thunderbird, konto Microsoft z Windows), do tego własne; hasła zaszyfrowane dla tego konta Windows (DPAPI).
    partial class App
    {
        static readonly string PlikPoczty = Path.Combine(Mowa.Folder, "poczta.dat");
        internal sealed class Konto { public string Adres, Haslo, Serwer, Skad; }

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

        // Outlook.com / Hotmail / Live: Microsoft nie wpuszcza programów samym hasłem (tylko logowanie przez przeglądarkę – w Asystencie jeszcze go nie ma)
        static bool TylkoMicrosoft(string adres) => Regex.IsMatch(adres ?? "", @"@(outlook|hotmail|live|msn)\.[a-z.]+$", RegexOptions.IgnoreCase);

        // poczta.dat: po 3 wiersze na konto (adres, hasło, serwer) - dawny zapis jednego konta czyta się tak samo
        static List<Konto> KontaPoczty()
        {
            var w = new List<Konto>();
            try
            {
                if (!File.Exists(PlikPoczty)) return w;
                var t = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PlikPoczty), null, DataProtectionScope.CurrentUser)).Split('\n');
                for (int i = 0; i + 2 < t.Length; i += 3) if (t[i].Contains("@")) w.Add(new Konto { Adres = t[i], Haslo = t[i + 1], Serwer = t[i + 2] });
            }
            catch (Exception ex) { Mowa.Dziennik("poczta.dat: " + ex.Message); }
            return w;
        }

        static void ZapiszKonta(List<Konto> k)
        {
            Directory.CreateDirectory(Mowa.Folder);
            if (k.Count == 0) { File.Delete(PlikPoczty); return; }
            var dane = string.Join("\n", k.Select(x => x.Adres + "\n" + x.Haslo + "\n" + x.Serwer));
            File.WriteAllBytes(PlikPoczty, ProtectedData.Protect(Encoding.UTF8.GetBytes(dane), null, DataProtectionScope.CurrentUser));
        }

        // konta z programów pocztowych tego komputera: tylko adres i serwer - haseł innych programów nie czytamy
        static List<Konto> ZnalezioneKonta()
        {
            var w = new List<Konto>();
            void Dodaj(string adres, string serwer, string skad)
            {
                adres = (adres ?? "").Trim().Trim('\0');
                if (!Regex.IsMatch(adres, @"^[^@\s]+@[^@\s]+\.[^@\s]+$") || w.Any(x => x.Adres.Equals(adres, StringComparison.OrdinalIgnoreCase))) return;
                serwer = (serwer ?? "").Trim().Trim('\0');
                w.Add(new Konto { Adres = adres, Serwer = serwer.Length > 0 ? serwer : SerwerDla(adres), Skad = skad });
            }
            string Wart(RegistryKey k, string n) { var v = k.GetValue(n); return v is byte[] b ? Encoding.Unicode.GetString(b).TrimEnd('\0') : v as string; }
            try
            {
                foreach (var wer in new[] { "16.0", "15.0" })
                    using (var p = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office\" + wer + @"\Outlook\Profiles"))
                        if (p != null)
                            foreach (var prof in p.GetSubKeyNames())
                                using (var a = p.OpenSubKey(prof + @"\9375CFF0413111d3B88A00104B2A6676"))
                                    if (a != null)
                                        foreach (var n in a.GetSubKeyNames())
                                            using (var k = a.OpenSubKey(n))
                                                if (k != null) Dodaj(Wart(k, "Email") ?? Wart(k, "Account Name"), Wart(k, "IMAP Server"), "Outlook");
            }
            catch (Exception ex) { Mowa.Dziennik("konta Outlook: " + ex.Message); }
            try
            {
                var tb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Thunderbird", "Profiles");
                if (Directory.Exists(tb))
                    foreach (var pr in Directory.GetDirectories(tb))
                    {
                        var f = Path.Combine(pr, "prefs.js"); if (!File.Exists(f)) continue;
                        var u = new Dictionary<string, string>();
                        foreach (Match m in Regex.Matches(File.ReadAllText(f), @"user_pref\(""mail\.server\.(server\d+)\.(hostname|type|userName)"",\s*""([^""]*)""\)")) u[m.Groups[1].Value + "." + m.Groups[2].Value] = m.Groups[3].Value;
                        foreach (var t in u.Where(x => x.Key.EndsWith(".type")).ToList())
                        {
                            var id = t.Key.Substring(0, t.Key.Length - 5);
                            u.TryGetValue(id + ".userName", out var adr); u.TryGetValue(id + ".hostname", out var h);
                            if (t.Value == "imap" || t.Value == "pop3") Dodaj(adr, t.Value == "imap" ? h : null, "Thunderbird");
                        }
                    }
            }
            catch (Exception ex) { Mowa.Dziennik("konta Thunderbird: " + ex.Message); }
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\IdentityCRL\UserExtendedProperties"))
                    if (k != null) foreach (var n in k.GetSubKeyNames()) Dodaj(n, null, T("konto Microsoft w Windows"));
            }
            catch (Exception ex) { Mowa.Dziennik("konta Windows: " + ex.Message); }
            return w;
        }

        // ⚙ konta poczty (okno 16:9): z lewej znalezione na komputerze i już dodane, z prawej adres / hasło / serwer; „Zapisz i sprawdź” łączy się od razu
        void UstawPoczte()
        {
            var o = new Window { Title = T("📧 Poczta – konta"), Owner = win, Width = 1120, Height = 630, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var szary = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC);
            var g = new Grid { Margin = new Thickness(24, 16, 24, 16) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var lewa = new DockPanel(); g.Children.Add(lewa);
            var prawa = new StackPanel(); Grid.SetColumn(prawa, 2); g.Children.Add(prawa);
            var naglowek = new TextBlock { Text = T("📧 Poczta – konta"), FontSize = 26, FontWeight = FontWeights.SemiBold }; DockPanel.SetDock(naglowek, Dock.Top); lewa.Children.Add(naglowek);
            var opis = new TextBlock { Text = T("Kliknij konto znalezione na tym komputerze – adres i serwer wpiszą się same, podaj tylko hasło. Konta spoza tej listy wpisz z prawej."), TextWrapping = TextWrapping.Wrap, FontSize = 15, Foreground = szary, Margin = new Thickness(0, 4, 0, 8) }; DockPanel.SetDock(opis, Dock.Top); lewa.Children.Add(opis);
            var lista = new StackPanel();
            lewa.Children.Add(new Border { Background = Velivo.VelivoTlo.Karta, CornerRadius = new CornerRadius(12), Padding = new Thickness(10), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = lista } });

            TextBlock Etyk(string t) { var e = new TextBlock { Text = t, FontSize = 15, Margin = new Thickness(0, 6, 0, 2) }; prawa.Children.Add(e); return e; }
            TextBox Pole() { var b = new TextBox { FontSize = 18, Padding = new Thickness(6), Background = Velivo.VelivoTlo.Pole, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.Linia }; prawa.Children.Add(b); return b; }
            var tytul = new TextBlock { Text = T("Nowe konto"), FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0) }; prawa.Children.Add(tytul);
            Etyk(T("Adres e-mail")); var adres = Pole();
            Etyk(T("Hasło")); var haslo = new PasswordBox { FontSize = 18, Padding = new Thickness(6), Background = Velivo.VelivoTlo.Pole, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.Linia }; prawa.Children.Add(haslo);
            Etyk(T("Serwer poczty (uzupełnia się sam)")); var serwer = Pole();
            var rada = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = szary, Margin = new Thickness(0, 8, 0, 0) }; prawa.Children.Add(rada);
            void Rada()
            {
                var a = adres.Text.Trim().ToLowerInvariant();
                rada.Text = TylkoMicrosoft(a) ? T("Outlook.com / Hotmail: Microsoft nie wpuszcza programów samym hasłem – logowanie przez przeglądarkę NIE ZAIMPLEMENTOWANE w Asystencie. Konto może nie działać.")
                    : a.EndsWith("@gmail.com") || a.EndsWith("@googlemail.com") ? T("Gmail: zamiast zwykłego hasła wpisz „hasło aplikacji” (Konto Google → Bezpieczeństwo → Hasła do aplikacji).")
                    : T("Asystent tylko czyta listy – niczego nie zmienia ani nie wysyła. Hasło jest zaszyfrowane na tym komputerze.");
            }
            adres.TextChanged += (s, e) => Rada();
            adres.LostFocus += (s, e) => { if (serwer.Text.Trim().Length == 0 && adres.Text.Contains("@")) serwer.Text = SerwerDla(adres.Text.Trim()); };
            var wynik = new TextBlock { FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

            void Wypelnij(Konto k, bool nowe)
            {
                tytul.Text = nowe ? T("Nowe konto") : T("Zmień konto");
                adres.Text = k?.Adres ?? ""; haslo.Password = k?.Haslo ?? ""; serwer.Text = k?.Serwer ?? ""; wynik.Text = ""; Rada();
                if (k != null) haslo.Focus(); else adres.Focus();
            }
            Button Wiersz(string tekst, string podp, Action a) { var b = Szeroki(tekst, a); b.Height = 46; b.FontSize = 16; b.ToolTip = podp; b.Margin = new Thickness(0, 0, 0, 6); return b; }
            void Lista()
            {
                lista.Children.Clear();
                var moje = KontaPoczty();
                lista.Children.Add(new TextBlock { Text = T("Twoje konta w Asystencie"), FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 6) });
                if (moje.Count == 0) lista.Children.Add(new TextBlock { Text = T("jeszcze żadnego"), FontSize = 15, Foreground = szary, Margin = new Thickness(2, 0, 0, 8) });
                foreach (var k in moje)
                {
                    var r = new DockPanel { Margin = new Thickness(0, 0, 0, 0) };
                    var del = Wiersz("🗑", T("Usuń to konto z Asystenta"), () =>
                    {
                        if (MessageBox.Show(o, T("Usunąć z Asystenta konto ") + k.Adres + "?", "Velivo Asystent", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                        try { ZapiszKonta(KontaPoczty().Where(x => !x.Adres.Equals(k.Adres, StringComparison.OrdinalIgnoreCase)).ToList()); } catch (Exception ex) { wynik.Text = ex.Message; }
                        Lista(); Wypelnij(null, true);
                    });
                    del.Width = 56; del.Margin = new Thickness(6, 0, 0, 6); del.HorizontalContentAlignment = HorizontalAlignment.Center; DockPanel.SetDock(del, Dock.Right); r.Children.Add(del);
                    r.Children.Add(Wiersz("✓ " + k.Adres, T("Kliknij, aby zmienić hasło lub serwer"), () => Wypelnij(k, false)));
                    lista.Children.Add(r);
                }
                var zn = ZnalezioneKonta().Where(x => !moje.Any(m => m.Adres.Equals(x.Adres, StringComparison.OrdinalIgnoreCase))).ToList();
                lista.Children.Add(new TextBlock { Text = T("Znalezione na tym komputerze"), FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 10, 0, 6) });
                if (zn.Count == 0) lista.Children.Add(new TextBlock { Text = T("nie znalazłem kont w Outlooku, Thunderbirdzie ani w Windows – wpisz konto z prawej"), FontSize = 15, Foreground = szary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, 8) });
                foreach (var k in zn) lista.Children.Add(Wiersz("＋ " + k.Adres + "  ·  " + k.Skad, T("Kliknij – adres i serwer wpiszą się same, podaj hasło"), () => Wypelnij(k, true)));
                lista.Children.Add(Wiersz("＋ " + T("Inne konto…"), T("Konto, którego nie ma na liście – wpisz adres, hasło i serwer"), () => Wypelnij(null, true)));
            }

            var rz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            var zap = Szeroki("✓ " + T("Zapisz i sprawdź"), async () =>
            {
              try
              {
                var a = adres.Text.Trim();
                if (!a.Contains("@")) { wynik.Text = T("Wpisz adres e-mail."); return; }
                if (serwer.Text.Trim().Length == 0) serwer.Text = SerwerDla(a);
                var k = new Konto { Adres = a, Haslo = haslo.Password, Serwer = serwer.Text.Trim() };
                var wsz = KontaPoczty(); int i = wsz.FindIndex(x => x.Adres.Equals(a, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) wsz[i] = k; else wsz.Add(k);
                try { ZapiszKonta(wsz); } catch (Exception ex) { wynik.Text = ex.Message; return; }
                Lista(); tytul.Text = T("Zmień konto");
                wynik.Text = T("Sprawdzam…");
                var (n, blad) = await Task.Run(() => Imap(k, (P, ile) => NieprzeczytaneNr(P).Count));
                wynik.Text = blad ?? T("✓ Połączono. Nowych listów: ") + n;
              }
              catch (Exception ex) { wynik.Text = ex.Message; }
            });
            zap.Width = 300; rz.Children.Add(zap);
            var zam = Szeroki(T("Zamknij"), o.Close); zam.Width = 180; zam.Margin = new Thickness(12, 0, 0, 10); rz.Children.Add(zam);
            prawa.Children.Add(rz); prawa.Children.Add(wynik);

            var moje0 = KontaPoczty();
            Lista(); Wypelnij(moje0.Count == 1 ? moje0[0] : null, moje0.Count != 1);
            o.Content = g; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        // „poczta”, „przeczytaj pocztę”, kafelek: nowe listy (najwyżej 5 najnowszych) - nadawca i temat na głos
        async void Poczta()
        {
          try
          {
            if (KontaPoczty().Count == 0) { OtworzPoczte(); return; }   // bez konta z hasłem: poczta w przeglądarce
            Dymek(T("Sprawdzam pocztę…"), false, false);
            var konta = KontaPoczty();
            var wyn = await Task.Run(() => konta.Select(k => (k, w: Imap(k, (P, ile) => NoweNaglowki(P, 5)))).ToList());
            var bledy = wyn.Where(x => x.w.blad != null).Select(x => x.k.Adres + ": " + x.w.blad).ToList();
            bledy.ForEach(b => Mowa.Dziennik("poczta: " + b));
            if (bledy.Count == konta.Count) { PocztaWPrzegladarce(konta[0].Adres); return; }   // żadne konto z hasłem nie działa - poczta w przeglądarce
            var l = wyn.Where(x => x.w.blad == null).SelectMany(x => x.w.wynik.Select(n => (n.od, n.temat, konto: x.k.Adres))).Take(5).ToList();
            var bl = bledy.Count > 0 ? " " + T("Nie udało się sprawdzić: ") + string.Join(", ", wyn.Where(x => x.w.blad != null).Select(x => x.k.Adres)) + "." : "";
            if (l.Count == 0) { Dymek(T("Nie masz nowych listów.") + bl, false, true); return; }
            Dymek((l.Count == 1 ? T("Masz 1 nowy list. ") : T("Nowe listy: ") + l.Count + ". ") + string.Join(" ", l.Select((x, i) => (i + 1) + ". " + T("Od: ") + x.od + ". " + T("Temat: ") + x.temat + "." + (konta.Count > 1 ? " (" + x.konto + ")" : ""))) + bl, false, true);
          }
          catch (Exception ex) { Mowa.Dziennik("poczta: " + ex.Message); }
        }

        static readonly Encoding Bajty = Encoding.GetEncoding(28591);   // ISO-8859-1: każdy bajt = jeden znak - treść listu bez przekłamań, kodowanie części ustalane potem

        // IMAP tylko do odczytu: LOGIN, EXAMINE (skrzynka bez zmian), praca, LOGOUT; „p(polecenie)” zwraca wiersze odpowiedzi, błąd serwera = wyjątek
        static (W wynik, string blad) Imap<W>(Konto konto, Func<Func<string, List<string>>, int, W> praca)
        {
            var k = (adres: konto.Adres, haslo: konto.Haslo, serwer: konto.Serwer);
            try
            {
                using (var tcp = new TcpClient())
                {
                    if (!tcp.ConnectAsync(k.serwer, 993).Wait(8000)) return (default(W), T("serwer ") + k.serwer + T(" nie odpowiada"));
                    using (var ssl = new SslStream(tcp.GetStream()))
                    {
                        ssl.ReadTimeout = ssl.WriteTimeout = 20000;
                        ssl.AuthenticateAsClient(k.serwer);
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
                        try { P("LOGIN " + Q(k.adres) + " " + Q(k.haslo)); }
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
        static List<int> NieprzeczytaneNr(Func<string, List<string>> P) => P("SEARCH UNSEEN").Where(x => x.StartsWith("* SEARCH")).SelectMany(x => x.Substring(8).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).OrderByDescending(n => n).ToList();

        // nieprzeczytane: nagłówki From / Subject najnowszych (BODY.PEEK - list zostaje nieprzeczytany)
        static List<(string od, string temat)> NoweNaglowki(Func<string, List<string>> P, int ile)
        {
            var wyn = new List<(string, string)>();
            foreach (var n in NieprzeczytaneNr(P).Take(ile))
            {
                var h = string.Join("\n", P("FETCH " + n + " (BODY.PEEK[HEADER.FIELDS (FROM SUBJECT)])"));
                wyn.Add((Nadawca(Naglowek(h, "From")), Naglowek(h, "Subject")));
            }
            return wyn;
        }

        internal sealed class List_ { public int Nr, Ile; public string Od, Temat, Data, Tresc, Link; }

        // jeden list (numer w skrzynce; 0 = najnowszy): nagłówki i treść (pierwsze 300 KB), bez oznaczania jako przeczytany; link do niego w poczcie w przeglądarce
        static (List_ list, string blad) Pobierz(Konto k, int nr) => Imap(k, (P, ile) =>
        {
            if (ile == 0) return null;
            int n = nr <= 0 || nr > ile ? ile : nr;
            var linie = P("FETCH " + n + " (BODY.PEEK[]<0.300000>)");
            var surowy = string.Join("\r\n", linie.Skip(1).Take(Math.Max(0, linie.Count - 2)));   // bez wiersza „* n FETCH … {rozmiar}” i końcowego „)”
            int g = surowy.IndexOf("\r\n\r\n"); var h = g < 0 ? surowy : surowy.Substring(0, g); var c = g < 0 ? "" : surowy.Substring(g + 4);
            var l = new List_ { Nr = n, Ile = ile, Od = Nadawca(Naglowek(h, "From")), Temat = Naglowek(h, "Subject"), Data = Naglowek(h, "Date"), Tresc = Tekst(h, c) };
            if (DateTime.TryParse(Regex.Replace(l.Data, @"\s*\(.*\)$", ""), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) l.Data = d.ToString("dddd, d MMMM, HH:mm", En ? System.Globalization.CultureInfo.GetCultureInfo("en-GB") : System.Globalization.CultureInfo.GetCultureInfo("pl-PL"));
            if (k.Serwer == "imap.gmail.com")   // Gmail: identyfikator wątku = link prosto do tego listu
                try { var t = P("FETCH " + n + " (X-GM-THRID)").Select(x => Regex.Match(x, @"X-GM-THRID (\d+)")).FirstOrDefault(m => m.Success); if (t != null) l.Link = "https://mail.google.com/mail/u/0/#all/" + ulong.Parse(t.Groups[1].Value).ToString("x"); } catch (Exception) { }
            if (l.Link == null) l.Link = PocztaWww(k.Adres);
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
        Window listWin; List_ listTeraz; int listKonto;
        async void OknoListu(int nr)
        {
          try
          {
            var konta = KontaPoczty();
            if (konta.Count == 0) { Dymek(T("Najpierw podaj konto poczty – otwieram ustawienia poczty."), false, true); UstawPoczte(); return; }
            if (listKonto >= konta.Count) listKonto = 0;
            var konto = konta[listKonto];
            var (l, blad) = await Task.Run(() => Pobierz(konto, nr));
            if (blad != null) { Mowa.Dziennik("list: " + konto.Adres + " – " + blad); if (konta.Count == 1) { PocztaWPrzegladarce(konto.Adres); return; } }   // serwer nie wpuścił (np. Gmail bez hasła aplikacji) - poczta w przeglądarce
            else if (l == null) { Dymek(konto.Adres + " – " + T("skrzynka odbiorcza jest pusta."), false, true); if (konta.Count == 1) return; }
            if (l == null) l = new List_ { Od = "", Temat = konto.Adres, Data = "", Tresc = blad ?? T("Skrzynka odbiorcza jest pusta.") };
            listTeraz = l;
            if (listWin == null)
            {
                listWin = new Window { Owner = win.IsVisible ? win : null, Width = 1120, Height = 630, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
                listWin.Closed += (s, e) => { listWin = null; Glos.Stop(); glos?.SpeakAsyncCancelAll(); };
                listWin.KeyDown += (s, e) => { if (e.Key == Key.Escape) listWin.Close(); else if (e.Key == Key.Left && listTeraz.Nr > 1) OknoListu(listTeraz.Nr - 1); else if (e.Key == Key.Right && listTeraz.Nr < listTeraz.Ile) OknoListu(listTeraz.Nr + 1); };
            }
            listWin.Title = "📧 " + l.Temat;
            var g = new DockPanel { Margin = new Thickness(24, 18, 24, 18) };
            var gora = new StackPanel(); DockPanel.SetDock(gora, Dock.Top);
            if (konta.Count > 1)   // kilka kont: skrzynki do wyboru (głosem: „inne konto”)
            {
                var kp = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
                for (int i = 0; i < konta.Count; i++)
                {
                    int ii = i; var b = Szeroki((i == listKonto ? "● " : "○ ") + konta[i].Adres, () => { listKonto = ii; OknoListu(0); });
                    b.Height = 40; b.FontSize = 15; b.Width = double.NaN; b.Padding = new Thickness(12, 0, 12, 0); b.Margin = new Thickness(0, 0, 8, 0); b.ToolTip = T("Pokaż najnowszy list z tej skrzynki");
                    if (i == listKonto) b.FontWeight = FontWeights.Bold;
                    kp.Children.Add(b);
                }
                gora.Children.Add(kp);
            }
            if (l.Ile > 0) gora.Children.Add(new TextBlock { Text = T("Od: ") + l.Od, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            gora.Children.Add(new TextBlock { Text = l.Temat, FontSize = 28, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 2) });
            if (l.Ile > 0) gora.Children.Add(new TextBlock { Text = l.Data + "  ·  " + T("list ") + (l.Ile - l.Nr + 1) + T(" od najnowszego"), FontSize = 15, Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC), Margin = new Thickness(0, 0, 0, 10) });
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
            if (l.Ile > 0) Powiedz(T("Od: ") + l.Od + ". " + T("Temat: ") + l.Temat + ". " + T("Powiedz: przeczytaj, żebym przeczytał treść."));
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
