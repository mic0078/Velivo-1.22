using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace VelivoOrbit
{
    // 🧠 zawartość folderów, w których użytkownik już był (właściciel 2026-12-28: „żeby się Orbit uczył, zapamiętywał, jak najwięcej, dla polepszenia płynności”). Folder otwiera się od razu z pamięci razem z ikonami, a prawdziwy odczyt idzie w tle i rysuje tylko wtedy, gdy coś się zmieniło.
    // Ostatnie są w pamięci komputera, reszta na dysku w Orbit\pamiec\foldery. Dyski wyjmowane zostają nieopisane: ich zawartość nie należy do tego komputera
    static class PamiecFolderow
    {
        sealed class Karta { internal List<Rzecz> L; internal string Tekst; internal DateTime Kiedy; }
        const int WPamieci = 80, NajwiecejRzeczy = 30000, NaDysku = 5000; static readonly Dictionary<string, Karta> karty = new Dictionary<string, Karta>(StringComparer.OrdinalIgnoreCase); static readonly List<string> kolej = new List<string>(); static readonly object _kl = new object();
        static string Folder => Path.Combine(Pamiec.Folder, "foldery"); static string Klucz(string f, bool ukryte) => f.TrimEnd('\\') + (ukryte ? "|u" : ""); internal static Func<string, bool> Staly = f => { try { return f.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(f.Substring(0, 1)).DriveType != DriveType.Removable; } catch (ArgumentException) { return false; } };
        static string Plik(string klucz) { using (var h = SHA1.Create()) return Path.Combine(Folder, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(klucz.ToLowerInvariant()))).Replace("-", "").Substring(0, 24) + ".json"); }

        // natychmiast, z pamięci komputera; ta sama rzecz ma od razu swoją ikonę
        internal static List<Rzecz> Daj(string f, bool ukryte, out string tekst) { lock (_kl) { tekst = null; var k = Klucz(f, ukryte); if (!karty.TryGetValue(k, out var x)) return null; kolej.Remove(k); kolej.Add(k); tekst = x.Tekst; return new List<Rzecz>(x.L); } }
        // w tle: to, co zostało z poprzednich dni
        internal static List<Rzecz> ZDysku(string f, bool ukryte, out string tekst)
        {
            tekst = null; try { var p = Plik(Klucz(f, ukryte)); if (!File.Exists(p)) return null; var t = File.ReadAllText(p, Encoding.UTF8); var l = Pamiec.Odczytaj(t); if (l != null) tekst = t; return l; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }
        // w tle, po prawdziwym odczycie; zwraca listę do pokazania: niezmienione rzeczy zostają tymi samymi, z ikoną, chyba że plik od tamtej pory się zmienił
        internal static List<Rzecz> Zapamietaj(string f, bool ukryte, List<Rzecz> l, string tekst)
        {
            var k = Klucz(f, ukryte); Karta stara; lock (_kl) karty.TryGetValue(k, out stara); if (stara != null)
            {
                var byly = new Dictionary<string, Rzecz>(); foreach (var r in stara.L) byly[r.Id] = r; for (int i = 0; i < l.Count; i++) { if (!byly.TryGetValue(l[i].Id, out var r) || r.Ikona == null || r.Nazwa != l[i].Nazwa || r.Cel != l[i].Cel) continue; bool nowszy; try { nowszy = !r.Folder && File.GetLastWriteTimeUtc(r.Otworz) > stara.Kiedy; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { nowszy = true; } if (!nowszy) l[i].Ikona = r.Ikona; }
            }
            lock (_kl) { karty[k] = new Karta { L = new List<Rzecz>(l), Tekst = tekst, Kiedy = DateTime.UtcNow }; kolej.Remove(k); kolej.Add(k); while (kolej.Count > WPamieci || kolej.Count > 1 && karty.Values.Sum(x => x.L.Count) > NajwiecejRzeczy) { karty.Remove(kolej[0]); kolej.RemoveAt(0); } }
            if (stara?.Tekst != tekst && Staly(f)) try { Directory.CreateDirectory(Folder); var p = Plik(k); File.WriteAllText(p + ".tmp", tekst, new UTF8Encoding(false)); if (File.Exists(p)) File.Replace(p + ".tmp", p, null); else File.Move(p + ".tmp", p); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć folderu"); } return l;
        }
        internal static void Zapomnij() { lock (_kl) { karty.Clear(); kolej.Clear(); } }
        // najdawniej używane ustępują, gdy zbierze się ich naprawdę dużo
        internal static void Porzadek() { try { if (!Directory.Exists(Folder)) return; foreach (var f in new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(x => x.LastWriteTimeUtc).Skip(NaDysku)) f.Delete(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć folderów"); } }
    }
}
