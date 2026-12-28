using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace VelivoOrbit
{
    // 📚 własna baza programów Orbita (właściciel 2026-12-28: gra zniknęła z planety Gry, bo jej skrót przeniesiono z pulpitu do folderu; wybór „Baza Orbita”). Program raz widziany ze skrótu zostaje na swojej planecie także bez niego, a Orbit uruchamia go z własnej kopii skrótu, więc z tymi samymi ustawieniami.
    // Znika dopiero, gdy nie ma go na dysku. Zapis o nim czeka jeszcze 30 dni, bo gra w trakcie aktualizacji też na chwilę traci plik. Na odłączonym dysku zostaje widoczny, tylko przygaszony
    static class BazaProgramow
    {
        public sealed class Wpis { public string Id { get; set; } public string Nazwa { get; set; } public string Cel { get; set; } public string Arg { get; set; } public string Dom { get; set; } public string Kopia { get; set; } public long Data { get; set; } public long Dodano { get; set; } public List<string> Sprawdz { get; set; } public long Brak { get; set; } }
        internal static string Folder = Path.Combine(Dziennik.Folder, "programy"); static string Plik => Path.Combine(Folder, "baza.json"); static readonly object _kl = new object(); static List<Wpis> l;
        internal static Func<string, bool> JestDysk = k => Directory.Exists(k);   // w próbach podstawiane
        internal static bool Nasza(string p) => p.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase);
        static List<Wpis> Lista()
        {
            if (l != null) return l; try { if (File.Exists(Plik)) l = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Wpis>>(File.ReadAllText(Plik, Encoding.UTF8)); } catch (Exception ex) { Dziennik.Blad(ex, "baza programów"); try { File.Copy(Plik, Plik + ".zly", true); } catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException) { Dziennik.Blad(e2, "baza programów"); } }
            l = l ?? new List<Wpis>(); l.RemoveAll(x => string.IsNullOrEmpty(x?.Id) || string.IsNullOrEmpty(x.Nazwa) || string.IsNullOrEmpty(x.Kopia)); return l;
        }
        static void Zapisz()
        {
            try { Directory.CreateDirectory(Folder); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "baza programów"); }
        }

        // w wątku odczytu, gdy lista z Windows jest już gotowa: zwraca programy, których skrótów nie ma, a które dalej są w komputerze
        internal static List<Rzecz> Uzupelnij(List<Rzecz> teraz)
        {
            lock (_kl)
            {
                var b = Lista(); bool zmiana = false; var wynik = new List<Rzecz>(); var poId = new Dictionary<string, Rzecz>(); foreach (var r in teraz) poId[r.Id] = r; var byly = new HashSet<string>(b.Select(x => x.Id)); var dyski = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in b.ToList())
                {
                    // ten sam program widziany gdzie indziej albo pod nową nazwą skrótu: przejmuje miejsce na planecie
                    if (!poId.TryGetValue(e.Id, out var r)) { r = teraz.FirstOrDefault(x => x.Program && (x.Scalone?.Contains(e.Id) == true || TenSam(x, e))); if (r != null) { zmiana = true; if (r.Scalone?.Contains(e.Id) != true) (r.Scalone = r.Scalone ?? new List<string>()).Add(e.Id); if (byly.Contains(r.Id)) { Usun(e); b.Remove(e); continue; } byly.Remove(e.Id); e.Id = r.Id; byly.Add(e.Id); } }
                    if (r != null) { if (e.Brak != 0) { e.Brak = 0; zmiana = true; } continue; }
                    bool jest = Zainstalowany(e, dyski, out bool odlaczony); if (jest) { if (e.Brak != 0) { e.Brak = 0; zmiana = true; } var kopia = Path.Combine(Folder, e.Kopia); if (!File.Exists(kopia)) { b.Remove(e); zmiana = true; continue; } wynik.Add(new Rzecz { Id = e.Id, Nazwa = e.Nazwa, Otworz = kopia, Cel = e.Cel ?? "", Arg = e.Arg ?? "", Dom = e.Dom ?? "", Program = true, Dodano = new DateTime(e.Dodano), Niedostepny = odlaczony }); continue; }
                    if (e.Brak == 0) { e.Brak = DateTime.Now.Ticks; zmiana = true; } else if (new DateTime(e.Brak).AddDays(30) < DateTime.Now) { Usun(e); b.Remove(e); zmiana = true; }
                }
                if (zmiana) Zapisz(); return wynik;
            }
        }
        // po rozpoznaniu miejsc: zapamiętuje to, co ma dziś własny skrót
        internal static void Zapamietaj(List<Rzecz> teraz)
        {
            lock (_kl)
            {
                var b = Lista(); bool zmiana = false; var po = new Dictionary<string, Wpis>(); foreach (var e in b) po[e.Id] = e; foreach (var r in teraz.Where(r => r.Program && !Nasza(r.Otworz) && !Czytnik.Zbedny(r.Nazwa)))
                {
                    var roz = r.Otworz.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ".lnk" : r.Otworz.EndsWith(".url", StringComparison.OrdinalIgnoreCase) ? ".url" : null; if (roz == null) continue; try
                    {
                        long data = File.GetLastWriteTimeUtc(r.Otworz).Ticks; po.TryGetValue(r.Id, out var e); bool swiezy = e != null && e.Data == data && e.Nazwa == r.Nazwa && e.Dom == r.Dom && File.Exists(Path.Combine(Folder, e.Kopia)); if (swiezy && e.Sprawdz?.Count > 0) continue;
                        var sciezki = Sciezki(r, roz).Where(p => File.Exists(p) || Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (swiezy && sciezki.Count == 0) continue;   // plik gry mógł właśnie czekać na aktualizację
                        if (e == null) { po[r.Id] = e = new Wpis { Id = r.Id, Dodano = r.Dodano.Ticks }; } else if (e.Kopia != null && !e.Kopia.EndsWith(roz, StringComparison.Ordinal)) Usun(e);
                        var nazwa = Skrot(r.Id) + roz; Directory.CreateDirectory(Folder); File.Copy(r.Otworz, Path.Combine(Folder, nazwa), true); File.SetAttributes(Path.Combine(Folder, nazwa), FileAttributes.Normal);
                        e.Kopia = nazwa; e.Data = data; e.Nazwa = r.Nazwa; e.Cel = r.Cel; e.Arg = r.Arg; e.Dom = r.Dom; e.Sprawdz = sciezki; e.Brak = 0; if (!b.Contains(e)) b.Add(e); zmiana = true;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "baza programów"); }
                }
                if (zmiana) Zapisz();
            }
        }
        // null = już jest pod ręką
        internal static string OdlaczonyDysk(string id)
        {
            Wpis e; lock (_kl) e = Lista().FirstOrDefault(x => x.Id == id); if (e == null) return null; foreach (var p in e.Sprawdz ?? new List<string>()) if (!File.Exists(p) && !Directory.Exists(p)) { var k = Path.GetPathRoot(p); if (!JestDysk(k)) return k; } return null;
        }
        // użytkownik sam usunął swój skrót z Orbita
        internal static void Zapomnij(string id) { lock (_kl) { var e = Lista().FirstOrDefault(x => x.Id == id); if (e == null) return; Usun(e); l.Remove(e); Zapisz(); } }
        internal static void Przemianuj(Func<string, string> n) { lock (_kl) { bool zmiana = false; foreach (var e in Lista()) { var x = n(e.Id); if (x == e.Id || l.Any(q => q.Id == x)) continue; e.Id = x; zmiana = true; } if (zmiana) Zapisz(); } }

        static void Usun(Wpis e) { try { File.Delete(Path.Combine(Folder, e.Kopia)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "baza programów"); } }
        static string Skrot(string id) { using (var h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-", "").Substring(0, 24); }
        static bool TenSam(Rzecz r, Wpis e) => Czytnik.Klucz(r.Nazwa) == Czytnik.Klucz(e.Nazwa) || r.Cel != "" && r.Cel.Equals(e.Cel, StringComparison.OrdinalIgnoreCase) && r.Arg.Trim() == (e.Arg ?? "").Trim() && !(Czytnik.Wspolny(r.Cel) && !r.Argumenty());

        // ---------- czy program dalej jest ----------
        static readonly Regex _sciezka = new Regex("[A-Za-z]:\\\\[^\"<>|?*\\r\\n]+", RegexOptions.CultureInvariant), _steam = new Regex(@"(?:rungameid/|-applaunch\s+)(\d+)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        // plik programu, foldery podane w skrócie i plik ikony z .url (Epic i Ubisoft wskazują tam grę); wszystko, co było, gdy skrót jeszcze leżał
        static IEnumerable<string> Sciezki(Rzecz r, string roz)
        {
            if (Lokalna(r.Cel)) yield return r.Cel; foreach (Match m in _sciezka.Matches(r.Arg)) yield return m.Value.Trim(); if (roz == ".url") foreach (var w in File.ReadAllLines(r.Otworz)) if (w.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase) && Lokalna(w.Substring(9).Trim())) yield return w.Substring(9).Trim();
        }
        static bool Lokalna(string p) => p != null && p.Length > 3 && (p[1] == ':' && p[2] == '\\' || p.StartsWith(@"\\", StringComparison.Ordinal));
        static bool Zainstalowany(Wpis e, Dictionary<string, bool> dyski, out bool odlaczony)
        {
            odlaczony = false; var s = _steam.Match((e.Cel ?? "") + " " + (e.Arg ?? "")); if (s.Success) { var st = Steam(s.Groups[1].Value); if (st == false) return false; }
            var l1 = e.Sprawdz ?? new List<string>(); if (l1.Count == 0) return s.Success || (e.Cel ?? "").Contains("://");   // adres sklepu bez pliku: tylko sklep wie, więc zostaje; skrót bez niczego, co da się sprawdzić, znika jak dotąd
            foreach (var p in l1) { if (File.Exists(p) || Directory.Exists(p)) continue; string k; try { k = Path.GetPathRoot(p); } catch (ArgumentException) { return false; } if (!dyski.TryGetValue(k, out var d)) dyski[k] = d = JestDysk(k); if (d) return false; odlaczony = true; } return true;
        }
        // null = Steam nic o tej grze nie mówi
        internal static Func<string, bool?> Steam = id => { try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps\" + id)) return k?.GetValue("Installed") is int v ? v != 0 : (bool?)null; } catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException) { return null; } };
    }
}
