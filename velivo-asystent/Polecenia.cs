using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 🗣 krok 2: polecenia głosem (Spacja / klik mikrofonu / słowo „Velivo”), odpowiedź w dymku i na głos (głos Windows), nauka słowa „Velivo”
    partial class App
    {
        Border poswiata; TextBlock stanMik, slyszy; StackPanel paski, dymki; ScrollViewer dymkiSv; string info;
        SpeechSynthesizer glos;

        void MowaPodlacz()
        {
            Mowa.Info += t => Dispatcher.BeginInvoke(new Action(() => { info = t; PokazStan(); }));
            Mowa.Zmiana += () => Dispatcher.BeginInvoke(new Action(PokazStan));
            Mowa.Czesciowo += t => Dispatcher.BeginInvoke(new Action(() => { if (slyszy != null) slyszy.Text = "„" + t + "”"; }));
            Mowa.Uslyszal += (t, p) => Dispatcher.BeginInvoke(new Action(() => Wykonaj(t, p)));
            Mowa.Obudzony += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Mowa.Teraz != Mowa.Stan.Czeka || Mowi) return;
                odSlowa = true; System.Media.SystemSounds.Asterisk.Play(); Mowa.Sluchaj();   // okno dopiero przy zrozumianym poleceniu - przypadkowe obudzenie nic nie wyskakuje
            }));
            Glos.Zmiana += () => Dispatcher.BeginInvoke(new Action(PokazStan));
            CzytajStart();
            Mowa.Nauczone = () => Dispatcher.Invoke(() => Moich().Select(m => (m.Fraza, m.Polecenie)).ToList());
            Mowa.Start(); if (Czyta.StartsWith("st:")) Glos.Pobierz(Czyta.Substring(3));   // głos Velivo pobiera się sam w tle (raz), gdy go jeszcze nie ma
        }

        bool Mowi => Glos.Mowi || (glos != null && glos.State == SynthesizerState.Speaking);

        // stan słowami w oknie i kolorem ikony przy zegarze
        void PokazStan()
        {
            var st = Mowa.Teraz;
            D_Ikona(st == Mowa.Stan.Slucha ? System.Drawing.Color.FromArgb(0x7C, 0x5C, 0xFF) : Mowi ? System.Drawing.Color.FromArgb(0x2E, 0xD3, 0xC6) : (System.Drawing.Color?)null);
            if (stanMik == null) return;
            string t; Brush k = Brushes.White;
            if (info != null) { t = info; k = Velivo.VelivoTlo.K(0xFF, 0xFC, 0xD3, 0x4D); }
            else if (st == Mowa.Stan.Slucha) t = T("Słucham…");
            else if (Mowi) t = T("Mówię…");
            else if (st == Mowa.Stan.Uczy) t = T("Mów teraz…");
            else t = Slowo.Gotowe && Mowa.WTle ? T("Czekam – powiedz „Velivo” albo naciśnij Spację") : T("Czekam – naciśnij Spację albo kliknij mikrofon");
            stanMik.Text = t; stanMik.Foreground = k;
            if (st != Mowa.Stan.Slucha) slyszy.Text = "";
            paski.Opacity = st == Mowa.Stan.Slucha ? 1 : 0.35;
            poswiata.Background = st == Mowa.Stan.Slucha ? Velivo.VelivoTlo.K(0x99, 0x7C, 0x5C, 0xFF) : Mowi ? Velivo.VelivoTlo.K(0x80, 0x2E, 0xD3, 0xC6) : Velivo.VelivoTlo.K(0x40, 0x7C, 0x5C, 0xFF);
        }

        string ikonaStan;
        void D_Ikona(System.Drawing.Color? c)
        {
            bool skresl = c == null && !Mowa.WTle; var k = c?.ToArgb() + "|" + skresl;
            if (tray == null || ikonaStan == k) return;
            ikonaStan = k; var stara = tray.Icon; tray.Icon = IkonaB(c, skresl); stara?.Dispose();
            tray.Text = T(skresl ? "Velivo Asystent – nie słucha słowa „Velivo” (Spacja działa)" : c == null ? "Velivo Asystent – czeka (kliknij, aby otworzyć)" : Mowa.Teraz == Mowa.Stan.Slucha ? "Velivo Asystent – słucha" : "Velivo Asystent – mówi");
        }

        void Dymek(string tekst, bool ja, bool mow)
        {
            if (dymki == null) return;
            dymki.Children.Add(new Border
            {
                Background = ja ? Velivo.VelivoTlo.K(0xFF, 0x7C, 0x5C, 0xFF) : Velivo.VelivoTlo.K(0xFF, 0x22, 0x26, 0x34),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), MaxWidth = 440,
                HorizontalAlignment = ja ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Child = new TextBlock { Text = tekst, FontSize = 18, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White }
            });
            while (dymki.Children.Count > 30) dymki.Children.RemoveAt(0);   // rozmowa z tej sesji, bez rośnięcia pamięci
            dymkiSv?.ScrollToEnd();
            if (mow) Powiedz(tekst);
        }

        // 🔊 odpowiedź na głos - głos Velivo (Supertonic), a dopóki się nie pobierze - głos Windows w języku programu (gdy go nie ma, tylko dymek);
        // w trakcie mówienia słowo „Velivo” nie budzi
        string ostatnio;
        // tempo czytania 0,75–1,45 (głos Velivo; głos Windows – odpowiadająca szybkość), „wolniej” / „szybciej”, zapamiętane
        static double Tempo { get { var t = Ust("tempo"); return t != null && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 1.05; } }

        void Powiedz(string tekst)
        {
            try
            {
                glos?.SpeakAsyncCancelAll(); Glos.Stop(); ostatnio = tekst;
                var czysty = Regex.Replace(tekst, @"[^\p{L}\p{N}\s.,:;!?%/–-]", "");
                var cz = Czyta;
                if (cz.StartsWith("st:") && Glos.Powiedz(czysty, En, cz.Substring(3), (float)Tempo)) return;
                if (glos == null)
                {
                    glos = new SpeechSynthesizer(); glos.SetOutputToDefaultAudioDevice();
                    glos.SpeakStarted += (s, e) => Dispatcher.BeginInvoke(new Action(PokazStan));
                    glos.SpeakCompleted += (s, e) => Dispatcher.BeginInvoke(new Action(PokazStan));
                }
                var wsz = glos.GetInstalledVoices().Where(x => x.Enabled).ToList();
                var v = (cz.StartsWith("win:") ? wsz.FirstOrDefault(x => x.VoiceInfo.Name == cz.Substring(4)) : null)   // wybrany głos Windows
                        ?? wsz.FirstOrDefault(x => x.VoiceInfo.Culture.TwoLetterISOLanguageName == (En ? "en" : "pl"));   // głos Velivo jeszcze się pobiera / wybrany zniknął
                if (v == null) return;
                glos.SelectVoice(v.VoiceInfo.Name); glos.Rate = (int)Math.Round((Tempo - 1.05) * 10); glos.SpeakAsync(czysty);
            }
            catch (Exception) { }
        }

        // 🗣 czytający: „st:F1”… (głosy Velivo) albo „win:<nazwa>” (głosy zainstalowane w Windows - każdy język, jaki ma system)
        static string Czyta => Ust("czyta") ?? "st:F1";

        void WybierzCzytajacego()
        {
            var o = new Window { Title = T("🗣 Kto czyta odpowiedzi?"), Owner = win, Width = 960, Height = 540, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var g = new Grid { Margin = new Thickness(24, 18, 24, 18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var nag = new TextBlock { Text = T("🗣 Kto czyta odpowiedzi? Kliknij głos – od razu go usłyszysz."), FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            Grid.SetColumnSpan(nag, 3); g.Children.Add(nag);
            Button Glosik(string id, string nazwa) => Szeroki((Czyta == id ? "✓ " : "") + nazwa, () =>
            {
                Ust("czyta", id); o.Close();
                Dymek(T("Tak brzmi mój głos. ") + (id.StartsWith("st:") && !Glos.Jest(id.Substring(3)) ? T("Głos Velivo pobiera się – do tego czasu czyta głos Windows.") : ""), false, true);
            });
            var st = new StackPanel();
            st.Children.Add(new TextBlock { Text = T("Głosy Velivo (naturalne, polski i angielski)"), FontSize = 16, Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC), Margin = new Thickness(0, 0, 0, 6) });
            foreach (var x in Glos.Glosy) st.Children.Add(Glosik("st:" + x, "Velivo " + x + " – " + (x[0] == 'F' ? T("kobiecy") : T("męski")) + (Glos.Jest(x) ? "" : T(" (pobierze się)"))));
            var winL = new StackPanel();
            winL.Children.Add(new TextBlock { Text = T("Głosy Windows (języki zainstalowane w systemie)"), FontSize = 16, Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC), Margin = new Thickness(0, 0, 0, 6) });
            try
            {
                if (glos == null) { glos = new SpeechSynthesizer(); glos.SetOutputToDefaultAudioDevice(); glos.SpeakStarted += (s, e) => Dispatcher.BeginInvoke(new Action(PokazStan)); glos.SpeakCompleted += (s, e) => Dispatcher.BeginInvoke(new Action(PokazStan)); }
                foreach (var v in glos.GetInstalledVoices().Where(x => x.Enabled)) winL.Children.Add(Glosik("win:" + v.VoiceInfo.Name, v.VoiceInfo.Name.Replace("Microsoft ", "").Replace(" Desktop", "") + " (" + v.VoiceInfo.Culture.Name + ")"));
            }
            catch (Exception) { }
            if (winL.Children.Count == 1) winL.Children.Add(new TextBlock { Text = T("Brak głosów Windows – dodasz je w Ustawieniach Windows → Czas i język → Mowa."), TextWrapping = TextWrapping.Wrap, FontSize = 15 });
            var l = new ScrollViewer { Content = st, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetRow(l, 1); g.Children.Add(l);
            var p = new ScrollViewer { Content = winL, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetRow(p, 1); Grid.SetColumn(p, 2); g.Children.Add(p);
            o.Content = g; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        static string NazwaCzytajacego() { var c = Czyta; return c.StartsWith("st:") ? "Velivo " + c.Substring(3) : c.Substring(4).Replace("Microsoft ", "").Replace(" Desktop", ""); }

        // 🔍 lupa Windows sterowana głosem: „lupa” włącza, „większa” / „mniejsza” powiększa (Win + / Win −), „zamknij lupę” wyłącza (Win + Esc)
        void Lupa(string t)
        {
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            bool dziala = System.Diagnostics.Process.GetProcessesByName("Magnify").Length > 0;
            byte klaw = Ma("większ", "bigger") ? (byte)0xBB : Ma("mniejsz", "smaller") ? (byte)0xBD : Ma("zamknij", "wyłącz", "close") ? (byte)0x1B : (byte)0;
            if (klaw == 0 || (!dziala && klaw != 0x1B))
            {
                if (!dziala) { Dymek(T("Włączam lupę. Powiedz: większa albo mniejsza."), false, true); Uruchom(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\Magnify.exe"), "Magnify.exe"); }
                if (klaw == 0 || klaw == 0x1B) return;
                System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => Lupa(t))));   // świeżo włączona lupa - powiększenie po chwili
                return;
            }
            if (!dziala) return;
            Win(klaw);
        }

        static void Win(byte klaw) { keybd_event(0x5B, 0, 0, UIntPtr.Zero); keybd_event(klaw, 0, 0, UIntPtr.Zero); keybd_event(klaw, 0, 2, UIntPtr.Zero); keybd_event(0x5B, 0, 2, UIntPtr.Zero); }   // Win + klawisz

        // „uruchom Kalkulator” - program z menu Start (skróty użytkownika i wspólne), nazwa dopasowana jak tytuły filmów
        void Aplikacja(string pelny)
        {
            var slowa = new[] { "velivo", "otwórz", "uruchom", "włącz", "aplikację", "aplikacja", "aplikacji", "program", "mi", "proszę", "chcę", "open", "launch", "start", "app", "the", "me" };
            var q = string.Join(" ", (pelny ?? "").Split(' ').Where(x => x.Length > 0 && !slowa.Contains(x.ToLowerInvariant())));
            if (q.Length == 0) { Zapytaj(T("Jaką aplikację?"), "aplikacja"); return; }
            var nq = Velivo.Dopasowanie.Norm(q); var skroty = new List<string>();
            foreach (var d in new[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) })
                try { skroty.AddRange(Directory.GetFiles(d, "*.lnk", SearchOption.AllDirectories)); } catch { }
            var traf = skroty.Select(p => new { p, n = Path.GetFileNameWithoutExtension(p), w = Velivo.Dopasowanie.Podobne(nq, Velivo.Dopasowanie.Norm(Path.GetFileNameWithoutExtension(p))) })
                .Where(x => x.w >= 0.75 && x.n.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) < 0 && x.n.IndexOf("odinstaluj", StringComparison.OrdinalIgnoreCase) < 0)
                .OrderByDescending(x => x.w).ThenBy(x => x.n.Length).FirstOrDefault();
            if (traf == null) { Dymek(T("Nie znalazłem aplikacji: ") + q, false, true); return; }
            Dymek(T("Otwieram: ") + traf.n, false, true); Otworz(traf.p, traf.n);
        }

        // 🧭 polecenie → czynność; słowa kluczowe z obu języków (model rozpoznaje tylko słowa poleceń)
        // 🧠 zdanie bez słowa kluczowego - rozumie je sztuczna inteligencja na komputerze (Mysl); nic nie pasuje = jak dotąd: krótkie - „Co mam zrobić?” i nauka
        bool zAi;
        bool ZAi(string zdanie, bool cicho)
        {
            if (zAi || !Mysl.Gotowy || uczenie != null) return false;
            var nauczone = Moich().Select(m => (m.Fraza, m.Polecenie)).ToList();
            Mysl.Polecenie(zdanie, nauczone).ContinueWith(z => Dispatcher.BeginInvoke(new Action(() =>
            {
                var p = z.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? z.Result : null;
                if (p != null && p.StartsWith("zadzwoń") && !new[] { "dzwo", "połącz", "call", "phone" }.Any(k => zdanie.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)) p = null;   // dzwoni tylko, gdy w zdaniu było dzwonienie - pomyłka AI nie może nikogo budzić
                if (p == null) { Niezrozumiale(zdanie, cicho); return; }
                zAi = true;
                if (cicho) Mowa.SlowoPewne();
                try { odSlowa = false; Wykonaj(p, p); } finally { zAi = false; }
            })));
            return true;
        }

        void Niezrozumiale(string fr, bool cicho)
        {
            bool krotkie = fr.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 4;
            if (uczenie == null && (cicho ? Mowa.SlowoBliskie : pytanie == null) && krotkie) { UczPolecenia(fr, Mowa.OstatnieCechy); return; }   // 🧠 nieznane krótkie - zapyta i zapamięta
            if (!cicho) Dymek(T("Nie zrozumiałem. Powiedz na przykład: cukier, kanał TVN, film Szczęki, lupa."), false, true);
        }

        void Wykonaj(string t, string pelny)
        {
            nieznane = false;
            if (Odpowiedz(t, pelny)) return;   // odpowiedź na pytanie „Jaki film?” / „Jaką stronę?” / „Co mam zrobić?”
            if (MojePolecenie(string.IsNullOrWhiteSpace(pelny) ? t : pelny, Mowa.OstatnieCechy) is string moj) { t = pelny = moj; }   // 🧠 moje nauczone polecenie
            if (string.IsNullOrWhiteSpace(t) && !string.IsNullOrWhiteSpace(pelny)) t = pelny;   // samo „TVN 24” albo tytuł - bez słowa polecenia
            bool cicho = odSlowa; odSlowa = false;   // obudzone samo (słowo „Velivo”, może przypadkiem - właściciel 2026-12-22: wtrącał się w rozmowę) - bez zrozumienia wraca po cichu
            if (string.IsNullOrWhiteSpace(t)) { if (!cicho) Dymek(T("Nie usłyszałem polecenia. Naciśnij Spację i powiedz na przykład: cukier."), false, true); return; }
            if (!Zrozumiale(t, pelny) && Wyrownaj(string.IsNullOrWhiteSpace(pelny) ? t : pelny) is string wyr) { Mowa.Dziennik("wyrównane: „" + (string.IsNullOrWhiteSpace(pelny) ? t : pelny) + "” → „" + wyr + "”"); t = pelny = wyr; }
            if (cicho && !Zrozumiale(t, pelny))
            {   // krótkie i nieznane po „Velivo” - pyta, co zrobić, i uczy się; długie zdanie to rozmowa z kimś - po cichu
                var fr = string.IsNullOrWhiteSpace(pelny) ? t : pelny;
                if (!ZAi(fr, true)) Niezrozumiale(fr, true);
                return;
            }
            if (cicho) Mowa.SlowoPewne();
            Otworz();
            Dymek(string.IsNullOrWhiteSpace(pelny) ? t : pelny, true, false);
            if (WybierzNumer(t)) return;
            if (Ma("powtórz", "repeat")) { if (ostatnio != null) Powiedz(ostatnio); return; }
            if (Ma("wolniej", "szybciej", "slower", "faster"))
            {
                var nowe = Math.Max(0.75, Math.Min(1.45, Tempo + (Ma("wolniej", "slower") ? -0.1 : 0.1)));
                Ust("tempo", nowe.ToString("0.00", CultureInfo.InvariantCulture)); Dymek(Ma("wolniej", "slower") ? T("Dobrze, czytam wolniej.") : T("Dobrze, czytam szybciej."), false, true); return;
            }
            bool oCukier = Ma("cukier", "cukru", "glukoz", "sugar", "glucose");   // „jaki mam dziś cukier” to pytanie o cukier, nie o datę
            if (!oCukier && Ma("która godzina", "która jest", "what time")) { Dymek(T("Jest ") + DateTime.Now.ToString("HH:mm") + ".", false, true); return; }
            if (!oCukier && Ma("jaki dzień", "jaki jest dzień", "jaka data", "jaka jest data", "który dzisiaj", "what day", "what date", "today's date")) { Dymek(T("Dzisiaj jest ") + DateTime.Now.ToString("dddd, d MMMM yyyy", En ? CultureInfo.GetCultureInfo("en-GB") : CultureInfo.GetCultureInfo("pl-PL")) + ".", false, true); return; }
            if (listWin == null && PocztaWOknie() != null && Ma("następn", "poprzedn", "starszy", "nowszy", "next", "previous", "older", "newer")) { ListWww(Ma("następn", "starszy", "next", "older")); return; }   // poczta w przeglądarce: następny = starszy list
            if (Ma("folder", "katalog") || (Ma("otwórz", "pokaż", "open", "show") && Ma("dokumenty", "pobrane", "zdjęcia", "documents", "downloads", "pictures"))) { Folder(pelny); return; }   // przed filmami i muzyką - „folder muzyka” to folder
            if (Ma(Glosnosci)) { Glosnosc(t); return; }
            if (Ma("pauz", "pause", "dalej", "wznów", "resume", "continue", "zatrzymaj", "następny", "poprzedni", "next", "previous", "leci", "what's on")) { Sterowanie(t); return; }
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            if (Ma("stop") || t == T("nie")) { if (!OdwolajPomoc()) Dymek(T("Dobrze."), false, true); return; }
            if (Ma(Ratunek)) { Pomoc(); return; }   // stałe słowa, nie AI - w próbie „źle się czuję, wezwij kogoś” zamieniła na Narratora; 5 s na odwołanie
            if (Ma("przypomn", "remind")) { Dymek(Przypomnienia(), false, true); return; }
            if ((Ma("komputer") && Ma("wyłącz", "zamknij")) || (Ma("computer") && Ma("turn off", "shut down")))
            {
                Dymek(T("Wyłączyć komputer? Potwierdź w okienku."), false, true);
                if (MessageBox.Show(win, T("Wyłączyć komputer teraz?"), "Velivo Asystent", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown", "/s /t 5") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Dymek(T("Nie udało się otworzyć: ") + ex.Message, false, false); }
                return;
            }
            if (Ma("cukier", "cukru", "glukoz", "sugar", "glucose")) { Dymek(Cukier(), false, true); return; }
            if (Ma("poczt", "mail", "list", "wiadomości")) { if (Ma("ostatni", "last") && KontaPoczty().Count > 0) OknoListu(0); else if (Ma("otwórz", "pokaż", "open", "show")) OtworzPoczte(); else Poczta(); return; }   // „otwórz pocztę” = okno najnowszego listu (mailto: otwierało pisanie nowego)
            if (Ma(" kropka ", " dot ") && Adres(pelny) is string adr) { OtworzStrone(adr); return; }   // „otwórz mi wp kropka pl”
            if (Ma("przeglądar", "internet", "browser") && !Ma("strona", "stronę", "website") && Adres(pelny) == null) { Dymek(T("Otwieram internet."), false, true); Uruchom(Program("VelivoPrzegladarka") ?? Program("Velivo"), "Velivo Przeglądarka"); return; }   // „otwórz przeglądarkę” - od razu, bez pytania
            if (Ma("internet", "strona", "stronę", "browser", "website", "przeglądar")) { var a = Adres(pelny); if (a != null) OtworzStrone(a); else Zapytaj(T("Jaką stronę?"), "strona"); return; }   // „otwórz stronę onet” od razu, „otwórz stronę” - pyta
            bool tv = Ma("kanał", "telewizj", "tvn", "tvp", "polsat", "channel"), film = Ma("film", "kino", "movie");
            if (tv || film) { FilmTv(pelny, tv, film); return; }
            if (Ma("muzyk", "music")) { Dymek(T("Otwieram muzykę."), false, true); Uruchom(Program("VelivoOdtwarzacz") ?? Program("Velivo"), "Velivo Odtwarzacz"); return; }
            if (Ma("rozmow", "komunikator", "chat", "messenger")) { Dymek(T("Otwieram rozmowy."), false, true); Uruchom(Program("VelivoKomunikator") ?? Program("Velivo"), "Velivo Komunikator"); return; }
            if (Ma("lup", "magnifier", "większ", "mniejsz", "bigger", "smaller")) { Lupa(t); return; }
            if (listWin != null && listWin.IsVisible && listTeraz != null)   // otwarty list: czytaj go, starszy / nowszy
            {
                if (Ma("czytaj", "read")) { Powiedz(T("Od: ") + listTeraz.Od + ". " + T("Temat: ") + listTeraz.Temat + ". " + listTeraz.Tresc); return; }
                if (Ma("starszy", "older")) { if (listTeraz.Nr > 1) OknoListu(listTeraz.Nr - 1); return; }
                if (Ma("konto", "skrzynk", "account", "inbox")) { listKonto++; OknoListu(0); return; }   // kilka kont: następna skrzynka
                if (Ma("nowszy", "newer")) { OknoListu(listTeraz.Nr + 1); return; }
            }
            if (Ma("narrator")) { Dymek(T("Włączam Narratora Windows."), false, true); Uruchom(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\Narrator.exe"), "Narrator.exe"); return; }
            if (Ma("czytaj", "ekran", "read", "screen")) { CzytajTekst(); return; }
            if (Ma("pulpit", "desktop")) { Dymek(T("Pokazuję pulpit."), false, true); Win(0x44); return; }   // Win+D
            if (Ma("panel")) { Dymek(T("Otwieram panel sterowania."), false, true); Otworz("control.exe", T("Panel sterowania")); return; }
            if (Ma("ustawien", "settings") && Ma("windows", "komputer", "system")) { Dymek(T("Otwieram ustawienia Windows."), false, true); Otworz("ms-settings:", T("Ustawienia Windows")); return; }
            if (Ma("ustawien", "settings")) { Ustawienia(); return; }
            if (Ma("moje pliki", "eksplorator", "files", "explorer")) { Dymek(T("Otwieram moje pliki."), false, true); Otworz("explorer.exe", T("Moje pliki")); return; }
            if (Ma("aplikacj", "uruchom", "app", "launch", "start ")) { Aplikacja(pelny); return; }
            if (Ma("zadzwo", "call")) { Zadzwon(pelny, Ma("wideo", "video")); return; }
            if (Ma("włącz", "puść", "play") && !string.IsNullOrWhiteSpace(pelny)) { FilmTv(pelny, false, false); return; }   // „włącz Szczęki” - tytuł bez słowa „film”
            nieznane = true;
            var fn = string.IsNullOrWhiteSpace(pelny) ? t : pelny;
            if (!ZAi(fn, false)) Niezrozumiale(fn, false);
        }

        // 🩸 ostatni odczyt z Velivo Glucose Monitor (jego plik historii i jednostka z jego ustawień), bez łączenia się z czymkolwiek
        // 🩸 najnowszy odczyt Velivo Glucose Monitor (tylko czyta jego pliki - program ze sklepu zostaje nietknięty); null = brak odczytów
        internal sealed class Odczyt { public double Mg, Mmol; public DateTime Ts; public int Trend; public bool MgDl; public double Nisko = 3.9, Wysoko = 13.9; }
        static Odczyt Najnowszy()
        {
            var dir = FolderGlukozy();
            var plik = Path.Combine(dir, "history.jsonl");
            if (!File.Exists(plik)) return null;
            // najnowszy odczyt = najpóźniejsza godzina, nie ostatnia linia: Glucose Monitor dopisuje też stare odczyty (dziennik LibreLinkUp, kopia, inne komputery)
            // - ostatnia linia bywała sprzed godzin (właściciel 2026-12-22: ciągle 2,3); ts ma stały zapis „yyyy-MM-ddTHH:mm:ss”, więc wystarczy porównanie tekstu
            string ost = null, ostTs = null;
            using (var r = new StreamReader(new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                string l;
                while ((l = r.ReadLine()) != null)
                {
                    int i = l.IndexOf("\"ts\":\"", StringComparison.Ordinal); if (i < 0 || l.Length < i + 25 || !l.Contains("\"mgdl\"")) continue;
                    var ts0 = l.Substring(i + 6, 19); if (ostTs == null || string.CompareOrdinal(ts0, ostTs) > 0) { ostTs = ts0; ost = l; }
                }
            }
            if (ost == null) return null;
            var o = new Odczyt
            {
                Ts = DateTime.Parse(Regex.Match(ost, "\"ts\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value, CultureInfo.InvariantCulture),
                Mg = double.Parse(Regex.Match(ost, "\"mgdl\"\\s*:\\s*([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture),
            };
            o.Mmol = o.Mg / 18.0182;
            var tm = Regex.Match(ost, "\"trend\"\\s*:\\s*([0-9]+)"); o.Trend = tm.Success ? int.Parse(tm.Groups[1].Value) : 0;
            try   // jednostka i progi alarmów z ustawień Glucose Monitor (mmol/L, jak w nim)
            {
                var u = File.ReadAllText(Path.Combine(dir, "ustawienia.json"));
                o.MgDl = Regex.IsMatch(u, "\"mgdl\"\\s*:\\s*\"1\"");
                double P(string k, double d) { var m = Regex.Match(u, "\"" + k + "\"\\s*:\\s*\"([0-9.,]+)\""); return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d; }
                o.Nisko = P("alarm-nisko", 3.9); o.Wysoko = P("alarm-wysoko", 13.9);
            }
            catch (Exception) { }
            return o;
        }

        string Wartosc(Odczyt o) => o.MgDl ? Math.Round(o.Mg) + " mg/dL" : Math.Round(o.Mmol, 1).ToString("0.0", En ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL")) + " mmol/L";
        string Trend(Odczyt o) => o.Trend == 1 || o.Trend == 2 ? T(", spada") : o.Trend == 6 ? T(", lekko spada") : o.Trend == 3 ? T(", stabilnie") : o.Trend == 4 ? T(", lekko rośnie") : o.Trend == 5 || o.Trend == 7 ? T(", rośnie") : "";

        string Cukier()
        {
            try
            {
                var o = Najnowszy();
                if (o == null) return T("Nie widzę odczytów Velivo Glucose Monitor na tym komputerze.");
                int min = (int)Math.Max(0, (DateTime.Now - o.Ts).TotalMinutes);
                // stary odczyt nie brzmi jak aktualny (właściciel 2026-12-22: „4640 minut temu”) - powyżej 30 min mówi wprost, że świeżego nie ma, i od kiedy
                if (min > 30) return T("Nie mam świeżego odczytu glukozy. Ostatni: ") + Wartosc(o) + ", " + (min < 120 ? min + T(" minut temu") : min < 2880 ? (min / 60) + T(" godzin temu") : (min / 1440) + T(" dni temu")) + T(". Sprawdź Velivo Glucose Monitor i sensor.");
                return T("Glukoza ") + Wartosc(o) + Trend(o) + ". " + (min <= 1 ? T("Odczyt z tej chwili.") : T("Ostatni odczyt ") + min + T(" minut temu."));
            }
            catch (Exception ex) { return T("Nie udało się odczytać glukozy: ") + ex.Message; }
        }

        // 🎙 nauka wzoru Twoim głosem: słowo „Velivo” (5 nagrań) albo polecenie (3) - mówisz tak, jak mówisz teraz; program sam prowadzi przez nagrania
        // 🔇 czy po samoczynnym obudzeniu słowa wyglądają na polecenie (słowo polecenia albo Twoje nagranie) - inaczej to rozmowa z kimś, nie z Asystentem
        bool odSlowa;
        static readonly string[] Kluczowe = { "folder", "katalog", "dokumenty", "pobrane", "zdjęcia", "przeglądar", "browser", "pulpit", "panel", "aplikacj", "uruchom", "eksplorator", "cukier", "cukru", "glukoz", "film", "kino", "kanał", "telewizj", "poczt", "mail", "stron", "internet", "rozmow", "zadzwo", "czytaj", "lup", "przypomn", "pomoc", "pauz", "dalej", "głośniej", "ciszej", "ścisz", "podgłoś", "zgłośn", "przycisz", "wycisz", "głośność", "zatrzymaj", "stop", "muzyk", "ustawien", "godzina", "jaki dzień", "jaka data", "następny", "poprzedni", "powtórz", "wolniej", "szybciej", "komputer",
            "sugar", "glucose", "movie", "channel", "mail", "website", "internet", "chat", "call", "read", "magnif", "remind", "help", "pause", "resume", "louder", "quieter", "volume", "mute", "stop", "music", "settings", "time", "what day", "next", "previous", "repeat", "slower", "faster", "computer" };
        // niewyraźne długie słowo polecenia („sprzęgondarkie”, „pszecytaj”) → właściwe, po brzmieniu; tylko w krótkim zdaniu bez żadnego znanego słowa.
        // Próg 0,68 z próby na słowniku: krótsze słowa i niższy próg zamieniały zwykłe słowa („później”, „właśnie”)
        static readonly string[] Dlugie = { "przeglądarkę", "telewizję", "kalkulator", "przypomnienia", "eksplorator", "ustawienia", "przeczytaj", "aplikację", "sterowania", "komunikator", "następny", "poprzedni", "głośniej", "powtórz", "zatrzymaj" };
        static string Wyrownaj(string zdanie)
        {
            if (En) return null;
            var w = (zdanie ?? "").Split(new[] { ' ', ',', '.' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0 || w.Length > 4) return null;
            bool zm = false;
            for (int i = 0; i < w.Length; i++)
            {
                if (w[i].Length < 7) continue;
                var n = Dlugie.Select(x => (x, p: Velivo.Dopasowanie.Brzmienie(w[i], x))).OrderByDescending(x => x.p).First();
                if (n.p >= 0.68) { w[i] = n.x; zm = true; }
            }
            return zm ? string.Join(" ", w).Replace("sterowania", "panel sterowania").Replace("panel panel", "panel") : null;
        }

        static readonly string[] Ratunek = { "pomoc", "pomóż", "ratunk", "źle się czuj", "mi słabo", "słabo mi", "wezwij", "karetk", "pogotowi", "nie mogę wstać", "upadłem", "upadłam", "przewróciłem", "przewróciłam", "help", "ambulance", "feel sick", "i fell", "can't get up" };

        static bool Zrozumiale(string t, string pelny)
        {
            var x = (t + " " + pelny).ToLowerInvariant();
            return (Kluczowe.Any(k => x.Contains(k)) || Ratunek.Any(k => x.Contains(k)) || x.Contains(" kropka ")) && (pelny ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 8;   // długie zdanie = rozmowa, nie polecenie
        }

        // ❓ pytanie i odpowiedź: „włącz film” → „Jaki film?” → tytuł; „otwórz stronę” → „Jaką stronę?” → onet.pl. Po pytaniu Asystent sam słucha odpowiedzi
        string pytanie;
        void Zapytaj(string tekst, string rodzaj)
        {
            pytanie = rodzaj; Dymek(tekst, false, true);
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            z.Tick += (s, e) => { if (Mowi && (DateTime.UtcNow - start).TotalSeconds < 15) return; z.Stop(); if (pytanie == rodzaj) Mowa.Sluchaj(); };   // słucha dopiero po przeczytaniu pytania
            z.Start();
        }

        bool Odpowiedz(string t, string pelny)
        {
            var p = pytanie; if (p == null) return false;
            pytanie = null;
            if (p == "naucz") { NauczOdpowiedz(t, pelny); return true; }
            if (p == "jezyk")   // pierwsze uruchomienie: język głosem, pytanie w obu językach
            {
                var x = (" " + t + " " + pelny + " ").ToLowerInvariant();
                bool? en = Regex.IsMatch(x, "angiel|english|inglisz|engl") ? true : Regex.IsMatch(x, "polsk|polish|polisz") ? false : (bool?)null;
                if (en == null) { if (++whisperProb < 3) Zapytaj(PytanieJezyk, "jezyk"); return true; }
                JezykWybrany(en.Value); return true;
            }
            if (p == "whisper")   // pierwsze uruchomienie: zgoda głosem (właściciel 2026-12-22: ktoś z kłopotem z rękami nie może musieć klikać)
            {
                var x = (" " + t + " " + pelny + " ").ToLowerInvariant();
                if (x.Contains(" tak ") || x.Contains(" yes ")) WhisperTak();
                else if (x.Contains(" nie ") || x.Contains(" no ")) WhisperNie();
                else if (++whisperProb < 3) Zapytaj(T("Nie zrozumiałem. Powiedz: tak albo nie. Albo naciśnij Enter – tak, Esc – nie."), "whisper");
                return true;
            }
            if (string.IsNullOrWhiteSpace(pelny)) { Dymek(T("Nie usłyszałem odpowiedzi – powiedz polecenie jeszcze raz."), false, true); return true; }
            if (p == "folder") { Folder(pelny); return true; }
            if (p.StartsWith("glosnosc"))
            {
                if (Procent(pelny) is int ile) UstawGlosnosc(p.Contains("-dol"), p.EndsWith("-komp"), Regex.IsMatch(pelny, @"^\s*(na|do|to)\b", RegexOptions.IgnoreCase), ile);
                else Dymek(T("Nie usłyszałem liczby – powiedz na przykład: ścisz o 20 procent."), false, true);
                return true;
            }
            if (p == "aplikacja") { Aplikacja(pelny); return true; }
            if (p == "strona") { var a = Adres(pelny); if (a != null) OtworzStrone(a); else Dymek(T("Nie rozpoznałem adresu – powiedz na przykład: onet kropka pl."), false, true); }
            else FilmTv(pelny, p == "tv", p == "film");
            return true;
        }

        // 🎙 Whisper przy pierwszym uruchomieniu: pytanie głosem, odpowiedź głosem (tak / nie) albo Enter / Esc - bez klikania; raz (whisper-pytano)
        int whisperProb;
        void PytajOWhisper()
        {
            if (Rozumienie.Chce || Ust("whisper-pytano") != null) return;
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            z.Tick += (s, e) =>
            {
                if (!Mowa.ModelJest && (DateTime.UtcNow - start).TotalMinutes < 5) return;   // słuchać odpowiedzi można dopiero z wczytanym modelem mowy
                z.Stop(); Otworz();
                Zapytaj(T("Witaj! Czy pobrać lepsze rozumienie mowy? Asystent będzie rozumiał całe zdania, także niewyraźnie wypowiedziane. Pomoże w tym sztuczna inteligencja, która uczy się Ciebie. To jednorazowo około 2,3 GB, wszystko zostaje na tym komputerze. Powiedz: tak albo nie. Możesz też nacisnąć Enter – tak, albo Esc – nie."), "whisper");
            };
            z.Start();
        }

        // 🌐 pierwsze uruchomienie: najpierw język (głosem, w obu językach naraz), potem pytanie o Whisper już w wybranym języku
        const string PytanieJezyk = "Po polsku czy po angielsku? Powiedz: polski albo angielski. Polish or English? Say: Polish or English. (Enter – polski, Esc – English)";
        void PytajOJezyk()
        {
            if (Ust("jezyk-pytano") != null) { PytajOWhisper(); return; }
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            z.Tick += (s, e) => { if (!Mowa.ModelJest && (DateTime.UtcNow - start).TotalMinutes < 5) return; z.Stop(); Otworz(); Zapytaj(PytanieJezyk, "jezyk"); };
            z.Start();
        }

        void JezykWybrany(bool en)
        {
            pytanie = null; whisperProb = 0; Ust("jezyk-pytano", "1");
            if (en != En) ZmienJezyk();   // model mowy wczytuje się od nowa - pytanie o Whisper poczeka na niego
            PytajOWhisper();
        }

        void WhisperTak()
        {
            pytanie = null; Ust("whisper", "1"); Ust("whisper-pytano", "1");
            Dymek(T("Dobrze, pobieram lepsze rozumienie mowy. Do tego czasu działam jak dotąd."), false, true);
            System.Threading.Tasks.Task.Run(async () => { Action<string> i = x => Dispatcher.BeginInvoke(new Action(() => { info = x; PokazStan(); })); await Rozumienie.Laduj(i); await Mysl.Pobierz(i); await Mysl.Rozgrzej(Mowa.Nauczone?.Invoke()); });
        }

        void WhisperNie()
        {
            pytanie = null; Ust("whisper", "0"); Ust("whisper-pytano", "1");
            Dymek(T("Dobrze. Możesz to włączyć później w Ustawieniach."), false, true);
        }

        // 🌐 adres z mowy: „onet kropka pl”, „wp”, „youtube” → strona; znane nazwy bez końcówki, inne – .pl
        static readonly (string Slowo, string Url)[] Strony = { ("onet", "onet.pl"), ("wp", "wp.pl"), ("wirtualna polska", "wp.pl"), ("interia", "interia.pl"), ("youtube", "youtube.com"), ("google", "google.com"), ("allegro", "allegro.pl"), ("facebook", "facebook.com"), ("olx", "olx.pl"), ("gazeta", "gazeta.pl"), ("tvn24", "tvn24.pl"), ("pogoda", "pogoda.interia.pl"), ("wikipedia", "pl.wikipedia.org") };
        static readonly string[] SlowaStrony = { "velivo", "otwórz", "pokaż", "włącz", "strona", "stronę", "strony", "internetowa", "internetową", "internet", "adres", "mi", "proszę", "wejdź", "na", "chcę", "me", "open", "show", "website", "page", "the" };
        static string Adres(string pelny)
        {
            var t = string.Join(" ", (pelny ?? "").ToLowerInvariant().Split(' ').Where(x => x.Length > 0 && !SlowaStrony.Contains(x)));
            t = Regex.Replace(t, @"\s*\b(kropka|dot)\b\s*", ".").Replace("wu pe", "wp").Trim();
            if (t.Length == 0) return null;
            foreach (var s in Strony) if (t == s.Slowo || t == s.Url) return s.Url;
            t = Regex.Replace(t, @"\s+", "");
            if (!Regex.IsMatch(t, @"^[a-z0-9ąćęłńóśźż.-]+$")) return null;
            return t.Contains('.') ? t : t + ".pl";
        }

        void OtworzStrone(string adres)
        {
            Dymek(T("Otwieram stronę ") + adres + ".", false, true);
            var exe = Program("VelivoPrzegladarka") ?? Program("Velivo");
            if (exe != null && System.IO.File.Exists(exe)) Uruchom(exe, "Velivo Przeglądarka", "https://" + adres); else Otworz("https://" + adres, adres);
        }

        void Nauka() => Nauka(Slowo.Velivo, "Velivo", 5, () => Mowa.UstawWTle(true));

        void Nauka(Wzor wz, string slowo, int ile, Action gotowe)
        {
            var o = new Window { Title = string.Format(T("🎙 Naucz: „{0}”"), slowo), Owner = win, Width = 800, Height = 450, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 18 };
            var sp = new StackPanel { Margin = new Thickness(28) };
            sp.Children.Add(new TextBlock { Text = string.Format(T("🎙 Naucz: „{0}”"), slowo), FontSize = 26, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = string.Format(T("Kliknij „Zacznij naukę” i mów „{0}” tak, jak mówisz teraz – {1} razy, z krótką przerwą; program sam przechodzi dalej. Nagrania zostają tylko na tym komputerze."), slowo, ile), TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Margin = new Thickness(0, 8, 0, 16) });
            var stan = new TextBlock { FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(stan);
            var nagrania = new List<float[][]>();
            Button nagraj = null;
            void Opis(string dod) => stan.Text = (dod != null ? dod + "  " : "") + string.Format(T("Nagranie {0} z {1}"), Math.Min(nagrania.Count + 1, ile), ile);
            bool trwa = false;
            void Dalej() { if (!trwa || !o.IsVisible) return; Mowa.Ucz(); stan.Text = string.Format(T("Powiedz „{0}”…"), slowo) + "  (" + string.Format(T("{0} z {1}"), nagrania.Count + 1, ile) + ")"; }
            nagraj = Szeroki("🎙 " + T("Zacznij naukę"), () =>   // jedno kliknięcie - program sam prowadzi przez wszystkie nagrania
            {
                Mowa.Stop(); nagrania.Clear(); trwa = true; nagraj.IsEnabled = false; Dalej();
            });
            sp.Children.Add(nagraj);
            sp.Children.Add(Szeroki(T("Zapomnij"), () => { trwa = false; nagraj.IsEnabled = true; Mowa.Stop(); wz.Zapomnij(); nagrania.Clear(); Opis(T("Zapomniane.")); PokazStan(); }));
            sp.Children.Add(Szeroki(T("Zamknij"), o.Close));
            Action<float[][]> h = c => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!trwa) return;
                var przerwa = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(0.8) };   // chwila na oddech, potem samo słucha dalej
                przerwa.Tick += (a, e) => { przerwa.Stop(); Dalej(); };
                if (c == null) { stan.Text = T("Za krótko albo za długo – powtórz."); przerwa.Start(); return; }
                nagrania.Add(c);
                if (nagrania.Count < ile) { stan.Text = "✓ " + T("Jeszcze raz…"); przerwa.Start(); return; }
                trwa = false; nagraj.IsEnabled = true;
                wz.Naucz(nagrania); nagrania = new List<float[][]>();
                stan.Text = string.Format(T("✓ Gotowe. Asystent rozpozna „{0}” Twoim głosem."), slowo); gotowe?.Invoke(); PokazStan();
            }));
            Mowa.Nagranie += h;
            o.Closed += (s, e) => { Mowa.Nagranie -= h; if (Mowa.Teraz == Mowa.Stan.Uczy) Mowa.Stop(); };
            Opis(wz.Gotowe ? T("Już nauczone – nowe nagrania zastąpią wzór.") : null);
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        // 🎙 polecenia Twoim głosem: lista z ✓ przy nauczonych, klik = nauka (3 nagrania); okno 16:9, dwie kolumny
        void NaukaPolecen()
        {
            var o = new Window { Title = T("🎙 Polecenia Twoim głosem"), Owner = win, Width = 1024, Height = 576, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var sp = new StackPanel { Margin = new Thickness(28, 20, 28, 20) };
            sp.Children.Add(new TextBlock { Text = T("🎙 Polecenia Twoim głosem"), FontSize = 26, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = T("Kliknij polecenie i powiedz je 3 razy tak, jak mówisz teraz. Asystent porówna potem Twój głos z tymi nagraniami – wyraźna wymowa nie jest potrzebna. Z każdym dobrze rozpoznanym poleceniem uczy się dalej sam."), TextWrapping = TextWrapping.Wrap, FontSize = 16, Opacity = 0.85, Margin = new Thickness(0, 6, 0, 12) });
            var kol = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            foreach (var x in Slowo.Lista)
            {
                var p = x; var w = Slowo.Polecenia[p.Klucz]; var nazwa = En ? p.En : p.Pl;
                var b = Szeroki((w.Gotowe ? "✓ " : "○ ") + nazwa, () => { o.Close(); Nauka(w, nazwa, 3, null); NaukaPolecen(); });
                b.Height = 48; b.Margin = new Thickness(0, 0, 10, 8); kol.Children.Add(b);
            }
            sp.Children.Add(kol);
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }
    }
}
