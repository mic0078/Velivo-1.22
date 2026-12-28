using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 🧠 „Więcej opcji” od razu w całości (właściciel 2026-12-28: „po co ma bazę swoją, pamięć podręczna? … a nie wczytywać od nowa”): opcje innych programów pamiętane dla programu i dla rodzaju pliku. Okno rysuje się z pamięci, a świeży spis z Windows sprawdza po cichu, czy coś się zmieniło.
    // Ścieżki zapisuje tylko przy programach i skrótach; dokumenty rozróżnia rodzaj, więc ich nazw tu nie ma
    static class PamiecMenu
    {
        public sealed class Wpis { public List<MenuWindows.Pozycja> L { get; set; } public long K { get; set; } }
        public sealed class Zapis { public Dictionary<string, Wpis> Spisy { get; set; } = new Dictionary<string, Wpis>(); public Dictionary<string, string> Obrazki { get; set; } = new Dictionary<string, string>(); }   // ten sam obrazek jest w wielu spisach, więc leży raz
        internal static string Plik = Path.Combine(Dziennik.Folder, "menu.json"); const int Najwiecej = 600; static Zapis z; static readonly object _kl = new object(); static JavaScriptSerializer Js => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static Zapis Z { get { if (z != null) return z; try { if (File.Exists(Plik)) z = Js.Deserialize<Zapis>(File.ReadAllText(Plik, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { Dziennik.Blad(ex, "pamięć opcji"); } if (z?.Spisy == null || z.Obrazki == null) z = new Zapis(); return z; } }
        internal static void Zapomnij() { lock (_kl) z = null; }

        static string Koncowka(string p) { try { return Path.GetExtension(p).ToLowerInvariant(); } catch (ArgumentException) { return ""; } }
        static string Rodzaj(string p) => p.Length <= 3 ? "<dysk>" : Directory.Exists(p) ? "<folder>" : Koncowka(p);
        // najpierw dokładnie ten program, potem dowolny plik tego samego rodzaju
        internal static List<string> Klucze(List<string> pliki)
        {
            var o = (pliki.Count > 1 ? "kilka:" : "") + string.Join("+", pliki.Take(500).Select(Rodzaj).Distinct().OrderBy(x => x, StringComparer.Ordinal)); var k = Koncowka(pliki[0]); return pliki.Count == 1 && (k == ".exe" || k == ".lnk" || k == ".url") ? new List<string> { pliki[0].ToLowerInvariant(), o } : new List<string> { o };
        }
        static MenuWindows.Pozycja Kopia(MenuWindows.Pozycja p, Func<string, string> obraz) => new MenuWindows.Pozycja { T = p.T, C = p.C, B = p.B, O = string.IsNullOrEmpty(p.O) ? null : obraz(p.O), P = p.P?.Select(x => Kopia(x, obraz)).ToList() };
        internal static List<MenuWindows.Pozycja> Daj(List<string> klucze)
        {
            lock (_kl) foreach (var k in klucze) if (Z.Spisy.TryGetValue(k, out var w) && w.L != null) return w.L.Select(p => Kopia(p, o => z.Obrazki.TryGetValue(o, out var d) ? d : null)).ToList(); return null;
        }
        static string Skrot(string s) { using (var h = System.Security.Cryptography.SHA1.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.ASCII.GetBytes(s)), 0, 9); }
        // dwa spisy z tymi samymi opcjami; numerów nie porównuje, bo Windows nadaje je za każdym razem od nowa
        internal static string Slad(List<MenuWindows.Pozycja> l) => l == null ? null : string.Join("\n", l.Select(p => p.T + "\t" + p.C + "\t" + (string.IsNullOrEmpty(p.O) ? "" : Skrot(p.O)) + (p.P == null ? "" : "{" + Slad(p.P) + "}")));
        // wołane w tle
        internal static void Zapamietaj(List<string> klucze, List<MenuWindows.Pozycja> l)
        {
            lock (_kl)
            {
                var nowy = l.Select(p => Kopia(p, o => { var s = Skrot(o); Z.Obrazki[s] = o; return s; })).ToList(); foreach (var k in klucze) Z.Spisy[k] = new Wpis { L = nowy, K = DateTime.UtcNow.Ticks }; foreach (var k in z.Spisy.OrderByDescending(x => x.Value.K).Skip(Najwiecej).Select(x => x.Key).ToList()) z.Spisy.Remove(k);
                var uzyte = new HashSet<string>(); void Zbierz(List<MenuWindows.Pozycja> q) { foreach (var p in q) { if (p.O != null) uzyte.Add(p.O); if (p.P != null) Zbierz(p.P); } } foreach (var w in z.Spisy.Values) if (w.L != null) Zbierz(w.L); foreach (var k in z.Obrazki.Keys.Where(k => !uzyte.Contains(k)).ToList()) z.Obrazki.Remove(k);
                try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, Js.Serialize(z), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć opcji"); }
            }
        }
        // ta sama opcja w świeżym spisie: po drodze napisów, a gdy napis się zmienił, po czasowniku Windows; null = już jej nie ma
        internal static MenuWindows.Pozycja Znajdz(List<MenuWindows.Pozycja> l, List<string> droga, string czasownik)
        {
            MenuWindows.Pozycja p = null; var tu = l; foreach (var t in droga) { p = tu?.FirstOrDefault(x => x.T == t); if (p == null) break; tu = p.P; } if (p != null && p.P == null) return p; return string.IsNullOrEmpty(czasownik) ? null : l.FirstOrDefault(x => x.P == null && string.Equals(x.C, czasownik, StringComparison.OrdinalIgnoreCase));
        }
    }
}
