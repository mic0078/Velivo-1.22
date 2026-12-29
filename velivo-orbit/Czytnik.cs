using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace VelivoOrbit
{
    // jedna rzecz w kręgach: program, plik albo folder użytkownika
    sealed class Rzecz
    {
        internal string Id, Nazwa, Otworz, Cel = "", Arg = "", Aumid, Dom = "", IkonaZ, Surowa, Automat;   // Surowa - nazwa skrótu albo pliku, gdy Nazwa to tytuł gry; null = ta sama; Automat - nazwa sprzed własnej, wpisanej przez użytkownika
          // Id - stałe między uruchomieniami (układ); Otworz - to, co uruchamia Windows; Cel - plik programu; Dom - miejsce rozpoznane samo; IkonaZ - plik z ikoną, gdy Otworz to adres sklepu
        internal bool Program, Folder, Pulpit, Pasek, Niedostepny, GraSieci;   // Niedostepny - program na odłączonym dysku; GraSieci - gra ze sklepu leży na innym komputerze (adres sklepu tego nie mówi)
        internal bool Siec => GraSieci || Rozpoznanie.WSieci(Rozpoznanie.Sciezka(Cel) ? Cel : Otworz);   // plik, folder, program albo dysk z innego komputera
        internal int Ile; internal DateTime Ostatnio, Dodano;
        internal System.Windows.Media.ImageSource Ikona;
        internal List<string> Scalone;   // identyfikatory tych samych programów z innych miejsc
        internal bool Argumenty() => !string.IsNullOrWhiteSpace(Arg);
    }

    // 🔎 czyta to, co TEN użytkownik ma w Windows: pulpit (własny i wspólny), wszystkie programy z menu Start i sklepu, przypięte na pasku.
    // Tylko odczyt. Każde źródło osobno: brak dostępu do jednego nie zatrzymuje reszty (Bledy - nazwy źródeł, których nie dało się przeczytać).
    sealed class Czytnik
    {
        static string F(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        internal string[] Pulpity = { F(Environment.SpecialFolder.DesktopDirectory), F(Environment.SpecialFolder.CommonDesktopDirectory) };
        internal string[] MenuStart = { F(Environment.SpecialFolder.StartMenu), F(Environment.SpecialFolder.CommonStartMenu) };
        internal string PasekZadan = Path.Combine(F(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        internal readonly List<string> Bledy = new List<string>();

        internal KeyValuePair<string, string>[] FolderySkrotow = new KeyValuePair<string, string>[0];   // folder -> planeta
        internal KeyValuePair<string, string>[] Wlasne = new KeyValuePair<string, string>[0];
        internal Rzecz Wlasna(string s, string nazwa) { var r = s.Length <= 3 ? new Rzecz { Id = s.ToLowerInvariant(), Otworz = s, Folder = true } : ZPliku(s, true); if (r == null) return null; r.Pulpit = false; r.Nazwa = nazwa; r.Dom = "skroty"; return r; }

        internal List<Rzecz> Czytaj()
        {
            var l = new List<Rzecz>(); var gry = new List<GryZeSklepow.Gra>(); Proba(null, () => gry = GryZeSklepow.Wczytaj());
            Proba(Tr("pulpit"), () => { foreach (var p in Pulpity.Distinct(StringComparer.OrdinalIgnoreCase)) if (Directory.Exists(p)) foreach (var s in Directory.EnumerateFileSystemEntries(p)) Proba(null, () => Dodaj(l, ZPliku(s, true))); });
            // foldery ze skrótami przed własnymi: planeta wskazana dla folderu wygrywa z rozpoznawaniem
            foreach (var fo in FolderySkrotow) Proba(null, () => { foreach (var s in SkrotyZFolderu.Pliki(fo.Key)) Proba(null, () => { var r = ZPliku(s, false); if (r == null || !r.Program || Zbedny(r.Nazwa)) return; r.Dom = fo.Value; Dodaj(l, r); }); });
            // własne skróty użytkownika; na odłączonym dysku znikają i wracają razem z nim
            foreach (var w in Wlasne) Proba(null, () => { if (!File.Exists(w.Key) && !Directory.Exists(w.Key)) return; var r = Wlasna(w.Key, w.Value); if (r != null && !l.Any(x => x.Id == r.Id)) l.Add(r); });   // zawsze osobne koło: użytkownik wskazał właśnie ten plik
            Proba(null, () => Systemowe(l));
            int przed = l.Count;
            Proba(null, () => Programy(l));
            if (l.Count == przed) Proba(Tr("menu Start"), () => { foreach (var p in MenuStart.Distinct(StringComparer.OrdinalIgnoreCase)) foreach (var s in Skroty(p)) Proba(null, () => Dodaj(l, ZPliku(s, false))); });   // starsze Windows bez listy aplikacji
            Proba(null, () => { if (Directory.Exists(PasekZadan)) foreach (var s in Directory.GetFiles(PasekZadan, "*.lnk")) { var r = ZPliku(s, false); if (r == null) continue; r = Dodaj(l, r); if (r != null) r.Pasek = true; } });
            Proba(null, () => l.AddRange(BazaProgramow.Uzupelnij(l)));
            // gry z list sklepów na końcu: to, co już jest ze skrótu, z Windows albo z bazy, zostaje sobą, a dochodzą tylko brakujące
            Proba(null, () =>
            {
                foreach (var g in gry)
                {
                    var te = l.Where(x => x.Program && GryZeSklepow.TaSama(x.Nazwa, x.Cel, x.Arg, g)).ToList(); foreach (var x in te) { if (x.Dom == "") x.Dom = "gry"; if (Zniknal(x.Cel)) { x.Otworz = g.Otworz; x.Cel = g.Cel; x.Arg = ""; } if (x.IkonaZ == null && (x.Otworz.Contains("://") || IkonaGry.Biala(x.Otworz))) x.IkonaZ = GryZeSklepow.Obraz(g); } if (te.Count > 0) continue;
                    var r = GryZeSklepow.NaRzecz(g); BazaProgramow.Przejmij(r, g); l.Add(r);
                }
            });
            // skrót, który został po odinstalowanym programie, nie jest programem (właściciel 2026-12-28: ASYLUM); samego pliku skrótu Orbit nie rusza
            Znikniete.Clear(); Proba(null, () => l.RemoveAll(r => { if (!r.Program || r.Niedostepny) return false; if (GryZeSklepow.Stan(r.Otworz + " " + r.Cel + " " + r.Arg) == false) return true; if (!Zniknal(r.Cel)) return false; Znikniete.Add(r.Cel); return true; })); foreach (var r in l) r.GraSieci = r.Program && GryZeSklepow.NaInnym(r);
            Proba(null, () => Uzycie(l));
            var rozp = new Rozpoznanie(); foreach (var r in l) if (r.Dom == "") r.Dom = rozp.Miejsce(r);
            Proba(null, () => BazaProgramow.Zapamietaj(l, FolderySkrotow.Select(x => x.Key).ToList())); Proba(null, () => NazwyGier.Wygladz(l));
            return l;
        }

        // zawartość folderu (własny wątek - dysk sieciowy może nie odpowiadać); foldery pierwsze układa okno
        internal static volatile bool Ukryte; bool zUkrytymi;   // ukryte i systemowe widać tylko w otwartych folderach i w zarządcy, nigdy na planetach
        internal List<Rzecz> Folder(string f)
        {
            zUkrytymi = Ukryte;
            var l = new List<Rzecz>(); foreach (var s in Directory.EnumerateFileSystemEntries(f).Take(3000)) Proba(null, () => { var r = ZPliku(s, true); if (r != null) { r.Pulpit = false; r.Dom = "pliki"; l.Add(r); } }); return l;
        }
        internal static List<Rzecz> Dyski()
        {
            var l = new List<Rzecz>();
            foreach (var d in DriveInfo.GetDrives())
            {
                var n = d.Name.TrimEnd('\\'); if (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Ram || d.DriveType == DriveType.Removable) try { n += (d.VolumeLabel == "" ? "" : " " + d.VolumeLabel) + "\n" + (d.AvailableFreeSpace / 1073741824.0).ToString("0") + " GB " + Tr("wolne"); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
                l.Add(new Rzecz { Id = d.Name.ToLowerInvariant(), Nazwa = n, Otworz = d.Name, Folder = true, Dom = "komputer" });
            }
            return l;
        }

        // skąd wziąć własny dźwięk albo tło: foldery, które zna każdy, i dyski
        internal static List<Rzecz> SkadWziac(bool obrazy, bool filmy = false)
        {
            var l = new List<Rzecz>(); foreach (var (n, f) in new[] { obrazy ? ("Zdjęcia", F(Environment.SpecialFolder.MyPictures)) : ("Muzyka", F(Environment.SpecialFolder.MyMusic)), ("Filmy", F(Environment.SpecialFolder.MyVideos)), ("Pulpit", F(Environment.SpecialFolder.DesktopDirectory)), ("Pobrane", Path.Combine(F(Environment.SpecialFolder.UserProfile), "Downloads")), ("Dokumenty", F(Environment.SpecialFolder.MyDocuments)) })
                if (Directory.Exists(f) && (n != "Filmy" || filmy)) l.Add(new Rzecz { Id = "skad:" + n, Nazwa = Tr(n), Otworz = f, Folder = true, Dom = "pliki" });
            return l.Concat(Dyski()).ToList();
        }

        void Proba(string co, Action a)
        {
            try { a(); } catch (Exception ex) { Dziennik.Blad(ex, co); if (co != null && !Bledy.Contains(co)) Bledy.Add(co); }
        }

        static IEnumerable<string> Skroty(string f)
        {
            if (!Directory.Exists(f)) yield break;
            string[] pl = { }, fo = { };
            try { pl = Directory.GetFiles(f, "*.lnk"); fo = Directory.GetDirectories(f); } catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException) { }
            foreach (var p in pl) yield return p;
            foreach (var d in fo) foreach (var p in Skroty(d)) yield return p;
        }

        // ten sam program z kilku miejsc (pulpit, menu Start, pasek) - jedno koło; zostaje pierwszy, więc skrót z pulpitu użytkownika razem z jego ustawieniami
        static Rzecz Dodaj(List<Rzecz> l, Rzecz r)
        {
            if (r == null) return null;
            var j = l.FirstOrDefault(x => x.Id == r.Id) ?? (r.Program ? l.FirstOrDefault(x => x.Program && (Klucz(x.Nazwa) == Klucz(r.Nazwa) || r.Cel != "" && !Wspolny(r.Cel) && x.Cel.Equals(r.Cel, StringComparison.OrdinalIgnoreCase) && !x.Argumenty() && !r.Argumenty())) : null);
            if (j == null) { l.Add(r); return r; }
            if (j.Id != r.Id) (j.Scalone = j.Scalone ?? new List<string>()).Add(r.Id); j.Pulpit |= r.Pulpit; j.Pasek |= r.Pasek; if (j.Program && r.Program && j.Cel != r.Cel && Zniknal(j.Cel) && !Zniknal(r.Cel)) { j.Otworz = r.Otworz; j.Cel = r.Cel; j.Arg = r.Arg; }   // stary skrót obok aktualnego
            if (j.Cel == "") j.Cel = r.Cel; if (j.Aumid == null) j.Aumid = r.Aumid; if (j.Dom == "") j.Dom = r.Dom; return j;
        }
        internal static string Klucz(string n) => new string(n.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        // jeden plik uruchamia różne rzeczy - sama ta sama ścieżka nic nie znaczy
        internal static bool Wspolny(string cel) { var n = Path.GetFileName(cel).ToLowerInvariant(); return n == "explorer.exe" || n == "cmd.exe" || n == "rundll32.exe" || n == "mmc.exe" || n == "control.exe" || n == "msiexec.exe" || n == "javaw.exe" || n == "powershell.exe" || n == "pwsh.exe" || n == "wscript.exe" || n == "update.exe"; }

        // skróty dokładane przez instalatory; całe słowa - „Revo Uninstaller” to program
        static readonly System.Text.RegularExpressions.Regex _nieProgram = new System.Text.RegularExpressions.Regex(@"\b(uninstall|odinstaluj|deinstalacja|deinstaluj|usuń program|readme|read me|czytaj to|release notes|changelog|license agreement|licencja|website|strona www|strona internetowa)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        internal static bool Zbedny(string nazwa) => _nieProgram.IsMatch(nazwa) || nazwa.StartsWith("Usuń ", StringComparison.CurrentCultureIgnoreCase) || nazwa.StartsWith("Remove ", StringComparison.OrdinalIgnoreCase);   // „Usuń Robbo” to odinstalowanie, nie gra

        Rzecz ZPliku(string s, bool pulpit)
        {
            var at = File.GetAttributes(s); if (!zUkrytymi && (at & (FileAttributes.Hidden | FileAttributes.System)) != 0) return null;
            var r = new Rzecz { Id = s.ToLowerInvariant(), Otworz = s, Pulpit = pulpit, Nazwa = Path.GetFileNameWithoutExtension(s), Folder = (at & FileAttributes.Directory) != 0 };
            r.Dodano = File.GetCreationTime(s); r.Ostatnio = File.GetLastWriteTime(s);
            if (r.Folder) { r.Nazwa = Path.GetFileName(s); return r; }
            var roz = Path.GetExtension(s).ToLowerInvariant();
            if (roz == ".url") { r.Cel = File.ReadAllLines(s).Where(w => w.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)).Select(w => w.Substring(4).Trim()).FirstOrDefault() ?? ""; r.Program = !r.Cel.StartsWith("http", StringComparison.OrdinalIgnoreCase); return r; }
            if (roz == ".exe" || roz == ".appref-ms") { r.Program = true; r.Cel = s; return r; }
            if (roz != ".lnk") { r.Nazwa = Path.GetFileName(s); return r; }
            var (cel, arg) = Powloka.Skrot(s);
            r.Cel = cel; r.Arg = arg;
            var rc = RozszerzenieCelu(cel);
            // skrót bez zwykłego celu (programy ze sklepu, instalowane przez MSI) też jest programem; brak rozszerzenia = folder
            r.Program = cel == "" || rc == ".exe" || rc == ".msc" || rc == ".bat" || rc == ".cmd" || rc == ".com" || rc == ".jar" || rc == ".appref-ms"; r.Folder = !r.Program && rc == "";
            if (!pulpit && (!r.Program || Zbedny(r.Nazwa))) return null;   // z menu Start tylko programy; na pulpicie użytkownika wszystko, co położył
            return r;
        }
        // pliku programu na pewno nie ma: dysk jest podłączony, a folder, w którym by leżał, da się przeczytać (do cudzych i sklepowych Windows nie wpuszcza i mówi, że pliku nie ma)
        internal readonly List<string> Znikniete = new List<string>();
        internal static Func<string, bool> Zniknal = p =>
        {
            if (!File_(p) || !Rozpoznanie.Lokalny(p) || File.Exists(p) || Directory.Exists(p)) return false; try { var k = Path.GetPathRoot(p); if (!BazaProgramow.JestDysk(k)) return false; for (var f = Path.GetDirectoryName(p); f != null; f = Path.GetDirectoryName(f)) if (Directory.Exists(f)) { foreach (var _ in Directory.EnumerateFileSystemEntries(f)) break; return true; } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { } return false;
        };
        static string RozszerzenieCelu(string cel) { try { return Path.GetExtension(cel).ToLowerInvariant(); } catch (ArgumentException) { return ""; } }

        // wszystkie aplikacje tak, jak zna je menu Start: zwykłe programy i programy ze sklepu, dla tego konta
        internal static Func<List<(string n, string id, string cel)>> Aplikacje = Powloka.Aplikacje;   // w próbach podstawiane
        void Programy(List<Rzecz> l)
        {
            foreach (var (n, id, c) in Aplikacje())
            {
                if (Zbedny(n) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                var cel = c != "" ? c : Foldery.Rozwin(id);
                var rc = RozszerzenieCelu(cel); if (File_(cel) && rc != ".exe" && rc != ".msc" && rc != ".bat" && rc != ".cmd" && rc != ".appref-ms" && rc != ".com" && rc != ".jar") continue;   // instrukcje i strony dodane przez instalatory
                Dodaj(l, new Rzecz { Id = "app:" + id.ToLowerInvariant(), Nazwa = n, Otworz = @"shell:AppsFolder\" + id, Aumid = id, Cel = File_(cel) || id.Contains("://") ? cel : "", Program = true });
            }
        }
        static bool File_(string s) => s.Length > 3 && s[1] == ':' && s[2] == '\\';

        // Ten komputer, Kosz, ustawienia - zawsze w kręgu Komputer; na pulpicie tylko te, które użytkownik ma na pulpicie Windows
        void Systemowe(List<Rzecz> l)
        {
            bool Widoczny(string g, bool domyslnie)
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel")) return k?.GetValue(g) is int v ? v == 0 : domyslnie;
            }
            void D(string id, string n, string o, bool p) => l.Add(new Rzecz { Id = id, Nazwa = n, Otworz = o, Folder = true, Pulpit = p, Dom = "komputer" });
            D("sys:komputer", Tr("Ten komputer"), "shell:MyComputerFolder", Widoczny("{20D04FE0-3AEA-1069-A2D8-08002B30309D}", false));
            D("sys:kosz", Tr("Kosz"), "shell:RecycleBinFolder", Widoczny("{645FF040-5081-101B-9F08-00AA002F954E}", true));
            D("sys:ustawienia", Tr("Ustawienia Windows"), "ms-settings:", false);
            D("sys:wylacz", Tr("Wyłączanie"), "", false);
        }

        // ile razy i kiedy ostatnio uruchamiany - własny licznik Windows tego użytkownika (ten sam, z którego korzysta menu Start)
        static void Uzycie(List<Rzecz> l)
        {
            var d = new Dictionary<string, (int n, DateTime t)>(StringComparer.OrdinalIgnoreCase);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist"))
                foreach (var g in k?.GetSubKeyNames() ?? new string[0])
                    using (var c = k.OpenSubKey(g + @"\Count"))
                        foreach (var v in c?.GetValueNames() ?? new string[0])
                        {
                            if (!(c.GetValue(v) is byte[] b) || b.Length < 68) continue;
                            var s = Foldery.Rozwin(Rot13(v)); long t = BitConverter.ToInt64(b, 60); var kiedy = DateTime.MinValue; try { if (t > 0) kiedy = DateTime.FromFileTime(t); } catch (ArgumentOutOfRangeException) { }
                            d.TryGetValue(s, out var o); d[s] = (o.n + Math.Max(0, BitConverter.ToInt32(b, 4)), kiedy > o.t ? kiedy : o.t);
                        }
            foreach (var r in l.Where(r => r.Program))
            {
                r.Ostatnio = DateTime.MinValue;
                foreach (var s in new[] { r.Otworz, r.Cel, r.Aumid }.Where(s => !string.IsNullOrEmpty(s) && !Wspolny(s.IndexOfAny(Path.GetInvalidPathChars()) < 0 ? s : "x")).Select(Foldery.Rozwin).Distinct(StringComparer.OrdinalIgnoreCase))
                    if (d.TryGetValue(s, out var u)) { r.Ile = Math.Max(r.Ile, u.n); if (u.t > r.Ostatnio) r.Ostatnio = u.t; }
            }
            Uzywane.Dopisz(l); GryZeSklepow.DopiszGrane(l);
        }
        internal static string Rot13(string s) => new string(s.Select(c => c >= 'a' && c <= 'z' ? (char)((c - 'a' + 13) % 26 + 'a') : c >= 'A' && c <= 'Z' ? (char)((c - 'A' + 13) % 26 + 'A') : c).ToArray());
    }

    // Windows zapisuje część ścieżek jako {identyfikator folderu}\reszta
    static class Foldery
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint fl, IntPtr token, out IntPtr p);
        static readonly Dictionary<string, string> _znane = new Dictionary<string, string>();
        internal static string Rozwin(string s)
        {
            if (string.IsNullOrEmpty(s) || s[0] != '{') return s ?? "";
            int k = s.IndexOf('}'); if (k < 0 || !Guid.TryParse(s.Substring(0, k + 1), out var g)) return s;
            var kl = s.Substring(0, k + 1).ToUpperInvariant();
            lock (_znane)
            {
                if (!_znane.TryGetValue(kl, out var f)) { f = null; if (SHGetKnownFolderPath(g, 0, IntPtr.Zero, out var p) == 0) f = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); _znane[kl] = f; }
                return f == null ? s : f + s.Substring(k + 1);
            }
        }
    }

    // 🧭 do którego kręgu należy rzecz. Najpierw to, co Windows wie na pewno (czym otwiera strony i filmy, skąd są gry), potem opis programu; niepewne zostaje bez miejsca - jest tylko w Programach
    sealed class Rozpoznanie
    {
        readonly Dictionary<string, string> _zarejestrowane = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // nazwa zarejestrowana w Windows -> miejsce
        internal Rozpoznanie() { foreach (var h in new[] { Registry.LocalMachine, Registry.CurrentUser }) try { Zarejestrowane(h); } catch (Exception ex) { Dziennik.Blad(ex, "RegisteredApplications"); } }

        void Zarejestrowane(RegistryKey h)
        {
            using (var k = h.OpenSubKey(@"SOFTWARE\RegisteredApplications"))
                foreach (var n in k?.GetValueNames() ?? new string[0])
                    using (var c = k.GetValue(n) is string s && s != "" ? h.OpenSubKey(s) : null)
                    {
                        if (c == null) continue;
                        string m = ""; using (var u = c.OpenSubKey("URLAssociations")) { var w = u?.GetValueNames() ?? new string[0]; if (w.Contains("https", StringComparer.OrdinalIgnoreCase)) m = "internet"; else if (w.Contains("mailto", StringComparer.OrdinalIgnoreCase)) m = "rozmowy"; }
                        if (m == "") using (var p = c.OpenSubKey("FileAssociations")) { var w = (p?.GetValueNames() ?? new string[0]).Select(x => x.ToLowerInvariant()).ToArray(); if (w.Any(x => Plik("a" + x) == "kino")) m = "kino"; else if (w.Any(x => Plik("a" + x) == "muzyka")) m = "muzyka"; }
                        if (m == "") continue;
                        _zarejestrowane[n] = m; if (c.GetValue("ApplicationName") is string an && an != "" && an[0] != '@') _zarejestrowane[an] = m;
                    }
        }

        static readonly string[] _gry = { @"\steamapps\common\", @"\epic games\", @"\gog galaxy\games\", @"\gog games\", @"\xboxgames\", @"\riot games\", @"\ubisoft game launcher\games\", @"\ea games\", @"\rockstar games\", @"\battle.net\games\" };
        static readonly string[] _adresyGier = { "steam:", "com.epicgames.launcher:", "goggalaxy:", "uplay:", "origin:", "ea:", "battlenet:" };
        // słowa w nazwie i opisie programu; dłuższe niż 5 liter - także jako początek słowa, krótkie i ze znakiem $ tylko całe („Word” to nie „Wordament”). Kolejność = pierwszeństwo
        static readonly (string m, string s)[] _slowa =
        {
            ("komputer", "revo|revoupport|uninstaller|crystaldisk|diskgenius|aomei|wiztree|treesize|partition|cpu-z|gpu-z|hwinfo|hwmonitor|ccleaner|powershell|terminal|wiersz polecenia|command prompt|windows tools|narzędzia windows|task manager|menedżer zadań|control panel|panel sterowania|ustawienia|settings|backup|kopia zapasowa|macrium|imdisk|aim toolkit|ram disk|dysk ram|dysku ram|plik obrazu|driver|sterownik|virtualbox|vmware|keepass|bitwarden|password|menedżer haseł|sejf|antivirus|antywirus|defender|malwarebytes|windows security|zabezpieczenia windows|microsoft store|sklep microsoft|naprawa|diagnost|officejet|printer|drukar|zegar|clock|velivo monitor|velivo procesor|velivo centrum|velivo klawiatura|velivo kursory|velivo glucose|velivo orbit|napraw velivo|odinstaluj velivo"),
            ("gry", "steam|epic games|gog galaxy|ubisoft|battle.net|riot client|ea app|xbox|minecraft|roblox|game|games|gry|gaming|geforce|nvidia app|retroarch|playnite|emulator|solitaire|pasjans|chess|szachy"),
            ("muzyka", "audacity|cubase|ableton|fl studio|reaper|studio one|pro tools|bitwig|cakewalk|nuendo|wavelab|dorico|steinberg|musescore|guitar|kontakt|native instruments|native access|v collection|arturia|izotope|fabfilter|toontrack|presonus|focusrite|melodyne|traktor|serato|rekordbox|waves|vst|asio|midi|synth|equalizer|korektor|spotify|tidal|deezer|itunes|music|muzyka|muzyczn|audio|audiobook|sound|dźwięk|nagrywa|rejestrator głosu|velivo sonic|foobar|winamp|aimp"),
            ("kino", "vlc|jellyfin|plex|kodi|netflix|disney|hbo|max|movie|film|filmy|video|wideo|media player|odtwarzacz|telewiz|handbrake|bandicam|obs studio|davinci|premiere|vegas|shotcut|kdenlive|capcut|clipchamp|mpc-hc|potplayer|zdjęcia|photos$|aparat|camera"),
            ("rozmowy", "komunikator|messenger|whatsapp|discord|telegram|signal|skype|teams|zoom|slack|viber|mail|poczta|outlook|thunderbird|chat|czat|asystent"),
            ("internet", "chrome|firefox|edge|opera|brave|vivaldi|browser|przeglądarka|github|torrent|qbittorrent|bittorrent|utorrent|filezilla|winscp|putty|teamviewer|anydesk|rustdesk|vpn|openvpn|protonvpn|nordvpn|wireguard|tailscale|ip scanner|firewall|zapora|velivo privacy"),
            ("praca", "word|wordpad|excel|powerpoint|onenote|microsoft access|publisher|openoffice|libreoffice|microsoft 365|office|writer|calc|pdf|sumatra|foxit|acrobat|notepad|notatnik|visual studio|vs code|inno setup|compiler|rider|pycharm|intellij|android studio|eclipse|photoshop|lightroom|illustrator|gimp|inkscape|krita|blender|autocad|canva|figma|paint|kalkulator|calculator|kalendarz|calendar"),
            ("pliki", "eksplorator plików|file explorer|total commander|double commander|7-zip|winrar|fastcopy|onedrive|google drive|dysk google|dropbox|nextcloud|velivo schowek|velivo echo sync|velivo kopia|freefilesync|everything")
        };

        internal static string Plik(string nazwa)
        {
            string r; try { r = Path.GetExtension(nazwa).ToLowerInvariant(); } catch (ArgumentException) { return "pliki"; }
            switch (r)
            {
                case ".mp3": case ".wav": case ".flac": case ".ogg": case ".m4a": case ".aac": case ".wma": case ".aif": case ".aiff": case ".mid": case ".midi": case ".cpr": case ".als": case ".flp": case ".rpp": case ".ptx": case ".aup3": case ".song": case ".mscz": return "muzyka";
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv": case ".webm": case ".m2ts": case ".mpg": case ".mpeg": case ".m3u8": return "kino";
                case ".url": return "internet";
                default: return "pliki";
            }
        }

        internal string Miejsce(Rzecz r)
        {
            if (!r.Program) return r.Folder ? "pliki" : Plik(r.Cel.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? "a.url" : r.Cel != "" ? r.Cel : r.Otworz);
            var cel = r.Cel.ToLowerInvariant();
            if (_adresyGier.Any(a => cel.StartsWith(a, StringComparison.Ordinal)) || _gry.Any(cel.Contains) && !cel.Contains("launcher")) return "gry";
            if (GryZeSklepow.ToGra(r)) return "gry";
            foreach (var z in _zarejestrowane) if (r.Nazwa.Equals(z.Key, StringComparison.OrdinalIgnoreCase)) return z.Value;
            var m = Slowa(r.Nazwa); if (m != "") return m;
            if (cel.Length > 3 && cel[1] == ':' && cel.EndsWith(".exe", StringComparison.Ordinal) && Lokalny(cel))
                try { var v = FileVersionInfo.GetVersionInfo(r.Cel); m = Slowa(v.FileDescription); if (m == "") m = Slowa(v.ProductName); if (m != "") return m; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { }
            return cel.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\", StringComparison.Ordinal) ? "komputer" : "";
        }
        internal static string Slowa(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return ""; t = " " + t.ToLowerInvariant();
            foreach (var g in _slowa) foreach (var x in g.s.Split('|')) { bool cale = x.Length <= 5 || x[x.Length - 1] == '$'; var s = x.TrimEnd('$'); for (int i = t.IndexOf(s, StringComparison.Ordinal); i >= 0; i = t.IndexOf(s, i + 1, StringComparison.Ordinal)) if (!char.IsLetterOrDigit(t[i - 1]) && (!cale || i + s.Length == t.Length || !char.IsLetter(t[i + s.Length]))) return g.m; }
            return "";
        }
        internal static bool Sciezka(string s) => s.Length > 2 && (s[1] == ':' && s[2] == '\\' || s.StartsWith(@"\\", StringComparison.Ordinal));
        // leży na innym komputerze: dysk sieciowy albo adres \\komputer\folder. Własny komputer podany adresem i Linux w Windows (wsl) to nie sieć
        static readonly HashSet<string> _ja = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "localhost", "127.0.0.1", "wsl$", "wsl.localhost", Environment.MachineName };
        internal static bool WSieci(string s) => Sciezka(s) && (s[1] == ':' ? !Lokalny(s) : DymekPliku.Maszyna(s).host is string h && !_ja.Contains(h));
        // dysk sieciowy może być wyłączony - nie pytamy go o nic, żeby nie czekać
        static readonly Dictionary<char, bool> _dyski = new Dictionary<char, bool>();
        internal static bool Lokalny(string s)
        {
            if (s.Length < 3 || s[1] != ':') return false; char d = char.ToUpperInvariant(s[0]);
            lock (_dyski) { if (!_dyski.TryGetValue(d, out var v)) { var t = new DriveInfo(d.ToString()).DriveType; v = t != DriveType.Network; if (t != DriveType.NoRootDirectory && t != DriveType.Unknown) _dyski[d] = v; } return v; }
        }
    }

    // ⏱ gdy okno Orbita stoi dłużej niż 2 sekundy, dziennik zapisuje, ile to trwało i co było robione - bez tego po „zamknij albo zaczekaj” nie ma śladu (2026-12-27)
    static class Zastoj
    {
        static volatile string krok = ""; static volatile bool czeka; static System.Threading.Timer zegar; static int od, probki; internal static int Najdluzszy; static System.Threading.Thread okno;
        internal static void Krok(string co) { krok = co; Slad(co); }
        // ostatnie kroki z czasem: kto wychodził na wierzch i co wtedy robił Orbit. Tylko w pamięci, do dziennika idą przy zatrzymaniu albo „mruganiu” (właściciel 2026-12-28: zaznaczony tekst w przeglądarce zaczął szybko mrugać i Orbit przestał odpowiadać)
        static readonly Queue<(int kiedy, string co)> _slady = new Queue<(int, string)>(); static readonly Queue<int> _wierzch = new Queue<int>(); static int zgloszone = Environment.TickCount - 60000;
        internal static void Slad(string co) { lock (_slady) { _slady.Enqueue((Environment.TickCount, co)); while (_slady.Count > 40) _slady.Dequeue(); } }
        static string Slady() { int t = Environment.TickCount; lock (_slady) return string.Join(Environment.NewLine, _slady.Select(x => "   -" + unchecked(t - x.kiedy) + " ms " + x.co)); }
        // człowiek nie przełącza okien 14 razy w trzy sekundy; robią to dwa programy, które odbierają sobie klawiaturę
        internal static void NaWierzchu(string co)
        {
            int t = Environment.TickCount; Slad("na wierzchu: " + co); _wierzch.Enqueue(t); while (unchecked(t - _wierzch.Peek()) > 3000) _wierzch.Dequeue(); if (_wierzch.Count < 14 || unchecked(t - zgloszone) < 60000) return; zgloszone = t; Dziennik.Uwaga("okna mrugają, ostatnie kroki:" + Environment.NewLine + Slady());
        }
        internal static void Pilnuj(System.Windows.Threading.Dispatcher d)
        {
            okno = d.Thread; zegar = new System.Threading.Timer(_ =>
            {
                if (d.HasShutdownStarted) return; if (czeka) { int stoi = unchecked(Environment.TickCount - od); if (probki < 2 && stoi > (probki == 0 ? 2000 : 4000)) { probki++; Dziennik.Uwaga("okno stoi od " + stoi / 100 / 10.0 + " s, ostatnio: " + krok + Environment.NewLine + Gdzie() + (probki == 1 ? Environment.NewLine + Slady() : "")); } return; }
                probki = 0; czeka = true; od = Environment.TickCount; d.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, new Action(() => { int ile = unchecked(Environment.TickCount - od); czeka = false; if (ile > Najdluzszy) Najdluzszy = ile; if (ile > 2000) Dziennik.Uwaga("okno stało " + ile / 100 / 10.0 + " s, ostatnio: " + krok); }));
            }, null, 1000, 1000);
        }
        // w którym miejscu programu stoi okno. Windows zamyka stojący program bez śladu, więc zapis powstaje, zanim to zrobi. Wątek okna jest na tę chwilę wstrzymany; gdyby odczyt się zaciął, drugi wątek wznawia go po pół sekundy
#pragma warning disable 612, 618
        static string Gdzie()
        {
            using (var koniec = new System.Threading.ManualResetEvent(false)) using (var gotowy = new System.Threading.ManualResetEvent(false)) using (var po = new System.Threading.ManualResetEvent(false))
            {
                void Wznow() { try { okno.Resume(); } catch (System.Threading.ThreadStateException) { } }
                var ratunek = new System.Threading.Thread(() => { gotowy.Set(); if (!koniec.WaitOne(500)) Wznow(); po.Set(); }) { IsBackground = true, Name = "Velivo-zastoj" }; ratunek.Start(); gotowy.WaitOne();
                StackTrace s = null; try { okno.Suspend(); try { s = new StackTrace(okno, false); } finally { koniec.Set(); po.WaitOne(1000); Wznow(); } } catch (Exception ex) { koniec.Set(); po.WaitOne(1000); return ex.GetType().Name; }
                return s == null ? "" : string.Join(Environment.NewLine, (s.GetFrames() ?? new StackFrame[0]).Take(30).Select(f => f.GetMethod()).Where(m => m != null).Select(m => "   " + m.DeclaringType?.FullName + "." + m.Name));
            }
        }
#pragma warning restore 612, 618
    }

    static class Dziennik
    {
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Velivo\Orbit");
        static readonly object _kl = new object();
        internal static void Blad(Exception ex, string gdzie = null) => Uwaga((gdzie == null ? "" : gdzie + ": ") + ex);
        // zegar, który ma działać cały czas: po wyjątku w środku Windows już by go nie ruszył (2026-12-23: przez jeden zły skrót znikły oprawa i listwa); ten sam błąd zapisany raz
        static readonly HashSet<string> _bylo = new HashSet<string>();
        internal static EventHandler Pewnie(Action a) => (s, e) => { try { a(); } catch (Exception ex) { lock (_kl) if (_bylo.Count > 200 || !_bylo.Add(ex.GetType().Name + ex.Message)) return; Blad(ex, "zegar"); } };
        internal static void Uwaga(string t)
        {
            lock (_kl) try { Directory.CreateDirectory(Folder); var f = Path.Combine(Folder, "dziennik.log"); if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + Environment.NewLine, Encoding.UTF8); } catch (Exception) { }
        }
    }
}
