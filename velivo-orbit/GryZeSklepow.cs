using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace VelivoOrbit
{
    // 🎮 gry, które sklepy mają zapisane jako zainstalowane (właściciel 2026-12-28: „skoro aplikacja Nvidia potrafi rozpoznawać zainstalowane gry, xbox też, dlaczego orbit nie może … jako bezpiecznik”). Tylko odczyt ich własnych list z dysku i rejestru, bez internetu i logowania.
    // Dwa pożytki: gra bez żadnego skrótu też leży na planecie Gry, a program leżący w folderze znanej gry jest rozpoznany jako gra. Pierwszeństwo mają skróty i baza Orbita: ta sama gra to dalej jedno koło, ze swoją nazwą i miejscem
    static class GryZeSklepow
    {
        internal sealed class Gra { internal string Id, Nazwa, Nr = "", Folder = "", Otworz, Cel = "", Ikona; }
        // w próbach podstawiane
        internal static Func<string> SteamGdzie = () => (Wartosc(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath") ?? "").Replace('/', '\\'), EpicGdzie = () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        internal static RegistryKey Rejestr = null; internal static string Klucz = "SOFTWARE";
        static readonly HashSet<string> _narzedzia = new HashSet<string> { "228980", "250820", "1070560", "1391110", "1628350" };   // dodatki Steam: wspólne biblioteki, SteamVR, środowiska Linuksa

        static string Wartosc(RegistryKey k, string s, string n) { try { using (var c = k.OpenSubKey(s)) return c?.GetValue(n)?.ToString(); } catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException) { return null; } }
        // sklepy zapisują się w części 32-bitowej rejestru, usługi Xbox w 64-bitowej
        static T Maszyna<T>(bool stare, Func<RegistryKey, T> a) { if (Rejestr != null) return a(Rejestr); using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, stare ? RegistryView.Registry32 : RegistryView.Registry64)) return a(k); }

        internal static List<Gra> Czytaj()
        {
            var l = new List<Gra>(); void P(string co, Action a) { try { a(); } catch (Exception ex) { Dziennik.Blad(ex, "gry: " + co); } } P("Steam", () => Steam(l)); P("Epic", () => Epic(l)); P("GOG", () => Gog(l)); P("Ubisoft", () => Ubisoft(l)); return l;
        }
        static string Pole(string t, string n) { var m = Regex.Match(t, "\"" + n + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\") : ""; }
        static void Steam(List<Gra> l)
        {
            var jest = new HashSet<string>(); var odlaczone = new HashSet<string>(); bool pewne = Biblioteki(odlaczone, out var bib);
            var tu = new HashSet<string>(); var tam = new HashSet<string>(); foreach (var f in bib)
            {
                bool siec = Sieciowy(f); foreach (var p in Directory.GetFiles(f, "appmanifest_*.acf"))
                {
                    jest.Add(Path.GetFileNameWithoutExtension(p).Substring(12));   // także ta, która się właśnie pobiera albo aktualizuje
                    string t; try { t = File.ReadAllText(p, Encoding.UTF8); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { continue; }   // Steam właśnie go zapisuje
                    string id = Pole(t, "appid"), n = Pole(t, "name"), gdzie = Path.Combine(f, "common", Pole(t, "installdir")); int.TryParse(Pole(t, "StateFlags"), out int stan); if (id == "" || n == "" || (stan & 4) == 0 || _narzedzia.Contains(id) || n.StartsWith("Proton ", StringComparison.Ordinal) || n.StartsWith("Steam Linux Runtime", StringComparison.Ordinal) || !Directory.Exists(gdzie)) continue;   // 4 = w pełni zainstalowana
                    (siec ? tam : tu).Add(id);
                    var a = "steam://rungameid/" + id; l.Add(new Gra { Id = "gra:steam:" + id, Nr = id, Nazwa = n, Folder = gdzie, Otworz = a, Cel = a, Ikona = IkonaOdinstalowania("Steam App " + id) });
                }
            }
            tam.ExceptWith(tu); steamTam = tam; if (pewne) { steamOdlaczone = odlaczone; steamJest = jest; }
        }
        // Folder gier Steam może leżeć na drugim komputerze (właściciel 2026-12-28: „po co instalować tę grę na dwóch komputerach”). Gra działa wtedy jak każda, ale odinstalowanie kasuje ją tam, gdzie leży. Ta, która jest też tutaj, się nie liczy
        internal static Func<string, bool> Sieciowy = Rozpoznanie.WSieci; static volatile HashSet<string> steamTam = new HashSet<string>();
        internal static bool NaInnym(Rzecz r) => r != null && _steam.Match(r.Otworz + " " + r.Cel + " " + r.Arg) is Match m && m.Success && steamTam.Contains(m.Groups[1].Value);
        internal static bool NaInnym(Odinstalowanie.Wpis x) => x.Klucz?.StartsWith("Steam App ", StringComparison.Ordinal) == true && steamTam.Contains(x.Klucz.Substring(10));
        // foldery gier Steam na podłączonych dyskach; gry z odłączonych Steam ma wypisane w tym samym pliku. false = nie ma spisu, więc o braku gry nic nie wiadomo
        static bool Biblioteki(HashSet<string> odlaczone, out List<string> l)
        {
            l = new List<string>(); var g = SteamGdzie(); if (g.Length < 3) return false; var glowny = Path.Combine(g.TrimEnd('\\'), "steamapps"); if (Directory.Exists(glowny)) l.Add(glowny); var spis = Path.Combine(glowny, "libraryfolders.vdf"); if (!File.Exists(spis)) return false; var t = File.ReadAllText(spis, Encoding.UTF8);
            var m = Regex.Matches(t, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase); for (int i = 0; i < m.Count; i++)
            {
                var f = Path.Combine(m[i].Groups[1].Value.Replace(@"\\", @"\").TrimEnd('\\'), "steamapps"); if (Directory.Exists(f)) { l.Add(f); continue; }
                int od = m[i].Index, ile = (i + 1 < m.Count ? m[i + 1].Index : t.Length) - od; foreach (Match a in Regex.Matches(t.Substring(od, ile), "\"(\\d+)\"\\s+\"\\d+\"")) odlaczone.Add(a.Groups[1].Value);
            }
            l = l.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); return true;
        }

        // ---------- czy gra ze skrótu dalej jest ----------
        // Skrót do gry ze sklepu nie wskazuje jej pliku, więc po odinstalowaniu zostawał sam i wyglądał jak gra (właściciel 2026-12-28: „odinstalowałem grę Asylum, ale pozostało to co widać”). Pewne jest tylko to, co mówi spis samego sklepu
        static HashSet<string> steamJest, steamOdlaczone, epicJest;   // null = nie wiadomo
        static readonly Regex _epic = new Regex(@"com\.epicgames\.launcher://apps/([^?\s]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        // true - jest, false - sklep już jej nie ma, null - nie wiadomo. Długie numery to programy dopisane do Steam ręcznie; w jego spisie ich nie ma
        internal static bool? Stan(string adresy)
        {
            var m = _steam.Match(adresy); if (m.Success) { var id = m.Groups[1].Value; return steamJest == null || !uint.TryParse(id, out _) ? null : steamJest.Contains(id) ? true : steamOdlaczone.Contains(id) ? (bool?)null : false; }
            m = _epic.Match(adresy); if (!m.Success || epicJest == null) return null; var a = m.Groups[1].Value.Replace("%3a", ":").Replace("%3A", ":"); return epicJest.Contains(a.Substring(a.LastIndexOf(':') + 1));
        }
        // sklep odinstalował albo dokończył instalować grę; pliki czytane tylko wtedy, gdy zmieniły się ich daty
        static string daty, zainstalowane; static readonly object _kl = new object();
        // kiedy Steam ostatnio włączał grę, także gdy ruszyła z jego okna, a nie z Orbita; gra z cudzego komputera się nie liczy, bo to on w nią grał
        static volatile Dictionary<string, DateTime> steamGrane = new Dictionary<string, DateTime>();
        internal static void DopiszGrane(IEnumerable<Rzecz> l) { var g = steamGrane; if (g.Count > 0) foreach (var r in l) if (r.Program && _steam.Match(r.Otworz + " " + r.Cel + " " + r.Arg) is Match m && m.Success && g.TryGetValue(m.Groups[1].Value, out var t) && t <= DateTime.Now && t > r.Ostatnio) r.Ostatnio = t; }
        internal static bool Zmienione()
        {
            lock (_kl)
            {
                var pliki = new List<FileInfo>(); Biblioteki(new HashSet<string>(), out var bib); foreach (var f in bib) if (Directory.Exists(f)) pliki.AddRange(new DirectoryInfo(f).GetFiles("appmanifest_*.acf")); if (Directory.Exists(EpicGdzie())) pliki.AddRange(new DirectoryInfo(EpicGdzie()).GetFiles("*.item"));
                var d = string.Join("|", pliki.Select(p => p.FullName + p.LastWriteTimeUtc.Ticks)); if (d == daty) return false;
                var gr = new Dictionary<string, DateTime>(); bool Jest(FileInfo p)
                {
                    if (p.Extension != ".acf") return true; var t = File.ReadAllText(p.FullName, Encoding.UTF8); if (long.TryParse(Pole(t, "LastPlayed"), out var s) && s > 1e9 && s < 4e9 && !Sieciowy(p.DirectoryName)) gr[Pole(t, "appid")] = DateTimeOffset.FromUnixTimeSeconds(s).LocalDateTime; return int.TryParse(Pole(t, "StateFlags"), out int stan) && (stan & 4) != 0;
                }
                var z = string.Join("|", pliki.Where(Jest).Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal)); daty = d; steamGrane = gr; if (z == zainstalowane) return false; bool pierwszy = zainstalowane == null; zainstalowane = z; return !pierwszy;
            }
        }
        static void Epic(List<Gra> l)
        {
            var f = EpicGdzie(); if (!Directory.Exists(f)) return; var jest = new HashSet<string>(StringComparer.OrdinalIgnoreCase); bool wszystkie = true; foreach (var p in Directory.GetFiles(f, "*.item"))
            {
                Dictionary<string, object> d; try { d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(p, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { wszystkie = false; continue; }
                string S(string k) => d.TryGetValue(k, out var v) ? v as string ?? "" : ""; string n = S("DisplayName"), g = S("InstallLocation").Replace('/', '\\'), app = S("AppName"), ex1 = S("LaunchExecutable").Replace('/', '\\'); jest.Add(app); bool gry = !(d.TryGetValue("AppCategories", out var ka) && ka is System.Collections.IEnumerable e) || e.Cast<object>().Any(x => (x as string) == "games"); if (n == "" || app == "" || g == "" || ex1 == "" || !gry || d.TryGetValue("bIsIncompleteInstall", out var nie) && nie is bool b && b) continue;   // silnik i dodatki nie są grami
                string cel; try { cel = Path.Combine(g, ex1); } catch (ArgumentException) { continue; } if (!File.Exists(cel)) continue; var klucz = S("CatalogNamespace") != "" && S("CatalogItemId") != "" ? S("CatalogNamespace") + "%3A" + S("CatalogItemId") + "%3A" + app : app; l.Add(new Gra { Id = "gra:epic:" + app.ToLowerInvariant(), Nazwa = n, Folder = g, Otworz = "com.epicgames.launcher://apps/" + klucz + "?action=launch&silent=true", Cel = cel, Ikona = cel });
            }
            epicJest = wszystkie ? jest : null;
        }
        static void Gog(List<Gra> l) => Maszyna(true, m =>
        {
            using (var k = m.OpenSubKey(Klucz + @"\GOG.com\Games")) foreach (var id in k?.GetSubKeyNames() ?? new string[0]) using (var g = k.OpenSubKey(id))
            {
                string n = g?.GetValue("gameName") as string, ex = g?.GetValue("exe") as string, f = g?.GetValue("path") as string; if (string.IsNullOrEmpty(n) || string.IsNullOrEmpty(ex) || !string.IsNullOrEmpty(g.GetValue("dependsOn") as string) || !File.Exists(ex)) continue; l.Add(new Gra { Id = "gra:gog:" + id, Nazwa = n, Folder = f ?? "", Otworz = ex, Cel = ex, Ikona = ex });
            }
            return 0;
        });
        static void Ubisoft(List<Gra> l) => Maszyna(true, m =>
        {
            using (var k = m.OpenSubKey(Klucz + @"\Ubisoft\Launcher\Installs")) foreach (var id in k?.GetSubKeyNames() ?? new string[0]) using (var g = k.OpenSubKey(id))
            {
                var f = ((g?.GetValue("InstallDir") as string) ?? "").Replace('/', '\\').TrimEnd('\\'); if (f.Length < 4 || !Directory.Exists(f)) continue; var od = Klucz + @"\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install " + id; var n = Wartosc(m, od, "DisplayName"); if (string.IsNullOrEmpty(n)) n = Path.GetFileName(f); l.Add(new Gra { Id = "gra:ubi:" + id, Nazwa = n, Folder = f, Otworz = "uplay://launch/" + id + "/0", Cel = "uplay://launch/" + id, Ikona = Czysta(Wartosc(m, od, "DisplayIcon")) });
            }
            return 0;
        });
        static string IkonaOdinstalowania(string n) { foreach (var stare in new[] { false, true }) { var i = Czysta(Maszyna(stare, m => Wartosc(m, Klucz + @"\Microsoft\Windows\CurrentVersion\Uninstall\" + n, "DisplayIcon"))); if (i != null) return i; } return null; }
        static string Czysta(string s) { if (string.IsNullOrEmpty(s)) return null; s = s.Trim(); int i = s.LastIndexOf(','); if (i > 2 && int.TryParse(s.Substring(i + 1), out _)) s = s.Substring(0, i); s = s.Trim('"'); return s.Length > 3 && s[1] == ':' && File.Exists(s) ? s : null; }
        // gry z aplikacji Xbox są na liście aplikacji Windows; usługi gier mają spis ich pakietów (pełne nazwy: Nazwa_wersja_x64__wydawca)
        static HashSet<string> Xbox()
        {
            var s = new HashSet<string>(StringComparer.OrdinalIgnoreCase); try { Maszyna(false, m => { using (var k = m.OpenSubKey(Klucz + @"\Microsoft\GamingServices\PackageRepository\Package")) foreach (var n in (k?.GetValueNames() ?? new string[0]).Concat(k?.GetSubKeyNames() ?? new string[0])) { int a = n.IndexOf('_'), b = n.LastIndexOf('_'); if (a > 0 && b > a) s.Add(n.Substring(0, a) + n.Substring(b)); } return 0; }); } catch (Exception ex) { Dziennik.Blad(ex, "gry: Xbox"); } return s;
        }

        // znane z tego odczytu; czytane tylko w wątku odczytu
        static List<Gra> znane = new List<Gra>(); static HashSet<string> xbox = new HashSet<string>(), nazwy = new HashSet<string>();
        internal static List<Gra> Wczytaj() { steamJest = steamOdlaczone = epicJest = null; try { Zmienione(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } znane = Czytaj(); xbox = Xbox(); nazwy = new HashSet<string>(znane.Select(g => Czytnik.Klucz(g.Nazwa)).Where(n => n != "")); return znane; }
        internal static Rzecz NaRzecz(Gra g) { var r = new Rzecz { Id = g.Id, Nazwa = g.Nazwa, Otworz = g.Otworz, Cel = g.Cel, IkonaZ = Obraz(g), Program = true, Dom = "gry" }; try { if (g.Folder != "") r.Dodano = Directory.GetCreationTime(g.Folder); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { } return r; }
        static readonly Regex _steam = new Regex(@"(?:rungameid/|-applaunch\s+)(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); static string Adres(string s) { int i = s.IndexOf('?'); s = i < 0 ? s : s.Substring(0, i); return s.Replace("%3a", "%3A"); }
        // ta sama gra, choć skrót nazywa się inaczej (właściciel: „byle się nie dublowały”): po nazwie, numerze w Steam, adresie w sklepie, pliku programu albo dlatego, że skrót prowadzi do jej folderu
        internal static bool TaSama(string nazwa, string cel, string arg, Gra g)
        {
            var n = Czytnik.Klucz(nazwa); if (n != "" && n == Czytnik.Klucz(g.Nazwa)) return true; if (g.Nr != "" && _steam.Match(cel + " " + arg) is Match m && m.Success) return m.Groups[1].Value == g.Nr; if (cel == "") return false;
            if (cel.Equals(g.Cel, StringComparison.OrdinalIgnoreCase) || cel.Contains("://") && (Adres(cel).Equals(Adres(g.Otworz), StringComparison.OrdinalIgnoreCase) || g.Cel.Contains("://") && Adres(cel).StartsWith(g.Cel + "/", StringComparison.OrdinalIgnoreCase))) return true; return WFolderze(cel, g) && !_dodatek.IsMatch(nazwa + " " + Path.GetFileNameWithoutExtension(cel).Replace('_', ' '));
        }
        // program obok gry (ustawienia, edytor, serwer) to nie ona
        static readonly Regex _dodatek = new Regex(@"\b(setup|config\w*|settings|ustawienia|server|serwer|editor|edytor|tools?|uninst\w*|crash\w*|mod manager|benchmark)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static bool WFolderze(string cel, Gra g) => cel.Length > 3 && cel[1] == ':' && g.Folder.Length > 3 && cel.StartsWith(g.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        // sklep przeniósł grę na inny dysk: folder nazywa się tak samo i leży w nim to samo
        internal static bool Przeniesiona(string cel, Gra g) { var f = Path.GetFileName(g.Folder.TrimEnd('\\')); int i = f == "" ? -1 : cel.IndexOf("\\" + f + "\\", StringComparison.OrdinalIgnoreCase); return i > 0 && File.Exists(Path.Combine(g.Folder, cel.Substring(i + f.Length + 2))); }
        // sklep często nie ma na dysku pliku z ikoną gry i Windows pokazuje wtedy białą kartkę (właściciel 2026-12-28: BioShock); folder znaczy: ikona z programu tej gry
        internal static string Obraz(Gra g) => g.Ikona ?? (g.Folder == "" ? null : g.Folder);
        internal static bool ToGra(Rzecz r)
        {
            if (nazwy.Contains(Czytnik.Klucz(r.Nazwa))) return true; int i = r.Aumid?.IndexOf('!') ?? -1; if (i > 0 && xbox.Contains(r.Aumid.Substring(0, i))) return true;
            return znane.Any(g => WFolderze(r.Cel, g));
        }
    }
}
