using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VelivoGlukoza;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // ⏰ przypomnienia z Velivo Glucose Monitor (czyta jego plik, nic nie zmienia) i 🆘 prośba o pomoc przez Velivo Komunikator (jego API na tym komputerze)
    partial class App
    {
        // folder Glucose Monitor: zwykła instalacja i wersja z Microsoft Store (dane w folderze pakietu) - bierze ten, w którym odczyty są najświeższe
        // (właściciel 2026-12-22: „cukier” ciągle 2,3 - zostały stare odczyty zwykłej instalacji, a nowe zapisuje wersja ze sklepu)
        static string FolderGlukozy()
        {
            var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var d = Path.Combine(lad, "Velivo", "Glucose Monitor");
            var lista = new List<string> { d };
            try { foreach (var p in Directory.GetDirectories(Path.Combine(lad, "Packages"), "*Glucose*")) lista.Add(Path.Combine(p, "LocalCache", "Local", "Velivo", "Glucose Monitor")); } catch (Exception) { }
            DateTime Swiezy(string f) { try { var h = Path.Combine(f, "history.jsonl"); return File.Exists(h) ? File.GetLastWriteTimeUtc(h) : Directory.Exists(f) ? DateTime.MinValue.AddDays(1) : DateTime.MinValue; } catch (Exception) { return DateTime.MinValue; } }
            return lista.OrderByDescending(Swiezy).First();
        }

        // ⏰ dziś zaległe (niepotwierdzone, nieodłożone) i 4 najbliższe - jak karta „Najbliższe przypomnienia” w Glucose Monitor
        // terminy przypomnień Glucose Monitor na 8 dni: zaległe dziś (niepotwierdzone, nieodłożone) i nadchodzące; null = brak pliku, blad = nie da się odczytać
        static (List<(string n, DateTime o)> spoz, List<(string n, DateTime o)> nadch) Terminy(out string blad)
        {
            blad = null;
            var plik = Path.Combine(FolderGlukozy(), "przypomnienia.json");
            if (!File.Exists(plik)) return (null, null);
            List<Dictionary<string, object>> l;
            try { l = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(plik)); }
            catch (Exception ex) { blad = ex.Message; return (null, null); }
            string S(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as string : null;
            var teraz = DateTime.Now; var spoz = new List<(string n, DateTime o)>(); var nadch = new List<(string n, DateTime o)>();
            foreach (var p in l ?? new List<Dictionary<string, object>>())
            {
                if (p.TryGetValue("wl", out var wl) && wl is bool b && !b) continue;
                int coDni = p.TryGetValue("coDni", out var cd) && cd != null ? Convert.ToInt32(cd) : 0;
                var nazwa = ((S(p, "nazwa") ?? "") + " " + (S(p, "dawka") ?? "")).Trim(); if (nazwa.Length == 0) nazwa = T("przypomnienie");
                for (int dz = 0; dz < 8; dz++)
                {
                    var d = DateTime.Today.AddDays(dz); if (!Logika.Dzis(S(p, "dni") ?? "1111111", S(p, "start"), coDni, d)) continue;
                    foreach (var g in Logika.Godziny(S(p, "godz") ?? "08:00"))
                    {
                        var occ = d + g; if (S(p, "start") is string st && DateTime.TryParse(st, out var st0) && occ < st0) continue;
                        if (occ > teraz) nadch.Add((nazwa, occ));
                        else if (dz == 0 && Logika.Stan(S(p, "zrobione"), occ) == null && Odlozone(S(p, "odlozone"), occ) <= teraz) spoz.Add((nazwa, occ));
                    }
                }
            }
            return (spoz, nadch);
        }

        // ⏰ dziś zaległe (niepotwierdzone, nieodłożone) i 4 najbliższe - jak karta „Najbliższe przypomnienia” w Glucose Monitor
        string Przypomnienia()
        {
            var (spoz, nadch) = Terminy(out var blad);
            if (blad != null) return T("Nie udało się odczytać przypomnień: ") + blad;
            if (spoz == null) return T("Nie widzę przypomnień Velivo Glucose Monitor na tym komputerze.");
            if (spoz.Count == 0 && nadch.Count == 0) return T("Nie masz ustawionych przypomnień.");
            var w = new List<string>();
            foreach (var x in spoz.OrderBy(x => x.o)) w.Add(T("Czeka od ") + x.o.ToString("HH:mm") + ": " + x.n + ".");
            foreach (var x in nadch.OrderBy(x => x.o).Take(4)) w.Add((x.o.Date == DateTime.Today ? T("Dziś o ") : x.o.Date == DateTime.Today.AddDays(1) ? T("Jutro o ") : x.o.ToString("dd.MM", CultureInfo.InvariantCulture) + T(" o ")) + x.o.ToString("HH:mm") + ": " + x.n + ".");
            return string.Join("\n", w);
        }

        // 🔔 straż głosem (właściciel 2026-12-22: bez zmian w Glucose Monitor - jest w sklepie): co minutę czyta jego pliki i sam mówi
        // przypomnienie 5 minut przed i o czasie (każde raz) oraz alarm cukru poza progami Glucose Monitor (powtórka co 5 min, „wrócił do normy” raz)
        readonly HashSet<string> powiedziane = new HashSet<string>();
        DispatcherTimer straz; DateTime alarmOst = DateTime.MinValue; string alarmBył;
        void Oglos(string t) { if (dymki != null) Dymek(t, false, true); else Powiedz(t); }   // okno jeszcze nie otwarte (start z Windows) - sam głos
        void StrazStart()
        {
            straz = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            straz.Tick += async (a, e) =>
            {
                try
                {
                    var (zbl, odc) = await System.Threading.Tasks.Task.Run(() => (Terminy(out _).nadch, Najnowszy()));   // pliki poza oknem
                    var teraz = DateTime.Now;
                    foreach (var x in zbl ?? new List<(string n, DateTime o)>())
                    {
                        var m = (x.o - teraz).TotalMinutes; var k = x.o.ToString("s") + x.n;
                        if (m <= 5.5 && m > 4.5 && powiedziane.Add("5|" + k)) Oglos(T("Za 5 minut: ") + x.n + ".");
                        else if (m <= 1 && m > 0 && powiedziane.Add("0|" + k)) Oglos(T("Teraz: ") + x.n + ".");
                    }
                    if (odc != null && (teraz - odc.Ts).TotalMinutes <= 15)   // tylko świeży odczyt - stary nie wywołuje alarmu
                    {
                        string stan = odc.Mmol < odc.Nisko ? "nisko" : odc.Mmol > odc.Wysoko ? "wysoko" : null;
                        if (stan != null && (stan != alarmBył || (teraz - alarmOst).TotalMinutes >= 5))
                        { alarmBył = stan; alarmOst = teraz; Oglos((stan == "nisko" ? T("Uwaga, cukier niski: ") : T("Uwaga, cukier wysoki: ")) + Wartosc(odc) + Trend(odc) + "."); }
                        else if (stan == null && alarmBył != null) { alarmBył = null; Oglos(T("Cukier wrócił do normy: ") + Wartosc(odc) + "."); }
                    }
                    if (powiedziane.Count > 500) powiedziane.Clear();
                }
                catch (Exception ex) { Mowa.Dziennik("straż: " + ex.Message); }
            };
            straz.Start();
        }

        static DateTime Odlozone(string odl, DateTime occ)
        {
            foreach (var x in (odl ?? "").Split(';')) { var a = x.Split('|'); if (a.Length == 2 && a[0] == Logika.Klucz(occ) && DateTime.TryParse(a[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d; }
            return DateTime.MinValue;
        }

        // 🔌 API Velivo / Velivo Komunikator na tym komputerze (127.0.0.1:41930, klucz z folderu wspólnych danych)
        static string Api(string zapytanie, out string blad)
        {
            blad = null;
            try
            {
                var klucz = File.ReadAllText(KluczApi()).Trim();
                using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(8) })
                {
                    h.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", klucz);
                    var odp = h.GetAsync("http://127.0.0.1:41930" + zapytanie).GetAwaiter().GetResult();
                    var t = odp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (!odp.IsSuccessStatusCode) { var m = Regex.Match(t, "\"blad\"\\s*:\\s*\"([^\"]*)\""); blad = m.Success ? m.Groups[1].Value : ((int)odp.StatusCode).ToString(); return null; }
                    return t;
                }
            }
            catch (Exception) { blad = T("Velivo ani Velivo Komunikator nie działa na tym komputerze – uruchom jeden z nich."); return null; }
        }

        // klucz API w folderze wspólnych danych Velivo: zapisany w spisie Velivo (HKCU\Software\Velivo „Dane”), potem obecne i dawne miejsca (jak VelivoData.Root)
        static string KluczApi()
        {
            var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); string spis = null;
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo")) spis = k?.GetValue("Dane") as string; } catch (Exception) { }
            foreach (var d in new[] { spis, Path.Combine(lad, "Velivo", "Dane"), Path.Combine(lad, "Przegladarka"), Path.Combine(lad, "Programs", "Velivo", "Dane") })
                if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "api-klucz.txt"))) return Path.Combine(d, "api-klucz.txt");
            throw new FileNotFoundException("api-klucz.txt");
        }

        static string Ust(string k) { try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) return r?.GetValue(k) as string; } catch (Exception) { return null; } }
        static void Ust(string k, string v) { try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Asystent")) r.SetValue(k, v); } catch (Exception) { } }

        // 🆘 wybór osoby z rozmów Velivo (raz); duże przyciski, Esc zamyka
        void WybierzPomoc(Action potem)
        {
            var json = Api("/api/kontakty", out var blad);
            if (json == null) { Dymek(blad, false, true); return; }
            var osoby = Regex.Matches(json, "\"id\"\\s*:\\s*\"([^\"]*)\"\\s*,\\s*\"nazwa\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(m => (id: m.Groups[1].Value, n: Regex.Unescape(m.Groups[2].Value))).ToList();
            if (osoby.Count == 0) { Dymek(T("Nie masz jeszcze nikogo w rozmowach Velivo – dodaj osobę w Velivo Komunikator."), false, true); return; }
            var o = new Window { Title = T("🆘 Komu wysłać prośbę o pomoc?"), Owner = win, Width = 800, Height = 450, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 20 };
            var sp = new StackPanel { Margin = new Thickness(28, 22, 28, 22) };
            sp.Children.Add(new TextBlock { Text = T("🆘 Komu wysłać prośbę o pomoc?"), FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) });
            var lista = new StackPanel();
            foreach (var x in osoby) { var os = x; lista.Children.Add(Szeroki("👤 " + os.n, () => { Ust("pomoc-id", os.id); Ust("pomoc-nazwa", os.n); o.Close(); potem?.Invoke(); })); }
            sp.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }

        // 📞 „zadzwoń do mamy” / „zadzwoń wideo do Ani”: Velivo / Komunikator szuka osoby po imieniu (to samo dopasowanie co tytuły), kilka podobnych = wybór
        bool wyborWideo;
        void Zadzwon(string pelny, bool wideo)
        {
            var pomin = new[] { "zadzwoń", "zadzwon", "do", "wideo", "video", "przez", "call", "to", "with" };
            var kto = string.Join(" ", (pelny ?? "").Split(' ').Where(x => x.Length > 0 && !pomin.Contains(x.ToLowerInvariant())));
            if (kto.Length == 0) { Dymek(T("Powiedz: zadzwoń do – i imię, na przykład: zadzwoń do mamy."), false, true); return; }
            wyborWideo = wideo;
            DzwonOdp(Api("/api/dzwon?kto=" + Uri.EscapeDataString(kto) + (wideo ? "&wideo=1" : ""), out var blad), blad, true);
        }

        void DzwonOdp(string json, string blad, bool mozeWybor)
        {
            if (json == null) { Dymek(blad == "nie ma takiej osoby w rozmowach" ? T("Nie znalazłem tej osoby w rozmowach Velivo.") : T("Nie udało się zadzwonić: ") + blad, false, true); return; }
            var m = Regex.Match(json, "\"dzwonie\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (m.Success) { Dymek(T("Dzwonię do: ") + Regex.Unescape(m.Groups[1].Value) + ".", false, true); return; }
            if (!mozeWybor) return;
            var osoby = Regex.Matches(json, "\"id\"\\s*:\\s*\"([^\"]*)\"\\s*,\\s*\"nazwa\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(x => ("osoba:" + x.Groups[1].Value, Regex.Unescape(x.Groups[2].Value))).ToList();
            if (osoby.Count == 0) { Dymek(T("Nie znalazłem tej osoby w rozmowach Velivo."), false, true); return; }
            wybor = osoby;
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = T("Do kogo? Kliknij albo powiedz numer:"), FontSize = 18, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
            for (int i = 0; i < wybor.Count; i++) { var x = wybor[i]; var b = Szeroki((i + 1) + ". 👤 " + x.n, () => { wybor = null; Graj(x.t, x.n); }); b.Height = 44; sp.Children.Add(b); }
            dymki.Children.Add(new Border { Background = Velivo.VelivoTlo.K(0xFF, 0x22, 0x26, 0x34), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left, Child = sp });
            dymkiSv?.ScrollToEnd();
            Powiedz(T("Do kogo? ") + string.Join(". ", wybor.Select((x, i) => (i + 1) + ". " + x.n)) + ".");
        }

        DispatcherTimer odliczanie;

        // 🆘 prośba o pomoc: 5 s na odwołanie (Esc albo „stop”), potem wiadomość przez Komunikator z godziną i - gdy jest - glukozą
        void Pomoc()
        {
            var id = Ust("pomoc-id"); var kto = Ust("pomoc-nazwa");
            if (id == null) { WybierzPomoc(Pomoc); return; }
            if (odliczanie != null) return;
            int s = 5;
            Dymek(T("Za 5 sekund wyślę prośbę o pomoc do: ") + kto + T(". Esc – odwołaj."), false, true);
            odliczanie = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            odliczanie.Tick += (a, e) =>
            {
                if (--s > 0) return;
                odliczanie.Stop(); odliczanie = null;
                var c = Cukier(); var gl = c.StartsWith(T("Glukoza ")) ? "\n" + c : "";
                var tekst = T("🆘 Potrzebuję pomocy! (Velivo Asystent, ") + Environment.MachineName + ", " + DateTime.Now.ToString("HH:mm") + ")" + gl;
                System.Threading.Tasks.Task.Run(() =>   // wysyłka poza oknem - Komunikator, który nie odpowiada, nie zamraża Asystenta na 8 s
                {
                    var wynik = Api("/api/wyslij?do=" + Uri.EscapeDataString(id) + "&tekst=" + Uri.EscapeDataString(tekst), out var blad);
                    Dispatcher.BeginInvoke(new Action(() => Dymek(wynik != null ? T("✓ Wysłano prośbę o pomoc do: ") + kto + "." : T("Nie udało się wysłać prośby o pomoc: ") + blad, false, true)));
                });
            };
            odliczanie.Start();
        }

        bool OdwolajPomoc()
        {
            if (odliczanie == null) return false;
            odliczanie.Stop(); odliczanie = null; Dymek(T("Odwołane – prośba o pomoc nie została wysłana."), false, true); return true;
        }
    }
}
