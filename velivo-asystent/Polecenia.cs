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
            Mowa.Uslyszal += (t, p) => Dispatcher.BeginInvoke(new Action(() => { try { Wykonaj(t, p); } finally { DyktujKoniec(); } }));
            DyktowanieStart(); NauczVox();
            Mowa.Wtracono += () => Dispatcher.BeginInvoke(new Action(() =>   // właściciel 2026-12-22: „kiedy ja się odzywam i ona słyszy mój głos, przerywa”
            {
                Glos.Stop(); glos?.SpeakAsyncCancelAll();
                if (pytanie != null || Mowa.Teraz != Mowa.Stan.Czeka) return;   // po pytaniu i tak zaraz słucha odpowiedzi
                odSlowa = true; Mowa.Sluchaj();   // słucha, co chcesz poprawić; nic zrozumiałego (rozmowa z kimś, samo „stop”) = cisza
            }));
            Mowa.Obudzony += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Mowa.Teraz != Mowa.Stan.Czeka || Mowi) return;
                odSlowa = true; if (!Dyktuje) System.Media.SystemSounds.Asterisk.Play(); Mowa.Sluchaj();   // okno dopiero przy zrozumianym poleceniu - przypadkowe obudzenie nic nie wyskakuje
            }));
            Glos.Zmiana += () => Dispatcher.BeginInvoke(new Action(PokazStan));
            CzytajStart();
            Mowa.Start(); if (Czyta.StartsWith("st:")) Glos.Pobierz(Czyta.Substring(3));   // głos Velivo pobiera się sam w tle (raz), gdy go jeszcze nie ma
        }

        bool Mowi => Glos.Mowi || (glos != null && glos.State == SynthesizerState.Speaking);

        // stan słowami w oknie i kolorem ikony przy zegarze
        void PokazStan()
        {
            var st = Mowa.Teraz; Mowa.Mowiacy(Mowi);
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
        void Lupa(byte klaw)
        {
            bool dziala = System.Diagnostics.Process.GetProcessesByName("Magnify").Length > 0;
            if (klaw == 0 || (!dziala && klaw != 0x1B))
            {
                if (!dziala) { Dymek(T("Włączam lupę. Powiedz: większa albo mniejsza."), false, true); Uruchom(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\Magnify.exe"), "Magnify.exe"); }
                if (klaw == 0 || klaw == 0x1B) return;
                System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => Lupa(klaw))));   // świeżo włączona lupa - powiększenie po chwili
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
            if (traf == null && Strony.Any(x => Velivo.Dopasowanie.Norm(x.Slowo) == nq)) { OtworzStrone(Adres(q)); return; }   // „otwórz YouTube” - znana strona
            if (traf == null) { Folder(q); return; }   // „otwórz Faktury” - nie program, to może folder
            Dymek(T("Otwieram: ") + traf.n, false, true); Otworz(traf.p, traf.n);
        }

        // 🧭 polecenie → czynność; słowa kluczowe z obu języków (model rozpoznaje tylko słowa poleceń)
        void Niezrozumiale(string fr, bool cicho)
        {
            bool krotkie = fr.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 4;
            if (uczenie == null && (cicho ? Mowa.SlowoBliskie : pytanie == null) && krotkie) { UczPolecenia(fr, Mowa.OstatnieCechy); return; }   // 🧠 nieznane krótkie - zapyta i zapamięta
            if (!cicho) Dymek(T("Nie zrozumiałem. Powiedz na przykład: cukier, kanał TVN, film Szczęki, lupa."), false, true);
        }

        (Vox.Wynik w, string fraza)? niepewne;
        string ostatniaFraza;   // do poprawki „źle, nie o to chodziło”

        // najpierw odpowiedź na pytanie, potem nauczone, potem silnik Velivo Vox (Vox.cs) - jedno miejsce, które rozumie zdania
        void Wykonaj(string t, string pelny)
        {
            nieznane = false; t = Vox.BezVelivo(t); pelny = Vox.BezVelivo(pelny);
            if (Odpowiedz(t, pelny)) return;   // odpowiedź na pytanie „Jaki film?” / „Jaką stronę?” / „Co mam zrobić?”
            if (string.IsNullOrWhiteSpace(pelny)) pelny = t;
            if (string.IsNullOrWhiteSpace(t)) t = pelny;
            bool cicho = odSlowa; odSlowa = false;   // obudzone słowem „Velivo”, może przypadkiem (właściciel 2026-12-22: wtrącał się w rozmowę) - bez zrozumienia wraca po cichu
            if (string.IsNullOrWhiteSpace(t)) { if (cicho) Mowa.SlowoPomylka(); else Dymek(T("Nie usłyszałem polecenia. Naciśnij Spację i powiedz na przykład: cukier."), false, true); return; }
            var fraza = pelny;
            if (MojePolecenie(pelny, Mowa.OstatnieCechy) is string moj) t = pelny = moj;   // 🧠 nauczone przez Ciebie wygrywa
            if (wybor != null && Wybrane(pelny)) return;
            var w = Vox.Polecenie(pelny); if (t != pelny) { var w2 = Vox.Polecenie(t); if (w2 != null && (w == null || w2.Ile > w.Ile + 0.1)) w = w2; }   // bez internetu: słowa poleceń albo pełny zapis - co pewniejsze
            Mowa.Dziennik("vox: „" + pelny + "” → " + (w == null ? "–" : w.Akcja + (w.X != null ? " [" + w.X + "]" : "") + (w.Brak ? " ?" : "") + (w.Pytaj ? " (niepewne)" : "") + " " + w.Ile.ToString("0.00", CultureInfo.InvariantCulture)));
            if (w == null || !w.Pewne || cicho && (w.Pytaj && !Mowa.SlowoBliskie || pelny.Split(' ').Length > 12)) { nieznane = true; if (cicho && !Mowa.SlowoBliskie) { Mowa.SlowoPomylka(); return; } Niezrozumiale(pelny, cicho); return; }
            if (cicho) Mowa.SlowoPewne();
            if (w.Akcja != "schowaj") { Otworz(); Dymek(fraza, true, false); }
            if (w.Akcja != "zle") ostatniaFraza = fraza;
            if (w.Pytaj && uczenie == null) { niepewne = (w, fraza); Zapytaj(T("Czy chodziło o: ") + Vox.Slowami(w) + "?", "czy"); return; }   // AI nie jest pewna - pyta, zamiast zgadywać
            Czynnosc(w, pelny);
        }

        void Czynnosc(Vox.Wynik w, string pelny)
        {
            void Mow(string x) => Dymek(x, false, true);
            bool listOtwarty = listWin != null && listWin.IsVisible && listTeraz != null;
            switch (w.Akcja)
            {
                case "kanal": case "film": FilmTv(w.Brak ? null : w.X, w.Akcja == "kanal", w.Akcja == "film" && pelny.IndexOf("film", StringComparison.OrdinalIgnoreCase) >= 0); break;
                case "muzyka": Mow(T("Otwieram muzykę.")); Uruchom(Program("VelivoOdtwarzacz") ?? Program("Velivo"), "Velivo Odtwarzacz"); break;
                case "strona": if (w.Brak || Adres(w.X) == null) Zapytaj(T("Jaką stronę?"), "strona"); else OtworzStrone(Adres(w.X)); break;
                case "szukaj": Mow(T("Szukam: ") + w.X + "."); OtworzAdres("https://www.google.com/search?q=" + Uri.EscapeDataString(w.X == "pogoda" || w.X == "weather" ? pelny : w.X)); break;
                case "przegladarka": Mow(T("Otwieram internet.")); Uruchom(Program("VelivoPrzegladarka") ?? Program("Velivo"), "Velivo Przeglądarka"); break;
                case "otworz": if (w.Brak) Zapytaj(T("Jaką aplikację?"), "aplikacja"); else Aplikacja(w.X); break;
                case "folder": Folder(w.Brak ? "" : w.X); break;
                case "zamknij": ZamknijOkno(w.X); break;
                case "ciszej": case "glosniej": case "wycisz": Glosnosc(w.Akcja, pelny); break;
                case "pauza": case "dalej": case "co_leci": Sterowanie(w.Akcja); break;
                case "stop": Sterowanie("stop"); break;
                case "nastepny": case "poprzedni":
                    bool nast = w.Akcja == "nastepny";
                    if (listOtwarty) { if (nast && listTeraz.Nr > 1) OknoListu(listTeraz.Nr - 1); else if (!nast) OknoListu(listTeraz.Nr + 1); }   // następny = starszy list
                    else if (PocztaWOknie() != null) ListWww(nast); else Sterowanie(w.Akcja); break;
                case "cukier": Mow(Cukier()); break;
                case "przypomnienia": Mow(Przypomnienia()); break;
                case "poczta": OtworzPoczte(); break;
                case "ostatni_list": if (KontaPoczty().Count > 0) OknoListu(0); else OtworzPoczte(); break;
                case "zadzwon": if (w.Brak) Zapytaj(T("Do kogo zadzwonić?"), "zadzwon"); else Zadzwon(w.X, Regex.IsMatch(pelny, "wideo|video", RegexOptions.IgnoreCase)); break;
                case "wiadomosci": Mow(T("Otwieram rozmowy.")); Uruchom(Program("VelivoKomunikator") ?? Program("Velivo"), "Velivo Komunikator"); break;
                case "czytaj": if (listOtwarty) Powiedz(T("Od: ") + listTeraz.Od + ". " + T("Temat: ") + listTeraz.Temat + ". " + listTeraz.Tresc); else CzytajTekst(); break;
                case "lupa": Lupa(0); break;
                case "lupa_wieksza": Lupa(0xBB); break;
                case "lupa_mniejsza": Lupa(0xBD); break;
                case "lupa_zamknij": Lupa(0x1B); break;
                case "pulpit": Mow(T("Pokazuję pulpit.")); Win(0x44); break;   // Win+D
                case "panel": Mow(T("Otwieram panel sterowania.")); Otworz("control.exe", T("Panel sterowania")); break;
                case "ustawienia": Mow(T("Otwieram ustawienia Windows.")); Otworz("ms-settings:", T("Ustawienia Windows")); break;
                case "moje_ustawienia": Ustawienia(); break;
                case "godzina": Mow(T("Jest ") + DateTime.Now.ToString("HH:mm") + "."); break;
                case "data": Mow(T("Dzisiaj jest ") + DateTime.Now.ToString("dddd, d MMMM yyyy", CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL")) + "."); break;
                case "narrator": Mow(T("Włączam Narratora Windows.")); Uruchom(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\Narrator.exe"), "Narrator.exe"); break;
                case "powtorz": if (ostatnio != null) Powiedz(ostatnio); break;
                case "wolniej": case "szybciej":
                    Ust("tempo", Math.Max(0.75, Math.Min(1.45, Tempo + (w.Akcja == "wolniej" ? -0.1 : 0.1))).ToString("0.00", CultureInfo.InvariantCulture)); Mow(w.Akcja == "wolniej" ? T("Dobrze, czytam wolniej.") : T("Dobrze, czytam szybciej.")); break;
                case "schowaj": win?.Hide(); break;
                case "odwolaj": if (!OdwolajPomoc()) Dymek(T("Dobrze."), false, false); break;
                case "dziekuje": Mow(T("Proszę bardzo.")); break;
                case "pomoc": Pomoc(); break;   // 5 s na odwołanie
                case "zle": if (ostatniaFraza == null) Mow(T("Dobrze.")); else UczPolecenia(ostatniaFraza, null, T("Przepraszam. Co miałem zrobić, gdy mówisz: „{0}”?")); break;   // poprawka głosem - zapamiętana na stałe
                case "wylacz":
                    Mow(T("Wyłączyć komputer? Potwierdź w okienku."));
                    if (MessageBox.Show(win, T("Wyłączyć komputer teraz?"), "Velivo Asystent", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown", "/s /t 5") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Dymek(T("Nie udało się otworzyć: ") + ex.Message, false, false); }
                    break;
            }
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
        // ❓ pytanie i odpowiedź: „włącz film” → „Jaki film?” → tytuł; „otwórz stronę” → „Jaką stronę?” → onet.pl. Po pytaniu Asystent sam słucha odpowiedzi
        string pytanie;
        void Zapytaj(string tekst, string rodzaj)
        {
            Dymek(tekst, false, true); SluchajPo(rodzaj, 15);
        }

        void SluchajPo(string rodzaj, int najwyzej)
        {
            pytanie = rodzaj;
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            z.Tick += (s, e) => { if (Mowi && (DateTime.UtcNow - start).TotalSeconds < najwyzej) return; z.Stop(); if (pytanie == rodzaj) Mowa.Sluchaj(); };   // słucha dopiero po przeczytaniu pytania
            z.Start();
        }

        bool Odpowiedz(string t, string pelny)
        {
            var p = pytanie; if (p == null) return false;
            pytanie = null;
            if (p == "wybor") { if (string.IsNullOrWhiteSpace(t) && string.IsNullOrWhiteSpace(pelny)) return true; return Wybrane(string.IsNullOrWhiteSpace(pelny) ? t : pelny); }   // cisza - lista zostaje do kliknięcia
            if (p == "czy")   // „Czy chodziło o…?”: tak = wykonuje i pamięta na stałe; nie = „Co mam zrobić?”; coś innego = nowe polecenie
            {
                var o = " " + Velivo.Dopasowanie.Norm(t + " " + pelny) + " "; var c = niepewne; if (c == null) return false;
                if (Regex.IsMatch(o, " (tak|dokladnie|zgadza|owszem|jasne|yes|yeah|right) ")) { niepewne = null; Zapamietaj(c.Value.fraza, Vox.Slowami(c.Value.w), null); Czynnosc(c.Value.w, c.Value.fraza); return true; }
                if (o.Trim() == "" ) return true;
                if (o.Trim() == "nie" || o.Trim() == "no" || o.Trim() == "nie nie") { UczPolecenia(c.Value.fraza, null); return true; }
                return false;
            }
            if (p == "naucz") { NauczOdpowiedz(t, pelny); return true; }
            if (p == "jezyk")   // pierwsze uruchomienie: język głosem, pytanie w obu językach
            {
                var x = (" " + t + " " + pelny + " ").ToLowerInvariant();
                bool? en = Regex.IsMatch(x, "angiel|english|inglisz|engl") ? true : Regex.IsMatch(x, "polsk|polish|polisz") ? false : (bool?)null;
                if (en == null) { if (++probPytania < 3) Zapytaj(PytanieJezyk, "jezyk"); return true; }
                JezykWybrany(en.Value); return true;
            }
            if (p == "dyktowanie")   // pierwsze uruchomienie: zgoda głosem (właściciel 2026-12-22: ktoś z kłopotem z rękami nie może musieć klikać)
            {
                var x = (" " + t + " " + pelny + " ").ToLowerInvariant();
                if (x.Contains(" tak ") || x.Contains(" yes ")) ZgodaDyktowania(true);
                else if (x.Contains(" nie ") || x.Contains(" no ")) ZgodaDyktowania(false);
                else if (++probPytania < 3) Zapytaj(T("Nie zrozumiałem. Powiedz: tak albo nie. Albo naciśnij Enter – tak, Esc – nie."), "dyktowanie");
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
            if (p == "zadzwon") { Zadzwon(pelny, false); return true; }
            if (p == "aplikacja") { Aplikacja(pelny); return true; }
            if (p == "strona") { var a = Adres(pelny); if (a != null) OtworzStrone(a); else Dymek(T("Nie rozpoznałem adresu – powiedz na przykład: onet kropka pl."), false, true); }
            else FilmTv(pelny, p == "tv", p == "film");
            return true;
        }

        // 🎙 zgoda na dyktowanie Windows (głos przez internet) przy pierwszym uruchomieniu: pytanie i odpowiedź głosem (tak / nie) albo Enter / Esc - bez klikania; raz
        int probPytania;
        void PytajODyktowanie()
        {
            if (Ust("dyktowanie") != null) return;
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            z.Tick += (s, e) =>
            {
                if (!Mowa.ModelJest && (DateTime.UtcNow - start).TotalMinutes < 5) return;   // słuchać odpowiedzi można dopiero z wczytanym modelem mowy
                z.Stop(); Otworz();
                Zapytaj(T("Witaj! Czy mam słuchać przez dyktowanie Windows? Rozumie najlepiej, także niewyraźną mowę, ale Twój głos idzie wtedy przez internet do Microsoftu. Powiedz: tak albo nie. Możesz też nacisnąć Enter – tak, albo Esc – nie."), "dyktowanie");
            };
            z.Start();
        }

        // 🌐 pierwsze uruchomienie: najpierw język (głosem, w obu językach naraz), potem pytanie o dyktowanie już w wybranym języku
        const string PytanieJezyk = "Po polsku czy po angielsku? Powiedz: polski albo angielski. Polish or English? Say: Polish or English. (Enter – polski, Esc – English)";
        void PytajOJezyk()
        {
            if (Ust("jezyk-pytano") != null) { PytajODyktowanie(); return; }
            var start = DateTime.UtcNow; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            z.Tick += (s, e) => { if (!Mowa.ModelJest && (DateTime.UtcNow - start).TotalMinutes < 5) return; z.Stop(); Otworz(); Zapytaj(PytanieJezyk, "jezyk"); };
            z.Start();
        }

        void JezykWybrany(bool en)
        {
            pytanie = null; probPytania = 0; Ust("jezyk-pytano", "1");
            if (en != En) ZmienJezyk();   // model mowy wczytuje się od nowa - pytanie o dyktowanie poczeka na niego
            PytajODyktowanie();
        }

        void ZgodaDyktowania(bool tak)
        {
            pytanie = null; Ust("dyktowanie", tak ? "1" : "0");
            Dymek(tak ? T("Dobrze. Słucham teraz przez dyktowanie Windows.") : T("Dobrze. Słucham tylko na tym komputerze. Możesz to zmienić w Ustawieniach."), false, true);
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

        void OtworzStrone(string adres) { Dymek(T("Otwieram stronę ") + adres + ".", false, true); OtworzAdres("https://" + adres); }

        void OtworzAdres(string url)
        {
            var exe = Program("VelivoPrzegladarka") ?? Program("Velivo");
            if (exe != null && System.IO.File.Exists(exe)) Uruchom(exe, "Velivo Przeglądarka", url); else Otworz(url, url);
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
