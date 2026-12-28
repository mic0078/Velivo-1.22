using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace VelivoOrbit
{
    // 🏷 gra podpisana nazwą swojego pliku („APlagueTaleRequiem_x64”) dostaje prawdziwy tytuł (właściciel 2026-12-28: „zrób obie”). Tytuł bierze się tylko z tego, co leży na dysku: z folderu gry, a potem z opisu programu.
    // Skrót nazwany po ludzku (ze spacją) zostaje. Zmienia się sam napis: pliki, identyfikatory i rozpoznawanie, że to ta sama gra, idą dalej po dawnej nazwie (Rzecz.Surowa)
    static class NazwyGier
    {
        static readonly Regex _dopisek = new Regex(@"(?:[_\-. ]+(?:x64|x86|win(?:32|64)?|(?:32|64)bit|shipping|steam|gog|epic|egs|retail|final|release|dx(?:9|1[0-2])|d3d\d*|vulkan|vk|ue[45]|exe)|(?<=[a-z])(?:x64|x86|Win64|UE[45]))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex _posredni = new Regex(@"^(bin(aries|32|64)?|win(32|64|dows.*|gdk)?|x64|x86|(32|64)bit|release|retail|final|shipping|build(s)?|game|system|program|exe|app|dist|client|content|data|steam|dx\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex _zbior = new Regex(@"^([a-z]:\\?|gry|games?|moje gry|my games|common|steam(library|apps)?|(gog|epic|xbox|ea|amazon|ubisoft).*games?|gog galaxy|program files.*|programy|programs|instalacje|pobrane|downloads|pulpit|desktop)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex _silnik = new Regex(@"unreal|unity|bootstrap|launcher|packagedgame|game ?engine|setup|install|application|placeholder|mygame|^ue[45]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex _kilka = new Regex(@"\b(collection|kolekcja|trilogy|trylogia|anthology|antologia|bundle|pack|pakiet)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);   // folder z kilkoma grami nie jest tytułem jednej
        // w próbach podstawiane
        internal static Func<string, IEnumerable<string>> Opis = p => { if (!Rozpoznanie.Lokalny(p) || !File.Exists(p)) return new string[0]; var v = FileVersionInfo.GetVersionInfo(p); return new[] { v.ProductName, v.FileDescription }; };
        static readonly Dictionary<string, string> _znane = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // tylko z wątku odczytu; plik gry pytany raz na uruchomienie

        // po całym rozpoznawaniu; dwie gry z tym samym tytułem (części w jednym folderze) zostają przy swoich nazwach, żeby dało się je odróżnić
        internal static void Wygladz(List<Rzecz> l)
        {
            var nowe = new List<(Rzecz r, string n)>(); foreach (var r in l.Where(r => r.Program && r.Dom == "gry" && r.Nazwa.IndexOf(' ') < 0 && r.Nazwa.IndexOf('\n') < 0)) { var k = r.Nazwa + "|" + r.Cel; if (!_znane.TryGetValue(k, out var n)) try { _znane[k] = n = Tytul(r.Nazwa, r.Cel); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { n = null; } if (n != null && n != r.Nazwa) nowe.Add((r, n)); }
            var ile = l.Where(r => r.Program && !nowe.Any(x => x.r == r)).Select(r => Czytnik.Klucz(r.Nazwa)).Concat(nowe.Select(x => Czytnik.Klucz(x.n))).GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count()); foreach (var (r, n) in nowe) if (ile[Czytnik.Klucz(n)] == 1) { r.Surowa = r.Nazwa; r.Nazwa = n; }
        }
        // null = nazwa jest dobra albo nie ma z czego wziąć lepszej
        internal static string Tytul(string nazwa, string cel)
        {
            var czysta = _dopisek.Replace(nazwa, ""); if (czysta.Length < 3) czysta = nazwa; bool techniczna = czysta != nazwa; string k = Czytnik.Klucz(czysta); bool plik = cel.Length > 3 && (cel[1] == ':' || cel.StartsWith(@"\\", StringComparison.Ordinal)) && cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase); string exe = plik ? Path.GetFileNameWithoutExtension(cel) : ""; bool jakPlik = plik && Czytnik.Klucz(exe) == Czytnik.Klucz(nazwa);
            if (plik)
            {
                var foldery = new List<string>(); for (var f = Path.GetDirectoryName(cel); f != null; f = Path.GetDirectoryName(f)) { var n = Path.GetFileName(f); if (n == "" || _zbior.IsMatch(n)) break; if (!_posredni.IsMatch(n)) foldery.Add(Folder(n)); }
                foreach (var t in foldery) if (Ten(t, k, jakPlik || techniczna)) return t; IEnumerable<string> opisy = jakPlik || techniczna ? Opis(cel).Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Replace("™", "").Replace("®", "").Trim()).Where(o => !_silnik.IsMatch(o)).ToList() : new List<string>(); foreach (var t in opisy) if (Ten(t, k, true)) return t;
                // nazwa robocza twórców („amun”) nic nie mówi: tytułem jest folder gry, najwyższy przed folderem z grami
                if (techniczna && jakPlik) { var t = foldery.Select(Rozdziel).LastOrDefault(x => x.IndexOf(' ') > 0) ?? opisy.FirstOrDefault(x => x.IndexOf(' ') > 0); if (t != null) return t; }
            }
            var s = Rozdziel(czysta); int slow = s.Count(c => c == ' ') + 1; return (techniczna || jakPlik) && slow > (techniczna ? 1 : 2) && !Regex.IsMatch(s, @"(^| )[B-HJ-Zb-z]( |$)") ? s : techniczna && !(jakPlik && czysta == czysta.ToLowerInvariant()) ? czysta.Replace('_', ' ') : null;
        }
        // ta sama nazwa, tylko zapisana normalnie; dłuższa pasuje, gdy zaczyna się od całych słów
        static bool Ten(string t, string k, bool dluzsza)
        {
            if (t.IndexOf(' ') < 0 || t.Length > 60) return false; var c = Czytnik.Klucz(t); if (c == k) return true; if (!dluzsza || k.Length < 6 || !c.StartsWith(k, StringComparison.Ordinal) || _kilka.IsMatch(t)) return false;
            int n = 0, i = 0; for (; i < t.Length && n < k.Length; i++) if (char.IsLetterOrDigit(t[i])) n++; return i < t.Length && !char.IsLetterOrDigit(t[i]);
        }
        // folder bez dopisków wersji i wydania
        static string Folder(string n)
        {
            n = Regex.Replace(n, @"\s*\[[^\]]*\]|[ ._\-]*\b(repack|fitgirl|dodi|proper|multi\d+)\b.*$|[ ._\-]+v?\d+(\.\d+)+.*$|-(kaos|codex|flt|rune|tenoke|empress|skidrow|plaza|cpy|gog|elamigos|razor1911)$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim(' ', '.', '_', '-'); return n.IndexOf(' ') < 0 ? n.Replace('.', ' ').Replace('_', ' ') : n;
        }
        // „AloneInTheDark” → „Alone in the Dark”
        internal static string Rozdziel(string n)
        {
            var s = Regex.Replace(n.Replace('_', ' '), @"(?<=[a-z])(?=[A-Z0-9])|(?<=[A-Z0-9])(?=[A-Z][a-z])|(?<=^A)(?=[A-Z][a-z])", " ", RegexOptions.CultureInvariant); return Regex.Replace(Regex.Replace(s, @" +", " ").Trim(), @"(?<= )(Of|The|In|And|To|On|At|For|From)(?= )", m => m.Value.ToLowerInvariant(), RegexOptions.CultureInvariant);
        }
    }
}
