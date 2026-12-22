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

        // 🔊 głośność: „w komputerze” albo gdy Odtwarzacz nic nie gra - cały Windows (klawisze głośności, po 2 %), inaczej to, co gra w Odtwarzaczu; „wycisz” = do zera
        static readonly string[] Glosnosci = { "głośniej", "ciszej", "ścisz", "przycisz", "wycisz", "podgłoś", "zgłośn", "głośność", "louder", "quieter", "volume", "mute" };
        void Glosnosc(string t)
        {
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            bool zero = Ma("wycisz", "mute"), dol = zero || Ma("ścisz", "przycisz", "ciszej", "zmniejsz", "quieter", "down", "lower"), gora = !dol && Ma("głośniej", "podgłoś", "zgłośn", "zwiększ", "louder", "up", "raise");
            if (!dol && !gora) { Dymek(T("Powiedz: głośniej albo ciszej."), false, true); return; }
            if (!zero && !Ma("komputer", "windows", "system", "computer") && (Odtwarzacz("stan") ?? "").Split('\u001f').Length >= 5) { Sterowanie(dol ? "ciszej" : "głośniej"); return; }
            for (int i = 0; i < (zero ? 50 : 5); i++) { byte k = dol ? (byte)0xAE : (byte)0xAF; keybd_event(k, 0, 0, UIntPtr.Zero); keybd_event(k, 0, 2, UIntPtr.Zero); }
            Dymek(zero ? T("Wyciszyłem komputer. Powiedz „głośniej”, aby przywrócić dźwięk.") : dol ? T("Ściszyłem komputer.") : T("Podgłośniłem komputer."), false, !zero);
        }

        // ⏯ sterowanie tym, co gra w Odtwarzaczu: pauza / dalej, następny / poprzedni (kanał), głośniej / ciszej o 10 %, zatrzymaj, „co leci”
        void Sterowanie(string t)
        {
            bool Ma(params string[] s) => s.Any(x => t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            var stan = Odtwarzacz("stan");
            if (stan == null) { Dymek(T("Odtwarzacz Velivo nie odpowiada – zaktualizuj Velivo albo Velivo Odtwarzacz do najnowszej wersji."), false, true); return; }
            var a = stan.Split('\u001f');
            if (a.Length < 5) { Dymek(T("Nic teraz nie gra – powiedz na przykład: kanał TVN albo film Szczęki."), false, true); return; }
            string kind = a[0], name = a[1], st = a[2], teraz = a[4]; int.TryParse(a[3], out var vol);
            void P(string op, double n = 0) => Odtwarzacz("pilot\u001f" + op + "\u001f\u001f" + n.ToString(CultureInfo.InvariantCulture));
            if (Ma("leci", "what's on")) { Dymek((kind == "tv" ? T("Kanał ") : "") + name + (string.IsNullOrWhiteSpace(teraz) ? "" : T(". Teraz: ") + teraz) + ".", false, true); return; }
            if (Ma("zatrzymaj")) { P("stop"); Dymek(T("Zatrzymane."), false, true); return; }
            if (Ma("następny", "next")) { P("next"); return; }
            if (Ma("poprzedni", "previous")) { P("prev"); return; }
            if (Ma("głośniej")) { P("vol", Math.Min(125, vol + 10)); return; }
            if (Ma("ciszej")) { P("vol", Math.Max(0, vol - 10)); return; }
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
