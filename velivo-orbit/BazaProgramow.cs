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
    // Znika dopiero, gdy nie ma go na dysku. Zapis o nim czeka jeszcze 30 dni, bo gra w trakcie aktualizacji też na chwilę traci plik. Na odłączonym dysku zostaje widoczny, tylko przygaszony.
    // Ścieżki poprawia sam: program i skrót przeniesione na tym samym dysku znajduje po stałym numerze pliku (NumerPliku)
    static class BazaProgramow
    {
        public sealed class Wpis { public string Id { get; set; } public string Nazwa { get; set; } public string Cel { get; set; } public string Arg { get; set; } public string Dom { get; set; } public string Kopia { get; set; } public long Data { get; set; } public long Dodano { get; set; } public List<string> Sprawdz { get; set; } public List<string> Numery { get; set; } public string Skrot { get; set; } public bool ZFolderu { get; set; } public long Brak { get; set; } }
        internal static string Folder = Path.Combine(Dziennik.Folder, "programy"); static string Plik => Path.Combine(Folder, "baza.json"); static readonly object _kl = new object(); static List<Wpis> l;
        internal static Func<string, bool> JestDysk = k => Directory.Exists(k);   // w próbach podstawiane
        internal static bool Zna(string id) { lock (_kl) return Lista().Any(x => x.Id == id); }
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
                Zlecone(); var b = Lista(); bool zmiana = false; var wynik = new List<Rzecz>(); var poId = new Dictionary<string, Rzecz>(); foreach (var r in teraz) poId[r.Id] = r; var byly = new HashSet<string>(b.Select(x => x.Id)); var dyski = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in b.ToList())
                {
                    // ten sam program widziany gdzie indziej albo pod nową nazwą skrótu: przejmuje miejsce na planecie
                    if (!poId.TryGetValue(e.Id, out var r)) { r = teraz.FirstOrDefault(x => x.Program && x.Dom != "skroty" && (x.Scalone?.Contains(e.Id) == true || TenSam(x, e))); if (r != null) { zmiana = true; if (r.Scalone?.Contains(e.Id) != true) (r.Scalone = r.Scalone ?? new List<string>()).Add(e.Id); if (byly.Contains(r.Id)) { Usun(e); b.Remove(e); continue; } byly.Remove(e.Id); e.Id = r.Id; byly.Add(e.Id); } }
                    // z wpisu na liście aplikacji Windows zwykle nie widać, że to gra (nie ma ścieżki); planeta rozpoznana ze skrótu zostaje (właściciel 2026-12-28: gra ze skrótem w folderze zniknęła z Gier, choć była w Programach)
                    if (r != null && r.Dom == "" && !string.IsNullOrEmpty(e.Dom) && e.Dom != "skroty" && !ZeSkrotu(r)) r.Dom = e.Dom;
                    // skrót leży, gdzie leżał, ale prowadzi donikąd, bo to program się przeniósł: zamiast niego własna, poprawiona kopia. Pliku użytkownika Orbit nie rusza
                    if (r != null && ZeSkrotu(r) && Lokalna(r.Cel) && Rozpoznanie.Lokalny(r.Cel) && !File.Exists(r.Cel) && e.Numery?.Count > 0 && File.GetLastWriteTimeUtc(r.Otworz).Ticks == e.Data && Zainstalowany(e, dyski, out bool bez, ref zmiana) && !bez && File.Exists(e.Cel)) { r.Otworz = Path.Combine(Folder, e.Kopia); r.Cel = e.Cel; r.Arg = e.Arg; }
                    if (r != null) { if (e.Brak != 0) { e.Brak = 0; zmiana = true; } continue; }
                    zmiana |= PoSkrocie(e); bool jest = Zainstalowany(e, dyski, out bool odlaczony, ref zmiana); if (jest) { if (e.Brak != 0) { e.Brak = 0; zmiana = true; } var kopia = Path.Combine(Folder, e.Kopia); if (!File.Exists(kopia)) { b.Remove(e); zmiana = true; continue; } wynik.Add(new Rzecz { Id = e.Id, Nazwa = e.Nazwa, Otworz = kopia, Cel = e.Cel ?? "", Arg = e.Arg ?? "", Dom = e.Dom ?? "", Program = true, Dodano = new DateTime(e.Dodano), Niedostepny = odlaczony }); continue; }
                    if (e.Brak == 0) { e.Brak = DateTime.Now.Ticks; zmiana = true; } else if (new DateTime(e.Brak).AddDays(30) < DateTime.Now) { Usun(e); b.Remove(e); zmiana = true; }
                }
                if (zmiana) Zapisz(); return wynik;
            }
        }
        // po rozpoznaniu miejsc: zapamiętuje to, co ma dziś własny skrót
        internal static void Zapamietaj(List<Rzecz> teraz, ICollection<string> foldery)
        {
            lock (_kl)
            {
                var b = Lista(); bool zmiana = false; var po = new Dictionary<string, Wpis>(); foreach (var e in b) po[e.Id] = e; foreach (var r in teraz.Where(r => r.Program && !Nasza(r.Otworz) && !Czytnik.Zbedny(r.Nazwa)))
                {
                    var roz = r.Otworz.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ".lnk" : r.Otworz.EndsWith(".url", StringComparison.OrdinalIgnoreCase) ? ".url" : null; if (roz == null) continue; try
                    {
                        long data = File.GetLastWriteTimeUtc(r.Otworz).Ticks; po.TryGetValue(r.Id, out var e); bool swiezy = e != null && e.Data == data && e.Nazwa == r.Nazwa && e.Dom == r.Dom && File.Exists(Path.Combine(Folder, e.Kopia)) && e.Skrot != null; if (e != null && r.Pulpit && e.ZFolderu) { e.ZFolderu = false; zmiana = true; } if (swiezy && e.Sprawdz?.Count > 0) continue;
                        var sciezki = Sciezki(r, roz).Where(p => File.Exists(p) || Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (swiezy && sciezki.Count == 0) continue;   // plik gry mógł właśnie czekać na aktualizację
                        if (e == null) { po[r.Id] = e = new Wpis { Id = r.Id, Dodano = r.Dodano.Ticks, ZFolderu = !r.Pulpit && foldery.Any(f => r.Otworz.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) }; } else if (e.Kopia != null && !e.Kopia.EndsWith(roz, StringComparison.Ordinal)) Usun(e);
                        var nazwa = Skrot(r.Id) + roz; Directory.CreateDirectory(Folder); File.Copy(r.Otworz, Path.Combine(Folder, nazwa), true); File.SetAttributes(Path.Combine(Folder, nazwa), FileAttributes.Normal);
                        e.Kopia = nazwa; e.Data = data; e.Nazwa = r.Nazwa; e.Cel = r.Cel; e.Arg = r.Arg; e.Dom = r.Dom; e.Sprawdz = sciezki; e.Numery = sciezki.Select(NumerPliku.Daj).ToList(); e.Skrot = NumerPliku.Daj(r.Otworz); e.Brak = 0; if (!b.Contains(e)) b.Add(e); zmiana = true;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "baza programów"); }
                }
                if (zmiana) Zapisz();
            }
        }
        // gra, którą sklep przeniósł na inny dysk albo zainstalował ponownie: wraca pod swoją nazwą i na swoje miejsce
        internal static void Przejmij(Rzecz r, GryZeSklepow.Gra g) { lock (_kl) { var e = Lista().FirstOrDefault(x => x.Brak != 0 && (GryZeSklepow.TaSama(x.Nazwa, x.Cel ?? "", x.Arg ?? "", g) || GryZeSklepow.Przeniesiona(x.Cel ?? "", g))); if (e == null) return; r.Id = e.Id; r.Nazwa = e.Nazwa; if (!string.IsNullOrEmpty(e.Dom)) r.Dom = e.Dom; } }
        // null = już jest pod ręką
        internal static string OdlaczonyDysk(string id)
        {
            Wpis e; lock (_kl) e = Lista().FirstOrDefault(x => x.Id == id); if (e == null) return null; foreach (var p in e.Sprawdz ?? new List<string>()) if (!File.Exists(p) && !Directory.Exists(p)) { var k = Path.GetPathRoot(p); if (!JestDysk(k)) return k; } return null;
        }
        // Odczyt programów trzyma bazę, a uśpiony dysk potrafi go zatrzymać na kilka sekund, więc okno nigdy na nią nie czeka: zleca zmianę, a najbliższy odczyt zaczyna się od zleconych (2026-12-28: „Velivo Orbit nie odpowiada”)
        static readonly Queue<Action> _zlecone = new Queue<Action>();
        static void Zlec(Action a) { lock (_zlecone) _zlecone.Enqueue(a); System.Threading.ThreadPool.QueueUserWorkItem(_ => { lock (_kl) Zlecone(); }); }
        static void Zlecone() { while (true) { Action a; lock (_zlecone) { if (_zlecone.Count == 0) return; a = _zlecone.Dequeue(); } try { a(); } catch (Exception ex) { Dziennik.Blad(ex, "baza programów"); } } }
        // użytkownik sam usunął swój skrót z Orbita
        internal static void Zapomnij(string id) => Zlec(() => { var e = Lista().FirstOrDefault(x => x.Id == id); if (e == null) return; Usun(e); l.Remove(e); Zapisz(); });
        internal static void Przemianuj(Func<string, string> n) => Zlec(() => { bool zmiana = false; foreach (var e in Lista()) { var x = n(e.Id); if (x == e.Id || l.Any(q => q.Id == x)) continue; e.Id = x; zmiana = true; } if (zmiana) Zapisz(); });

        // to, co Orbit znał także z pulpitu, zostaje
        internal static void ZapomnijFolder(string f) => Zlec(() => { var p = f.TrimEnd('\\').ToLowerInvariant() + "\\"; foreach (var e in Lista().Where(x => x.ZFolderu && x.Id.StartsWith(p, StringComparison.Ordinal)).ToList()) { Usun(e); l.Remove(e); } Zapisz(); });
        static bool ZeSkrotu(Rzecz r) => r.Otworz.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || r.Otworz.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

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
        static bool Zainstalowany(Wpis e, Dictionary<string, bool> dyski, out bool odlaczony, ref bool zmiana)
        {
            odlaczony = false; var s = _steam.Match((e.Cel ?? "") + " " + (e.Arg ?? "")); if ((GryZeSklepow.Stan((e.Cel ?? "") + " " + (e.Arg ?? "")) ?? (s.Success && Steam(s.Groups[1].Value) == false ? false : (bool?)null)) is bool jest) return jest;   // spis sklepu jest pewniejszy od plików: skrót wskazuje najwyżej ikonę
            var l1 = e.Sprawdz ?? new List<string>(); if (l1.Count == 0) { if (!Lokalna(e.Cel)) return true; l1 = new List<string> { e.Cel }; }   // skrót do gry ze sklepu albo do aplikacji nie wskazuje żadnego pliku: nie wiadomo, czy dalej jest, więc zostaje, a zdejmuje go użytkownik
            for (int i = 0; i < l1.Count; i++) { var p = l1[i]; if (File.Exists(p) || Directory.Exists(p)) continue; if (i < e.Numery?.Count && NumerPliku.Gdzie(e.Numery[i]) is string nowa && Przestaw(e, p, nowa)) { zmiana = true; l1 = e.Sprawdz; if (File.Exists(l1[i]) || Directory.Exists(l1[i])) continue; } p = l1[i]; string k; try { k = Path.GetPathRoot(p); } catch (ArgumentException) { return false; } if (!dyski.TryGetValue(k, out var d)) dyski[k] = d = JestDysk(k); if (d) return false; odlaczony = true; } return true;
        }
        // gra albo program w nowym miejscu: zmienia się początek ścieżki, wspólny dla programu, ikony i folderów ze skrótu
        static bool Przestaw(Wpis e, string stara, string nowa)
        {
            string a = stara, b = nowa; while (a.IndexOf('\\') > 0 && Path.GetFileName(a) != "" && Path.GetFileName(a).Equals(Path.GetFileName(b), StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(a) is string a1 && Path.GetDirectoryName(b) is string b1 && a1.Length > 3) { a = a1; b = b1; }
            string N(string t) => string.IsNullOrEmpty(t) ? t : Regex.Replace(t, Regex.Escape(a) + @"(?=$|[\\""\s])", b.Replace("$", "$$"), RegexOptions.IgnoreCase); var kopia = Path.Combine(Folder, e.Kopia);
            try { if (e.Kopia.EndsWith(".lnk", StringComparison.Ordinal)) Powloka.Przestaw(kopia, N); else File.WriteAllText(kopia, N(File.ReadAllText(kopia, Encoding.Default)), Encoding.Default); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException) { Dziennik.Blad(ex, "nowe miejsce programu"); return false; }
            e.Cel = N(e.Cel); e.Arg = N(e.Arg); e.Sprawdz = e.Sprawdz.Select(N).ToList(); Dziennik.Uwaga("program w nowym miejscu, ścieżka poprawiona"); return true;
        }
        // skrót przeniesiony z pulpitu dalej należy do użytkownika: zmieni go albo nazwie inaczej, a Orbit idzie za nim
        static bool PoSkrocie(Wpis e)
        {
            var p = NumerPliku.Gdzie(e.Skrot); if (p == null || !p.EndsWith(Path.GetExtension(e.Kopia), StringComparison.OrdinalIgnoreCase)) return false; try
            {
                long data = File.GetLastWriteTimeUtc(p).Ticks; var nazwa = Path.GetFileNameWithoutExtension(p); if (data == e.Data && nazwa == e.Nazwa) return false; if (data != e.Data)
                {
                    var r = new Rzecz { Nazwa = nazwa, Otworz = p, Cel = e.Cel ?? "", Arg = e.Arg ?? "" }; if (e.Kopia.EndsWith(".lnk", StringComparison.Ordinal)) (r.Cel, r.Arg) = Powloka.Skrot(p); var s = Sciezki(r, Path.GetExtension(e.Kopia)).Where(x => File.Exists(x) || Directory.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (s.Count == 0 && e.Sprawdz?.Count > 0) return false;
                    File.Copy(p, Path.Combine(Folder, e.Kopia), true); e.Cel = r.Cel; e.Arg = r.Arg; e.Sprawdz = s; e.Numery = s.Select(NumerPliku.Daj).ToList(); e.Data = data;
                }
                e.Nazwa = nazwa; return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.COMException) { Dziennik.Blad(ex, "skrót w nowym miejscu"); return false; }
        }
        // null = Steam nic o tej grze nie mówi
        internal static Func<string, bool?> Steam = id => { try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps\" + id)) return k?.GetValue("Installed") is int v ? v != 0 : (bool?)null; } catch (Exception ex) when (ex is IOException || ex is System.Security.SecurityException || ex is UnauthorizedAccessException) { return null; } };
    }
}
