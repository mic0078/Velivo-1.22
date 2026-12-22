using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 🎬📺 film i kanał głosem: Asystent pyta działający Odtwarzacz / Velivo (potok „Velivo.Odtwarzacz.Asystent”, tylko ten komputer) o pasujące nazwy
    // z jego biblioteki i listy kanałów; jedno pewne trafienie = gra od razu, kilka = lista do wyboru (kliknij albo powiedz numer)
    partial class App
    {
        List<(string t, string n)> wybor;

        static string Odtwarzacz(string linia)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", "Velivo.Odtwarzacz.Asystent", PipeDirection.InOut))
                {
                    p.Connect(1500);
                    var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; var r = new StreamReader(p, new UTF8Encoding(false));
                    w.WriteLine(linia); return r.ReadLine() ?? "";
                }
            }
            catch (Exception) { return null; }   // nie działa żaden program Velivo z odtwarzaczem (albo starsza wersja bez poleceń Asystenta)
        }

        static readonly string[] Wypelniacze = { "velivo", "włącz", "puść", "otwórz", "film", "filmy", "filmów", "kino", "kanał", "kanały", "telewizja", "telewizję", "play", "open", "movie", "movies", "channel", "the", "chcę", "chciałbym", "obejrzeć", "oglądać", "zobaczyć", "mi", "proszę", "pokaż", "want", "watch", "to", "me" };

        void FilmTv(string pelny, bool tv, bool film, bool ponownie = false)
        {
            var q = string.Join(" ", (pelny ?? "").Split(' ').Where(x => x.Length > 0 && !Wypelniacze.Contains(x.ToLowerInvariant())));
            var exe = Program("VelivoOdtwarzacz") ?? Program("Velivo");
            if (q.Length == 0) { Zapytaj(tv ? T("Jaki kanał?") : T("Jaki film?"), tv ? "tv" : "film"); return; }   // „włącz film” bez tytułu - pyta i słucha odpowiedzi
            var odp = Odtwarzacz("szukaj\u001f" + q);
            if (odp == null)
            {
                if (ponownie || exe == null) { Dymek(T("Odtwarzacz Velivo nie odpowiada – zaktualizuj Velivo albo Velivo Odtwarzacz do najnowszej wersji."), false, true); return; }
                Dymek(T("Uruchamiam odtwarzacz…"), false, false); Uruchom(exe, "Velivo Odtwarzacz");
                var t0 = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; t0.Tick += (s, e) => { t0.Stop(); FilmTv(pelny, tv, film, true); }; t0.Start();
                return;
            }
            var wyn = odp.Split(new[] { '\u001e' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('\u001f')).Where(a => a.Length == 3)
                .Select(a => (t: a[0], n: a[1], s: double.Parse(a[2], CultureInfo.InvariantCulture))).ToList();
            if (tv && wyn.Any(x => x.t == "tv")) wyn = wyn.Where(x => x.t == "tv").ToList();   // powiedział „kanał” - najpierw kanały
            else if (film && wyn.Any(x => x.t == "film")) wyn = wyn.Where(x => x.t == "film").ToList();
            Mowa.Dziennik("film/kanał: usłyszałem „" + pelny + "”, szukam „" + q + "”: " + (wyn.Count == 0 ? "nic" : string.Join(", ", wyn.Select(x => x.n + " " + x.s.ToString("0.00", CultureInfo.InvariantCulture)))));
            if (wyn.Count == 0) { Dymek(T("Nie znalazłem: ") + q + T(". Otwieram odtwarzacz – wybierz z listy."), false, true); Uruchom(exe, "Velivo Odtwarzacz"); return; }
            bool pewne = wyn[0].s >= 0.6;   // poniżej - model mowy mógł zapisać tytuł inaczej: pokazuje najbliższe do wyboru
            if (pewne && (wyn.Count == 1 || (wyn[0].s >= 0.95 && wyn[0].s - wyn[1].s >= 0.04))) { Graj(wyn[0].t, wyn[0].n); return; }
            wybor = wyn.Take(pewne ? 6 : 4).Select(x => (x.t, x.n)).ToList();
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = (pewne ? "" : T("Usłyszałem: ") + q + ". ") + T("Który? Kliknij albo powiedz numer:"), TextWrapping = TextWrapping.Wrap, FontSize = 18, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
            for (int i = 0; i < wybor.Count; i++) { var x = wybor[i]; var b = Szeroki((i + 1) + ". " + (x.t == "tv" ? "📺 " : "🎬 ") + x.n, () => { wybor = null; Graj(x.t, x.n); }); b.Height = 44; sp.Children.Add(b); }
            dymki.Children.Add(new Border { Background = Velivo.VelivoTlo.K(0xFF, 0x22, 0x26, 0x34), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left, Child = sp });
            dymkiSv?.ScrollToEnd();
            Powiedz((pewne ? T("Znalazłem kilka. ") : T("Nie mam pewności. Czy chodziło o: ")) + string.Join(". ", wybor.Select((x, i) => (i + 1) + ". " + x.n)) + ". " + T("Który?"));
        }

        void Graj(string t, string n)
        {
            if (t.StartsWith("osoba:")) { DzwonOdp(Api("/api/dzwon?do=" + Uri.EscapeDataString(t.Substring(6)) + (wyborWideo ? "&wideo=1" : ""), out var bl), bl, false); return; }
            var odp = Odtwarzacz("graj\u001f" + t + "\u001f" + n);
            Dymek(odp == "ok" ? (t == "tv" ? T("Włączam kanał ") : T("Włączam film ")) + n + "." : T("Nie udało się włączyć: ") + n + ".", false, true);
        }

        // 🔊 głośność: „w komputerze” albo gdy Odtwarzacz nic nie gra - cały Windows (klawisze głośności), inaczej to, co gra w Odtwarzaczu; bez liczby pyta „O ile procent?”; „wycisz” = do zera
        static readonly string[] Glosnosci = { "głośniej", "ciszej", "ścisz", "przycisz", "wycisz", "podgłoś", "zgłośn", "głośność", "louder", "quieter", "volume", "mute" };
        void Glosnosc(string t)
        {
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            bool zero = Ma("wycisz", "mute"), dol = zero || Ma("ścisz", "przycisz", "ciszej", "zmniejsz", "quieter", "down", "lower"), gora = !dol && Ma("głośniej", "podgłoś", "zgłośn", "zwiększ", "louder", "up", "raise");
            if (!dol && !gora && Procent(t) != null) t = t + " na " + Procent(t);   // „ustaw głośność 30” = poziom
            else if (!dol && !gora) { Dymek(T("Powiedz: głośniej albo ciszej."), false, true); return; }
            bool komp = Ma("komputer", "windows", "system", "computer") || (Odtwarzacz("stan") ?? "").Split('\u001f').Length < 5;
            int? ile = zero ? 0 : Procent(t); bool na = zero || (ile != null && Regex.IsMatch(t, @"\b(na|do|to)\s+\S+", RegexOptions.IgnoreCase) && !Regex.IsMatch(t, @"\b(o|by)\s+\S+", RegexOptions.IgnoreCase));   // „na 30” = poziom, „o 30” = zmiana
            if (ile == null && Ma("ciszej", "głośniej", "quieter", "louder")) ile = 10;   // krótkie „ciszej” / „głośniej” - od razu, bez pytania
            if (ile == null) { Zapytaj(dol ? T("O ile procent ściszyć?") : T("O ile procent podgłośnić?"), "glosnosc" + (dol ? "-dol" : "-gora") + (komp ? "-komp" : "")); return; }
            UstawGlosnosc(dol, komp, na, ile.Value);
        }

        // liczba z polecenia albo odpowiedzi: „20 procent”, „dwadzieścia”, „trochę” = 10, „dużo” = 30, „sto” = 100; null = nie podał
        static int? Procent(string t)
        {
            foreach (var x in Velivo.Dopasowanie.Norm(t).Split(' ')) { if (int.TryParse(x, out var n)) return Math.Min(100, n); if (x == "sto" || x == "hundred" || x == "maksa" || x == "maksimum") return 100; if (x == "polowe" || x == "polowy" || x == "pol" || x == "half") return 50; }
            foreach (var x in Velivo.Dopasowanie.Norm(t).Split(' ')) if (x.Length >= 6) { var n = Velivo.Dopasowanie.Liczebniki.Where(l => l.Key.Length >= 6).Select(l => (l.Value, p: Velivo.Dopasowanie.Brzmienie(x, l.Key))).OrderByDescending(l => l.p).First(); if (n.p >= 0.75) return n.Value; }   // niewyraźne „dwajeścia” = 20
            var m = Regex.Match(t, "trochę|troszkę|odrobin|little|dużo|mocno|bardzo|a lot|much", RegexOptions.IgnoreCase);
            return !m.Success ? (int?)null : Regex.IsMatch(m.Value, "tro|odrobin|little", RegexOptions.IgnoreCase) ? 10 : 30;
        }

        void UstawGlosnosc(bool dol, bool komp, bool na, int ile)
        {
            var cel = ile + " %.";
            if (!komp)
            {
                var a = (Odtwarzacz("stan") ?? "").Split('\u001f'); if (a.Length < 5) { Dymek(T("Nic teraz nie gra – powiedz na przykład: kanał TVN albo film Szczęki."), false, true); return; }
                int.TryParse(a[3], out var vol); int nowa = Math.Max(0, Math.Min(125, na ? ile : dol ? vol - ile : vol + ile));
                Odtwarzacz("pilot\u001fvol\u001f\u001f" + nowa.ToString(CultureInfo.InvariantCulture)); Dymek(T("Głośność odtwarzacza: ") + nowa + " %.", false, true); return;
            }
            void Klawisz(byte k, int razy) { for (int i = 0; i < razy; i++) { keybd_event(k, 0, 0, UIntPtr.Zero); keybd_event(k, 0, 2, UIntPtr.Zero); } }   // jeden krok Windows = 2 %
            if (na) { Klawisz(0xAE, 50); Klawisz(0xAF, ile / 2); } else Klawisz(dol ? (byte)0xAE : (byte)0xAF, Math.Max(1, ile / 2));
            if (na && ile == 0) { Dymek(T("Wyciszyłem komputer. Powiedz „głośniej”, aby przywrócić dźwięk."), false, false); return; }
            Dymek((na ? T("Głośność komputera: ") : dol ? T("Ściszyłem komputer o ") : T("Podgłośniłem komputer o ")) + cel, false, true);
        }

        // 📁 „otwórz folder Zdjęcia”: znane foldery Windows po nazwie, potem foldery użytkownika i główne foldery dysków (nazwa po brzmieniu jak tytuły filmów)
        static readonly (string slowa, string adres)[] ZnaneFoldery =
        {
            ("dokumenty documents", "shell:Personal"), ("pobrane downloads", "shell:Downloads"), ("zdjecia obrazy pictures photos", "shell:My Pictures"), ("muzyka muzyke music", "shell:My Music"),
            ("filmy wideo videos movies", "shell:My Video"), ("pulpit desktop", "shell:Desktop"), ("kosz recycle", "shell:RecycleBinFolder"), ("komputer computer", "shell:MyComputerFolder"),
        };
        async void Folder(string pelny)
        {
            try
            {
                var pom = new HashSet<string> { "velivo", "otworz", "pokaz", "wlacz", "folder", "foldery", "katalog", "moj", "moje", "mi", "prosze", "chce", "o", "nazwie", "z", "open", "show", "my", "the", "me", "please" };
                var q = string.Join(" ", Velivo.Dopasowanie.Norm(pelny).Split(' ').Where(x => x.Length > 0 && !pom.Contains(x)));
                if (q.Length == 0) { Zapytaj(T("Jaki folder? Powiedz na przykład: dokumenty, pobrane, zdjęcia albo nazwę."), "folder"); return; }
                foreach (var z in ZnaneFoldery) foreach (var w in z.slowa.Split(' ')) if (Velivo.Dopasowanie.Brzmienie(q, w) >= 0.8) { Dymek(T("Otwieram: ") + q + ".", false, true); Otworz(z.adres, q); return; }
                var naj = await System.Threading.Tasks.Task.Run(() =>   // dyski poza oknem - uśpiony dysk nie zatrzymuje Asystenta
                {
                    var dom = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    var gdzie = new List<string> { dom, Path.Combine(dom, "Downloads") };
                    foreach (var s in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos }) gdzie.Add(Environment.GetFolderPath(s));
                    foreach (var d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Fixed && d.IsReady) gdzie.Add(d.RootDirectory.FullName);
                    var l = new List<(string p, double w)>();
                    foreach (var g in gdzie.Where(x => !string.IsNullOrEmpty(x)).Distinct())
                        try { foreach (var d in new DirectoryInfo(g).GetDirectories()) if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0) l.Add((d.FullName, Velivo.Dopasowanie.Podobne(q, Velivo.Dopasowanie.Norm(d.Name)))); } catch (Exception) { }
                    return l.Where(x => x.w >= 0.7).OrderByDescending(x => x.w).ThenBy(x => x.p.Length).Select(x => x.p).FirstOrDefault();
                });
                if (naj == null) { Dymek(T("Nie znalazłem folderu: ") + q + ".", false, true); return; }
                Dymek(T("Otwieram folder: ") + Path.GetFileName(naj) + ".", false, true); Otworz(naj, naj);
            }
            catch (Exception ex) { Mowa.Dziennik("folder: " + ex.Message); }
        }

        // ⏯ sterowanie tym, co gra w Odtwarzaczu: pauza / dalej, następny / poprzedni (kanał), zatrzymaj, „co leci”
        void Sterowanie(string t)
        {
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            var stan = Odtwarzacz("stan");
            if (stan == null) { Dymek(T("Odtwarzacz Velivo nie odpowiada – zaktualizuj Velivo albo Velivo Odtwarzacz do najnowszej wersji."), false, true); return; }
            var a = stan.Split('\u001f');
            if (a.Length < 5) { Dymek(T("Nic teraz nie gra – powiedz na przykład: kanał TVN albo film Szczęki."), false, true); return; }
            string kind = a[0], name = a[1], st = a[2], teraz = a[4];
            void P(string op, double n = 0) => Odtwarzacz("pilot\u001f" + op + "\u001f\u001f" + n.ToString(CultureInfo.InvariantCulture));
            if (Ma("leci", "what's on")) { Dymek((kind == "tv" ? T("Kanał ") : "") + name + (string.IsNullOrWhiteSpace(teraz) ? "" : T(". Teraz: ") + teraz) + ".", false, true); return; }
            if (Ma("zatrzymaj")) { P("stop"); Dymek(T("Zatrzymane."), false, true); return; }
            if (Ma("następny", "next")) { P("next"); return; }
            if (Ma("poprzedni", "previous")) { P("prev"); return; }
            if (Ma("pauz", "pause")) { if (st == "play") P("play"); return; }
            if (st != "play") P("play");   // dalej / wznów
        }

        // numer z listy wyboru: „dwa”, „drugi”, „2”
        bool WybierzNumer(string t)
        {
            if (wybor == null) return false;
            var slowa = new[] { new[] { "jeden", "pierwszy", "one", "first", "1" }, new[] { "dwa", "drugi", "two", "second", "2" }, new[] { "trzy", "trzeci", "three", "third", "3" }, new[] { "cztery", "czwarty", "four", "fourth", "4" }, new[] { "pięć", "piąty", "five", "fifth", "5" }, new[] { "sześć", "szósty", "six", "sixth", "6" } };
            var w = t.ToLowerInvariant().Split(' ');
            for (int i = 0; i < slowa.Length && i < wybor.Count; i++)
                if (w.Any(x => slowa[i].Contains(x))) { var x = wybor[i]; wybor = null; Graj(x.t, x.n); return true; }
            return false;
        }
    }
}
