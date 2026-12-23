using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace VelivoSaveVault
{
    // własna ocena „gra czy nie gra”: waży dowody z folderu (regresja logistyczna) i uczy się na decyzjach użytkownika. Nic nie wysyła; pamięć w ocena.json.
    // Wagi startowe są stałe, a po każdej decyzji liczone od nowa ze wszystkich przykładów - zmiana zdania zastępuje stary przykład i nic nie „rozjeżdża się” z czasem.
    sealed class Ocena
    {
        internal sealed class Wynik { public double P; public string Powod; public bool Gra => P >= 0.65; public bool NieGra => P <= 0.35; public bool Pewne => P < 0.1; }
        static readonly Dictionary<string, double> Start = new Dictionary<string, double> { ["stala"] = -0.3, ["zapisy"] = 2.2, ["nazwy"] = 1.2, ["miejsce"] = 2, ["unity"] = 1.2, ["silnik"] = 2.5, ["znana"] = 2.2, ["sklep"] = 3, ["program"] = -6, ["kod"] = -5, ["duzo"] = -3 };
        static Dictionary<string, string> Slowa => new Dictionary<string, string> { ["zapisy"] = Tr("pliki zapisów"), ["nazwy"] = Tr("nazwy jak zapisy"), ["miejsce"] = Tr("typowe miejsce gier"), ["unity"] = Tr("typowe miejsce gier"), ["silnik"] = Tr("ślad silnika gry"), ["znana"] = Tr("zainstalowana gra"), ["sklep"] = Tr("gra ze sklepu"), ["program"] = Tr("znany program"), ["kod"] = Tr("w środku pliki programu"), ["duzo"] = Tr("za dużo plików jak na zapisy") };
        // narzędzia i zwykłe programy, które trzymają w AppData foldery podobne do zapisów
        static readonly HashSet<string> Programy = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Android", "Android Open Source Project", ".android", "AndroidStudio", "JetBrains", "Gradle", "NuGet", "npm", "npm-cache", "pnpm", "Yarn", "pip", "Python", "Docker", "Docker Desktop", "GitHubDesktop", "GitHub Desktop", "Code", "Arduino15", "Xamarin", "Postman", "Slack", "Zoom", "WhatsApp", "Telegram Desktop", "Signal", "Notepad++", "BraveSoftware", "Opera Software", "Vivaldi", "Chromium", "CrashDumps", "SquirrelTemp", "Publishers", "Autodesk", "7-Zip", "WinRAR", "TeamViewer", "AnyDesk", "Dropbox", "OneDrive" };
        static readonly HashSet<string> PlikiProgramow = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".dll", ".so", ".a", ".lib", ".jar", ".aar", ".dex", ".class", ".java", ".kt", ".h", ".hpp", ".c", ".cpp", ".cs", ".py", ".pyc", ".js", ".ts", ".map", ".pdb", ".node", ".vst3", ".fxp", ".fxb", ".vstpreset", ".nki", ".ncw", ".sys", ".msi", ".cab", ".nupkg", ".whl", ".proto", ".cmake" };
        static readonly HashSet<string> Zwykle = new HashSet<string> { "appdata", "local", "roaming", "locallow", "documents", "dokumenty", "saved", "games", "saves", "save", "savegames", "savegame", "data", "desktop", "steam", "users", "public", "game", "profile", "profiles", "program", "files", "programdata", "remote", "common", "steamapps", "userdata" };
        static readonly Regex Nazwa = new Regex(@"^(save|slot|autosave|quicksave|gamesave|zapis)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        const int DuzoPlikow = 3000, NajPrzykladow = 500;

        static string Plik => Path.Combine(Silnik.Dane, "ocena.json");
        readonly ConcurrentDictionary<string, Dictionary<string, double>> cechy = new ConcurrentDictionary<string, Dictionary<string, double>>(); readonly object zamek = new object();
        readonly List<(string Klucz, bool Gra, Dictionary<string, double> C)> przyklady = new List<(string, bool, Dictionary<string, double>)>(); volatile Dictionary<string, double> wagi = Start;

        internal Ocena()
        {
            foreach (var o in Json.Arr(Json.Load(Plik)) ?? new List<object>()) if (Json.Obj(o) is Dictionary<string, object> p && Json.Obj(Json.Get(p, "Cechy")) is Dictionary<string, object> c) przyklady.Add((Json.Str(Json.Get(p, "Folder")), Json.Bool(Json.Get(p, "Gra"), false), c.ToDictionary(x => x.Key, x => Convert.ToDouble(x.Value, System.Globalization.CultureInfo.InvariantCulture))));
            Licz();
        }
        static string Klucz(string d) => d.TrimEnd('\\').ToLowerInvariant();
        // folder sprawdzony raz na uruchomienie programu; wołane z wątku szukania
        internal void Zbadaj(string dir, string gra, bool znana, ICollection<string> zapisy) { if (!cechy.ContainsKey(Klucz(dir))) cechy[Klucz(dir)] = Cechy(dir, gra, znana, zapisy); }
        internal Wynik Daj(string dir)
        {
            if (dir == null || !cechy.TryGetValue(Klucz(dir), out var c)) return null; var w = wagi; double s = 0; foreach (var x in c) if (w.TryGetValue(x.Key, out var v)) s += v * x.Value;
            var naj = c.Where(x => x.Key != "stala" && w.ContainsKey(x.Key) && w[x.Key] * x.Value * s > 0).OrderByDescending(x => Math.Abs(w[x.Key] * x.Value)).Select(x => x.Key).FirstOrDefault();
            return new Wynik { P = 1 / (1 + Math.Exp(-s)), Powod = naj == null ? Tr("za mało śladów") : Slowa.TryGetValue(naj, out var t) ? t : Tr("tak oceniasz podobne") };
        }
        internal void Ucz(string dir, bool gra)
        {
            if (dir == null || !cechy.TryGetValue(Klucz(dir), out var c)) return;
            lock (zamek) { przyklady.RemoveAll(x => x.Klucz == Klucz(dir)); przyklady.Add((Klucz(dir), gra, c)); if (przyklady.Count > NajPrzykladow) przyklady.RemoveAt(0); Zapisz(); }
        }
        internal void Zapomnij(string folder) { lock (zamek) if (przyklady.RemoveAll(x => FileX.PathEqualsOrUnder(x.Klucz, folder)) > 0) Zapisz(); }
        void Zapisz() { Licz(); FileX.EnsureDir(Silnik.Dane); Json.Save(Plik, przyklady.Select(x => (object)new Dictionary<string, object> { ["Folder"] = x.Klucz, ["Gra"] = x.Gra, ["Cechy"] = x.C.ToDictionary(y => y.Key, y => (object)Math.Round(y.Value, 3)) }).ToList()); }
        // dowody stałe zmieniają się powoli (jeden dziwny folder nie psuje reguł), słowa i rodzaje plików szybko
        void Licz()
        {
            var w = new Dictionary<string, double>(Start);
            for (int krok = 0; krok < 40; krok++) foreach (var x in przyklady)
                {
                    double s = 0; foreach (var c in x.C) if (w.TryGetValue(c.Key, out var v)) s += v * c.Value; double blad = (x.Gra ? 1 : 0) - 1 / (1 + Math.Exp(-s));
                    foreach (var c in x.C) { bool stala = Start.TryGetValue(c.Key, out var p); w.TryGetValue(c.Key, out var v); v += (stala ? 0.01 : 0.15) * blad * c.Value; w[c.Key] = stala ? Math.Max(p - 1, Math.Min(p + 1, v)) : Math.Max(-3, Math.Min(3, v)); }
                }
            wagi = w;
        }

        static Dictionary<string, double> Cechy(string dir, string gra, bool znana, ICollection<string> zapisy)
        {
            var c = new Dictionary<string, double> { ["stala"] = 1 }; string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), d = dir.TrimEnd('\\'); var czesci = (FileX.PathEqualsOrUnder(d, up) ? d.Substring(up.Length) : d.Substring(Math.Min(3, d.Length))).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            int ile = 0, kod = 0; var ext = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); bool zapis = false, nazwy = Nazwa.IsMatch(Path.GetFileName(d)), silnik = false;
            try
            {
                foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
                {
                    var e = Path.GetExtension(f).ToLowerInvariant(); var n = Path.GetFileName(f); ext.TryGetValue(e, out var x); ext[e] = x + 1; if (PlikiProgramow.Contains(e)) kod++; if (!zapis) zapis = zapisy.Contains(e); if (!nazwy) nazwy = Nazwa.IsMatch(n) || Nazwa.IsMatch(Path.GetFileName(Path.GetDirectoryName(f)));
                    if (!silnik) silnik = n.Equals("Player.log", StringComparison.OrdinalIgnoreCase) || n.Equals("output_log.txt", StringComparison.OrdinalIgnoreCase) || n.Equals("GameUserSettings.ini", StringComparison.OrdinalIgnoreCase) || f.IndexOf(@"\Saved\SaveGames\", StringComparison.OrdinalIgnoreCase) > 0; if (++ile >= DuzoPlikow) break;
                }
            }
            catch (Exception) { }
            if (zapis) c["zapisy"] = 1; if (nazwy) c["nazwy"] = 1; if (silnik) c["silnik"] = 1; if (znana) c["znana"] = 1; if (Regex.IsMatch(gra, "^(Steam|Xbox|3DM) - ")) c["sklep"] = 1;
            if (czesci.Any(x => x.Equals("Saved Games", StringComparison.OrdinalIgnoreCase) || x.Equals("My Games", StringComparison.OrdinalIgnoreCase))) c["miejsce"] = 1; else if (czesci.Any(x => x.Equals("LocalLow", StringComparison.OrdinalIgnoreCase))) c["unity"] = 1;
            if (czesci.Any(Programy.Contains)) c["program"] = 1; if (kod >= 5) c["kod"] = Math.Min(1, 1.5 * kod / ile); if (ile > 300) c["duzo"] = Math.Min(1, Math.Log10(ile / 300.0));
            foreach (var x in czesci.Reverse().Take(3).SelectMany(x => Regex.Split(x.ToLowerInvariant(), @"[^\p{L}]+")).Where(x => x.Length >= 4 && !Zwykle.Contains(x)).Distinct()) c["s:" + x] = 1;
            foreach (var x in ext.Where(x => x.Key.Length > 1 && x.Key.Length < 12 && x.Value * 10 >= ile).OrderByDescending(x => x.Value).Take(4)) c["r:" + x.Key.ToLowerInvariant()] = 0.5;
            return c;
        }
    }
}
