using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;

namespace VelivoSchowek
{
    // 📁 wspólne foldery (makieta-schowek-folder.html, -wizualizacja.html): każdy komputer ma własny spis plików (ścieżka, wielkość, czas, SHA-256, „baza” = ostatnio
    // uzgodniona treść); komputery pobierają od siebie spisy i brakujące pliki (każdy sam pobiera - bez wysyłania na siłę). Bez limitu wielkości: kawałki po 1 MB,
    // przerwane wznawia, plik pojawia się dopiero cały i sprawdzony. Nic nie ginie: usunięte i nadpisane - do Kosza Velivo (30 dni), zmiana na dwóch naraz - obie wersje.
    sealed class Folder
    {
        public string Id, Nazwa, Sciezka; public bool Wstrzymany;
        // 🪞 lustro: Zrodlo = id komputera-źródła (prawda), null = wspólny folder (w obie strony); ZrodloOd - kiedy ustalono kierunek (nowszy wygrywa na wszystkich);
        // Cele - komputery, które dostają zaproszenie (null = każdy mój); Ostatnio - ostatnia aktualizacja ze źródła (na celu)
        public string Zrodlo; public long ZrodloOd, Ostatnio; public List<string> Cele;
        [System.Web.Script.Serialization.ScriptIgnore] public long Wersja = DateTime.UtcNow.Ticks;   // zmienia się przy każdej zmianie plików - inne komputery wiedzą, że trzeba pobrać (także przez internet)
        internal bool Lustro => Zrodlo != null;
        internal bool JestemZrodlem => Zrodlo == Siec.MojeId;
    }
    sealed class Wpis { public string P, H, B; public long S, M, T; public bool D; }
    sealed class Zd { public DateTime Czas = DateTime.Now; public string Folder, Plik, Skad, Stan; public long Rozmiar; }   // stan: ok / konflikt / kosz
    sealed class Transfer { public string Folder, P, Kto; public long Rozmiar, Zrobione; public bool Wysylam; public DateTime Start = DateTime.Now; }

    static class Foldery
    {
        static string PlikListy => Path.Combine(Log.Dir, "foldery.json");
        static string PlikOdrzuconych => Path.Combine(Log.Dir, "foldery-nie.txt");
        internal static string KoszDir => Path.Combine(Log.Dir, "kosz");
        internal static List<Folder> Lista = new List<Folder>();
        static readonly Dictionary<string, Dictionary<string, Wpis>> indeksy = new Dictionary<string, Dictionary<string, Wpis>>();
        internal static readonly object Zamek = new object();
        internal static readonly ConcurrentDictionary<string, Transfer> Trwa = new ConcurrentDictionary<string, Transfer>();
        internal static readonly ConcurrentDictionary<string, string> Problemy = new ConcurrentDictionary<string, string>();
        internal static readonly ConcurrentQueue<Zd> Ostatnie = new ConcurrentQueue<Zd>();
        internal static Action<string, string> Dymek;   // (tytuł, treść) - zakończona praca, konflikt, brak miejsca
        internal static volatile bool Pracuje, Wstrzymane;

        // ---------- lista folderów ----------
        internal static void Wczytaj()
        {
            try { if (File.Exists(PlikListy)) Lista = Siec.Json.Deserialize<List<Folder>>(File.ReadAllText(PlikListy)) ?? new List<Folder>(); } catch (Exception ex) { Log.Pisz("foldery: " + ex.Message); }
            // wersja próbna wpisywała wybrany dysk (np. D:\) zamiast D:\<nazwa> - poprawka sama: folder o nazwie wspólnego folderu na tym dysku
            bool zm = false;
            foreach (var f in Lista) try { if (Path.GetFullPath(f.Sciezka).TrimEnd('\\').Length <= 2) { f.Sciezka = Path.Combine(Path.GetPathRoot(Path.GetFullPath(f.Sciezka)), f.Nazwa); Directory.CreateDirectory(f.Sciezka); ZapomnijIndeks(f); zm = true; } } catch (Exception) { }
            if (zm) Zapisz();
        }
        internal static void Zapisz() { lock (Zamek) Bezpiecznie(PlikListy, Siec.Json.Serialize(Lista)); }
        static void Bezpiecznie(string f, string t) { try { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f + ".tmp", t); if (File.Exists(f)) File.Replace(f + ".tmp", f, null); else File.Move(f + ".tmp", f); } catch (Exception ex) { Log.Pisz("zapis " + f + ": " + ex.Message); } }
        internal static HashSet<string> Odrzucone() { try { return new HashSet<string>(File.ReadAllLines(PlikOdrzuconych).Where(x => x.Length > 0)); } catch (Exception) { return new HashSet<string>(); } }
        internal static void Odrzuc(string id) { var o = Odrzucone(); o.Add(id); try { Directory.CreateDirectory(Log.Dir); File.WriteAllLines(PlikOdrzuconych, o); } catch (Exception) { } }
        internal static List<Dictionary<string, object>> Ogloszenie() { lock (Zamek) return Lista.Where(f => !f.Wstrzymany).Select(f => new Dictionary<string, object> { ["id"] = f.Id, ["n"] = f.Nazwa, ["z"] = f.Zrodlo, ["zt"] = f.ZrodloOd, ["c"] = f.Cele, ["v"] = f.Wersja }).ToList(); }
        // foldery od innego komputera („jestem”, w domu i przez internet): nowa wersja plików = pobieram od razu; nowszy kierunek lustra = przyjmuję
        internal static void OdUrzadzenia(Siec.Urz u, System.Collections.ArrayList al)
        {
            var nowe = al.OfType<Dictionary<string, object>>().ToList(); bool pchnij = false, zapisz = false;
            foreach (var d in nowe)
            {
                var id = d.TryGetValue("id", out var i) ? i as string : null; if (id == null) continue;
                var stara = u.Foldery.FirstOrDefault(x => x.TryGetValue("id", out var j) && j as string == id);
                if (stara == null || !Equals(Convert.ToString(stara.TryGetValue("v", out var v1) ? v1 : null), Convert.ToString(d.TryGetValue("v", out var v2) ? v2 : null))) pchnij = true;
                long zt = d.TryGetValue("zt", out var z1) && z1 != null ? Convert.ToInt64(z1) : 0;
                lock (Zamek) { var f = Lista.FirstOrDefault(x => x.Id == id); if (f != null && zt > f.ZrodloOd) { f.Zrodlo = d.TryGetValue("z", out var z2) ? z2 as string : null; f.ZrodloOd = zt; zapisz = true; } }
            }
            u.Foldery = nowe;
            if (zapisz) Zapisz();
            if (pchnij) Popchnij();
        }
        // zaproszenie: lustro tylko do wybranych celów; źródło - nigdy do siebie
        internal static bool DlaMnie(Dictionary<string, object> d)
        {
            if (d.TryGetValue("z", out var z) && z as string == Siec.MojeId) return false;
            return !(d.TryGetValue("c", out var c) && c is System.Collections.ArrayList cl && cl.Count > 0 && !cl.OfType<string>().Contains(Siec.MojeId));
        }
        // foldery innych komputerów, których tu jeszcze nie ma (zaproszenia)
        internal static List<(string Id, string Nazwa, Siec.Urz Od)> Zaproszenia()
        {
            var o = Odrzucone(); var l = new List<(string, string, Siec.Urz)>();
            foreach (var u in Siec.WSieci) foreach (var f in u.Foldery)
            {
                var id = f["id"] as string; if (id == null || o.Contains(id) || l.Any(x => x.Item1 == id) || !DlaMnie(f)) continue;
                lock (Zamek) if (Lista.Any(x => x.Id == id)) continue;
                l.Add((id, f["n"] as string ?? "folder", u));
            }
            return l;
        }

        // ---------- spis plików ----------
        static string PlikIndeksu(Folder f) => Path.Combine(Log.Dir, "spis-" + f.Id + ".json");
        internal static Dictionary<string, Wpis> Indeks(Folder f)
        {
            lock (Zamek)
            {
                if (indeksy.TryGetValue(f.Id, out var i)) return i;
                i = new Dictionary<string, Wpis>(StringComparer.OrdinalIgnoreCase);
                try { if (File.Exists(PlikIndeksu(f))) foreach (var w in Siec.Json.Deserialize<List<Wpis>>(File.ReadAllText(PlikIndeksu(f)))) i[w.P] = w; } catch (Exception ex) { Log.Pisz("spis " + f.Nazwa + ": " + ex.Message); }
                indeksy[f.Id] = i; return i;
            }
        }
        static void ZapiszIndeks(Folder f) { List<Wpis> l; lock (Zamek) l = Indeks(f).Values.ToList(); Bezpiecznie(PlikIndeksu(f), Siec.Json.Serialize(l)); }
        internal static void ZapomnijIndeks(Folder f) { lock (Zamek) { indeksy.Remove(f.Id); try { File.Delete(PlikIndeksu(f)); } catch (Exception) { } } }

        static bool Pomin(string rel)
        {
            var n = Path.GetFileName(rel).ToLowerInvariant();
            return rel.StartsWith(".velivo-tmp", StringComparison.OrdinalIgnoreCase) || n.StartsWith("~$") || n.EndsWith(".tmp") || n.EndsWith(".part") || n.EndsWith(".crdownload") || n == "thumbs.db" || n == "desktop.ini";
        }
        // pliki folderu: foldery systemowe ($RECYCLE.BIN, System Volume Information) i bez dostępu pomijane - jeden zły podfolder nie zatrzymuje całości
        static void Zbierz(string d, List<string> l)
        {
            try { l.AddRange(Directory.GetFiles(d)); } catch (Exception) { return; }
            string[] sub; try { sub = Directory.GetDirectories(d); } catch (Exception) { return; }
            foreach (var s in sub)
            {
                try { var a = File.GetAttributes(s); var n = Path.GetFileName(s); if ((a & FileAttributes.System) != 0 && (a & FileAttributes.Hidden) != 0 || n.StartsWith("$") || n.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase) || (a & FileAttributes.ReparsePoint) != 0) continue; } catch (Exception) { continue; }
                Zbierz(s, l);
            }
        }
        // cały dysk albo folder systemowy - nigdy (synchronizowałby wszystko)
        internal static string NiedozwolonyRoot(string p)
        {
            try
            {
                var f = Path.GetFullPath(p).TrimEnd('\\');
                if (f.Length <= 2) return Tr("Wybrano cały dysk ") + f + Tr("\\ – wybierz folder na nim (⋯ → Zmień miejsce), np. ") + f + Tr("\\Velivo Wspólne.");
                foreach (var sp in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.UserProfile })
                    if (string.Equals(f, Environment.GetFolderPath(sp).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return Tr("Folder ") + f + Tr(" jest systemowy – wybierz inny (⋯ → Zmień miejsce).");
            }
            catch (Exception) { }
            return null;
        }
        internal static string Sha(string plik)
        {
            using (var s = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20)) using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }
        static string Pelna(Folder f, string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.Contains("..") || Path.IsPathRooted(rel)) throw new IOException(Tr("zła ścieżka"));
            var root = Path.GetFullPath(f.Sciezka).TrimEnd('\\') + "\\"; var p = Path.GetFullPath(Path.Combine(root, rel.Replace('/', '\\')));
            if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException(Tr("zła ścieżka")); return p;
        }

        // przegląd folderu: nowe / zmienione (SHA-256) / usunięte (wpis „usunięty” z treścią, którą miał); true = coś się zmieniło
        internal static bool Skanuj(Folder f)
        {
            if (!Directory.Exists(f.Sciezka)) { Problemy[f.Id] = Tr("Nie ma folderu ") + f.Sciezka; return false; }
            if (NiedozwolonyRoot(f.Sciezka) is string zly) { Problemy[f.Id] = zly; return false; }
            Problemy.TryRemove(f.Id, out _);
            var idx = Indeks(f); bool zm = false; var jest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var root = Path.GetFullPath(f.Sciezka).TrimEnd('\\') + "\\";
            var pliki = new List<string>(); Zbierz(root, pliki);
            foreach (var pl in pliki)
            {
                var rel = pl.Substring(root.Length).Replace('\\', '/'); if (Pomin(rel)) continue;
                jest.Add(rel);
                try
                {
                    var fi = new FileInfo(pl); if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalSeconds < 3) { jest.Remove(rel); Ponow = true; continue; }   // jeszcze zapisywany - za chwilę (nie za minutę)
                    Wpis w; lock (Zamek) idx.TryGetValue(rel, out w);
                    if (w != null && !w.D && w.S == fi.Length && w.M == fi.LastWriteTimeUtc.Ticks) continue;
                    var h = Sha(pl);
                    lock (Zamek)
                    {
                        if (w == null) idx[rel] = w = new Wpis { P = rel };
                        else if (w.D) w.B = null;   // plik wrócił po usunięciu - nowa treść, bez bazy
                        w.S = fi.Length; w.M = fi.LastWriteTimeUtc.Ticks; w.D = false; w.T = DateTime.UtcNow.Ticks;
                        if (w.H != h) { w.H = h; zm = true; }
                    }
                }
                catch (IOException) { Ponow = true; }   // otwarty w innym programie - za chwilę
                catch (UnauthorizedAccessException) { }
            }
            lock (Zamek)
            {
                foreach (var w in idx.Values) if (!w.D && !jest.Contains(w.P) && !File.Exists(Path.Combine(root, w.P.Replace('/', '\\')))) { w.D = true; w.T = DateTime.UtcNow.Ticks; zm = true; }
                foreach (var k in idx.Values.Where(w => w.D && (DateTime.UtcNow.Ticks - w.T) > TimeSpan.FromDays(60).Ticks).Select(w => w.P).ToList()) idx.Remove(k);   // ślady usunięcia po 60 dniach
            }
            if (zm) { ZapiszIndeks(f); f.Wersja = DateTime.UtcNow.Ticks; }
            return zm;
        }

        // ---------- serwer: spis i pliki dla moich urządzeń ----------
        // pierwszy: czas na pierwsze zapytanie (połączenie zwrotne czeka dłużej); poPierwszym: raz, po pierwszym zapytaniu albo zamknięciu
        internal static void Obsluz(TcpClient c, Action<Dictionary<string, object>> schowek, int pierwszy = 30000, Action poPierwszym = null)
        {
            bool zostaw = false;
            try
            {
                c.NoDelay = true; c.ReceiveTimeout = pierwszy; c.SendTimeout = 60000; var s = c.GetStream();
                if (Velivo.Rdzen.Sesja.Dla(s) == null)
                {
                    c.ReceiveTimeout = 15000;
                    var zn = new byte[4]; for (int o = 0; o < 4;) { int r = s.Read(zn, o, 4 - o); if (r <= 0) return; o += r; }
                    if (zn[0] == 'V' && zn[1] == 'S' && zn[2] == 'J' && zn[3] == '1') { Parowanie.ProsbaPrzezSiec(c, s); return; }   // 📱 nowe urządzenie prosi o dołączenie (w domu albo z internetu) - decyduje właściciel; także komputer bez grupy (pierwszy - po „Tak” tworzy grupę)
                    if (Siec.MacGrupy == null) return;
                    Velivo.Rdzen.Sesja.Serwer(s, Siec.MacGrupy, true); c.ReceiveTimeout = pierwszy;
                }   // 🔐 klucze jednorazowe; połączenie zwrotne ma je już od nawiązania
                Dictionary<string, object> m;
                try { m = Siec.OdbierzJson(s, 16 << 20); } finally { var p = poPierwszym; poPierwszym = null; p?.Invoke(); }   // pierwsze zapytanie: małe (obcy z internetu nie zajmie pamięci)
                c.ReceiveTimeout = 30000; if (!Siec.Swiezy(m)) return;
                var t = m["t"] as string; var kto = m["n"] as string ?? "?";
                if (t == "jestem") { Internet.JestemPrzyszlo(m, s); return; }
                if (t == "ping") { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["id"] = Siec.MojeId }); return; }   // ✅ test „czy z internetu dochodzi się do mnie”   // 🌍 komputer poza domem
                if (t == "zwrotne") { zostaw = true; Internet.ZwrotnePrzyszlo(m, c); return; }
                if (t == "tunel") { zostaw = true; Internet.TunelPrzyszlo(m, c); return; }   // 🔀 pośrednik dla mojego komputera bez własnego portu
                if (t == "schowek") { schowek?.Invoke(m); Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true }); return; }
                if (t == "plik") { c.ReceiveTimeout = 120000; Kopiuj.Przyjmij(m, s); return; }   // 📋 kopiuj na moje urządzenia
                if (t == "foldery") { List<Dictionary<string, object>> l; lock (Zamek) l = Lista.Where(x => !x.Wstrzymany && Directory.Exists(x.Sciezka)).Select(x => new Dictionary<string, object> { ["id"] = x.Id, ["n"] = x.Nazwa }).ToList(); Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["f"] = l }); return; }   // 📱 telefon przegląda moje foldery (te, które są na tym komputerze)
                Folder f; lock (Zamek) f = Lista.FirstOrDefault(x => x.Id == m["f"] as string && !x.Wstrzymany);
                if (f == null || Wstrzymane) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false }); return; }
                if (t == "spis") { List<Wpis> l; lock (Zamek) l = Indeks(f).Values.ToList(); Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["w"] = l, ["brak"] = !Directory.Exists(f.Sciezka) }); return; }
                if (t == "pobierz")
                {
                    var p = Pelna(f, m["p"] as string); long off = Convert.ToInt64(m["o"]);
                    using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
                    {
                        Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["s"] = fs.Length });
                        fs.Position = Math.Min(off, fs.Length);
                        var tr = new Transfer { Folder = f.Nazwa, P = m["p"] as string, Kto = kto, Rozmiar = fs.Length, Zrobione = fs.Position, Wysylam = true }; var key = "w|" + kto + "|" + tr.P;
                        Trwa[key] = tr;
                        try { var b = new byte[1 << 20]; int r; while ((r = fs.Read(b, 0, b.Length)) > 0) { var ch = new byte[r]; Buffer.BlockCopy(b, 0, ch, 0, r); Siec.Wyslij(s, ch); tr.Zrobione += r; } }
                        finally { Trwa.TryRemove(key, out _); }
                    }
                }
            }
            catch (Exception ex) { if (pierwszy == 30000) Log.Pisz("obsługa: " + ex.Message); }   // zwrotne bez zapytania (czas minął) - zwykłe, bez wpisu
            finally { poPierwszym?.Invoke(); if (!zostaw) c.Close(); }
        }

        // ---------- synchronizacja (jeden wątek, po kolei) ----------
        static readonly AutoResetEvent znak = new AutoResetEvent(true);
        internal static void Popchnij() => znak.Set();
        static volatile bool Ponow;   // plik jeszcze zapisywany / zajęty - kolejne sprawdzenie za 4 s
        internal static void Start()
        {
            new Thread(() =>
            {
                Sprzataj();
                while (true)
                {
                    var p = Ponow; Ponow = false; znak.WaitOne(p ? 4000 : 60000); Thread.Sleep(1500);   // zebranie kilku zmian naraz
                    if (Wstrzymane || !Siec.MaKlucz) continue;
                    List<Folder> l; lock (Zamek) l = Lista.Where(x => !x.Wstrzymany).ToList();
                    foreach (var f in l) try { Synchronizuj(f); } catch (Exception ex) { Log.Pisz("sync " + f.Nazwa + ": " + ex.Message); }
                }
            }) { IsBackground = true, Name = "Schowek synchronizacja", Priority = ThreadPriority.BelowNormal }.Start();
        }
        internal static Dictionary<string, Wpis> SpisOd(Siec.Urz u, string fid)
        {
            using (var c = Siec.Polacz(u))
            {
                var s = c.GetStream(); Siec.WyslijJson(s, Siec.Zapytanie("spis", new Dictionary<string, object> { ["f"] = fid }));
                var r = Siec.OdbierzJson(s); if (!(r["ok"] is bool ok && ok)) return null;
                if (r.TryGetValue("brak", out var br) && br is bool bb && bb) throw new BrakZrodla();
                var d = new Dictionary<string, Wpis>(StringComparer.OrdinalIgnoreCase);
                foreach (var w in Siec.Json.ConvertToType<List<Wpis>>(r["w"])) d[w.P] = w;
                return d;
            }
        }

        sealed class BrakZrodla : Exception { }
        static readonly HashSet<string> ostrzezone = new HashSet<string>();
        static void Synchronizuj(Folder f)
        {
            if (Skanuj(f)) Siec.Ogloszenie("zmiana", f.Id, Ogloszenie());
            if (f.Lustro) { if (!f.JestemZrodlem) Lustro(f); return; }   // 🪞 źródło nic nie bierze od celów
            var idx = Indeks(f); bool zm = false; int pobrane = 0; long bajty = 0; var start = DateTime.Now; var od = new HashSet<string>();
            foreach (var u in Siec.WSieci.Where(x => x.Foldery.Any(y => y["id"] as string == f.Id)).ToList())
            {
                Dictionary<string, Wpis> R;
                try { R = SpisOd(u, f.Id); Problemy.TryRemove("pol|" + f.Id + "|" + u.Id, out _); }
                catch (Exception ex) { Log.Pisz(u.Nazwa + " spis: " + ex.Message); Problemy["pol|" + f.Id + "|" + u.Id] = Tr("Nie mogę połączyć się z ") + u.Nazwa + " (" + ex.Message + Tr(") – sprawdź, czy Velivo Schowek ma zgodę w zaporze Windows na ") + u.Nazwa + "."; continue; }   // widoczne, nie tylko w dzienniku
                if (R == null) continue;
                foreach (var r in R.Values.OrderBy(x => x.S))
                {
                    if (Wstrzymane) return;
                    if (Pomin(r.P)) continue;
                    Wpis l; lock (Zamek) idx.TryGetValue(r.P, out l);
                    try
                    {
                        if (r.D)
                        {   // usunięty na tamtym komputerze: usuwam, gdy mam tę samą treść (moja zmiana po usunięciu - zostaje i wróci do niego)
                            if (l != null && !l.D && l.H == r.H && !Aktualny(f, l)) { Ponow = true; continue; }   // plik na dysku zmienił się od ostatniego przeglądu (np. podmieniony nowym) - najpierw przegląd, nigdy kosz według starego spisu
                            if (l != null && !l.D && l.H == r.H) { DoKosza(f, l.P, Tr("usunięty na ") + u.Nazwa); lock (Zamek) { l.D = true; l.T = DateTime.UtcNow.Ticks; } zm = true; Zdarzenie(f, r.P, l.S, u.Nazwa, "kosz", Tr("usunięty na ") + u.Nazwa + Tr(" – w Koszu 30 dni")); }
                            continue;
                        }
                        if (l == null || l.D)
                        {
                            if (l != null && l.D && l.H == r.H) continue;   // ja usunąłem tę treść - tamten usunie u siebie
                            if (Pobierz(f, u, r, r.P)) { zm = true; pobrane++; bajty += r.S; od.Add(u.Nazwa); }
                            continue;
                        }
                        if (l.H == r.H) { if (l.B != r.H) { lock (Zamek) l.B = r.H; zm = true; } continue; }
                        if (l.H == l.B && !Aktualny(f, l)) { Ponow = true; continue; }   // zmieniony tutaj po przeglądzie - nie nadpisuję według starego spisu
                        if (l.H == l.B) { if (Pobierz(f, u, r, r.P)) { zm = true; pobrane++; bajty += r.S; od.Add(u.Nazwa); } continue; }   // ja bez zmian - nowsza treść z tamtego
                        if (r.H == l.B) continue;   // tamten bez zmian - pobierze moją
                        // ⚠ zmieniony na obu (albo pierwsze łączenie różnych plików): nowszy zostaje pod nazwą, starszy jako kopia z nazwą komputera - obie strony liczą tak samo
                        bool tamtenWygrywa = r.M > l.M || r.M == l.M && string.CompareOrdinal(u.Id, Siec.MojeId) > 0;
                        if (tamtenWygrywa)
                        {
                            var kopia = NazwaKonfliktu(l.P, Siec.MojaNazwa, l.M);
                            var src = Pelna(f, l.P); var dst = Pelna(f, kopia); Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Move(src, dst);
                            lock (Zamek) { idx.Remove(l.P); var fi = new FileInfo(dst); idx[kopia] = new Wpis { P = kopia, H = l.H, S = fi.Length, M = fi.LastWriteTimeUtc.Ticks, T = DateTime.UtcNow.Ticks }; }
                            if (Pobierz(f, u, r, r.P)) { zm = true; pobrane++; bajty += r.S; }
                            Dymek?.Invoke("⚠ " + Path.GetFileName(r.P) + Tr(" zmieniony na 2 komputerach"), Tr("Zostały obie wersje: nowsza z ") + u.Nazwa + Tr(" i Twoja jako „") + Path.GetFileName(kopia) + "”.");
                            Zdarzenie(f, r.P, r.S, Siec.MojaNazwa + Tr(" i ") + u.Nazwa, "konflikt", Tr("zmieniony na 2 komputerach – obie wersje zostały"));
                        }
                    }
                    catch (Exception ex) { Log.Pisz(f.Nazwa + "/" + r.P + ": " + ex.Message); }
                }
            }
            if (zm) { ZapiszIndeks(f); Siec.Ogloszenie("zmiana", f.Id, Ogloszenie()); }
            if (pobrane > 0)
            {
                var czas = DateTime.Now - start;
                Dymek?.Invoke(Tr("✅ Zsynchronizowane – ") + f.Nazwa, (pobrane == 1 ? Tr("1 plik") : pobrane + Tr(" plików")) + " (" + Wielkosc(bajty) + Tr(") z ") + string.Join(", ", od) + " · " + (czas.TotalMinutes >= 1 ? (int)czas.TotalMinutes + " min " : "") + czas.Seconds + " s");
            }
        }
        // 🪞 cel lustra: dokładnie jak źródło - nowe i zmienione ze źródła, przeniesione u siebie (ta sama suma), czego nie ma w źródle - do Kosza; zmiana zrobiona tutaj - cofnięta (wersja w Koszu)
        static void Lustro(Folder f)
        {
            var u = Siec.WSieci.FirstOrDefault(x => x.Id == f.Zrodlo && x.Foldery.Any(y => y["id"] as string == f.Id));
            if (u == null) return;   // źródło wyłączone - kopia zostaje, dogoni po jego powrocie
            Dictionary<string, Wpis> R;
            try { R = SpisOd(u, f.Id); Problemy.TryRemove("pol|" + f.Id + "|" + u.Id, out _); }
            catch (BrakZrodla) { Ostrzez(f, u, Tr("na ") + u.Nazwa + Tr(" nie ma folderu „") + f.Nazwa + Tr("” (dysk odłączony?)")); return; }
            catch (Exception ex) { Log.Pisz(u.Nazwa + " spis: " + ex.Message); Problemy["pol|" + f.Id + "|" + u.Id] = Tr("Nie mogę połączyć się ze źródłem ") + u.Nazwa + " (" + ex.Message + ")."; return; }
            if (R == null) return;
            var idx = Indeks(f); var zrodlo = R.Values.Where(r => !r.D && !Pomin(r.P)).ToList();
            List<Wpis> moje; lock (Zamek) moje = idx.Values.Where(w => !w.D).ToList();
            if (zrodlo.Count == 0 && moje.Count > 0) { Ostrzez(f, u, Tr("folder „") + f.Nazwa + Tr("” na ") + u.Nazwa + Tr(" jest pusty")); return; }   // pusty dysk zamiast prawdziwego - nie kasuję kopii
            lock (ostrzezone) ostrzezone.Remove(f.Id); Problemy.TryRemove("lustro|" + f.Id, out _);
            int nowe = 0, zmienione = 0, kosz = 0; var cofniete = new List<string>(); var start = DateTime.Now; bool zm = false;
            var wR = new Dictionary<string, Wpis>(StringComparer.OrdinalIgnoreCase); foreach (var r in zrodlo) wR[r.P] = r;
            foreach (var r in zrodlo.OrderBy(x => x.S))
            {
                if (Wstrzymane || f.Wstrzymany) return;
                Wpis l; lock (Zamek) idx.TryGetValue(r.P, out l);
                if (l != null && !l.D && l.H == r.H) { if (l.B != r.H) { lock (Zamek) l.B = r.H; zm = true; } continue; }
                try
                {
                    // przeniesiony / przemianowany w źródle: ta sama treść jest tu pod nazwą, której w źródle już nie ma - przenoszę, bez pobierania
                    Wpis m; lock (Zamek) m = idx.Values.FirstOrDefault(w => !w.D && w.H == r.H && !(wR.TryGetValue(w.P, out var x) && x.H == w.H));
                    if (m != null && (l == null || l.D) && File.Exists(Pelna(f, m.P)))
                    {
                        var dst = Pelna(f, r.P); Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Move(Pelna(f, m.P), dst);
                        lock (Zamek) { m.D = true; m.T = DateTime.UtcNow.Ticks; var fi = new FileInfo(dst); idx[r.P] = new Wpis { P = r.P, H = r.H, B = r.H, S = fi.Length, M = fi.LastWriteTimeUtc.Ticks, T = DateTime.UtcNow.Ticks }; }
                        zm = true; zmienione++; Zdarzenie(f, r.P, r.S, u.Nazwa, "ok", Tr("przeniesiony jak w źródle (") + m.P + " → " + r.P + ")"); continue;
                    }
                    bool tutaj = l != null && !l.D && l.B != null && l.H != l.B;   // zmieniony na tym komputerze - lustro cofa
                    bool byl = l != null && !l.D;
                    if (Pobierz(f, u, r, r.P)) { zm = true; if (tutaj) cofniete.Add(r.P); else if (byl) zmienione++; else nowe++; }
                }
                catch (Exception ex) { Log.Pisz(f.Nazwa + "/" + r.P + ": " + ex.Message); }
            }
            // czego nie ma w źródle - do Kosza tego komputera
            lock (Zamek) moje = idx.Values.Where(w => !w.D && !wR.ContainsKey(w.P)).ToList();
            foreach (var w in moje)
                try { DoKosza(f, w.P, Tr("nie ma go w źródle (") + u.Nazwa + ")"); lock (Zamek) { w.D = true; w.T = DateTime.UtcNow.Ticks; } zm = true; kosz++; Zdarzenie(f, w.P, w.S, u.Nazwa, "kosz", Tr("nie ma go w źródle – w Koszu 30 dni")); }
                catch (Exception ex) { Log.Pisz(f.Nazwa + "/" + w.P + Tr(" do kosza: ") + ex.Message); }
            if (zm) { ZapiszIndeks(f); f.Wersja = DateTime.UtcNow.Ticks; }
            f.Ostatnio = DateTime.UtcNow.Ticks; Zapisz();
            foreach (var c in cofniete.Take(3)) Dymek?.Invoke(Tr("↩ Zmiana w kopii cofnięta"), "„" + Path.GetFileName(c) + Tr("” zmieniony na tym komputerze – lustro przywróciło wersję z ") + u.Nazwa + Tr(". Twoja wersja jest w Koszu."));
            if (nowe + zmienione + kosz + cofniete.Count > 0)
            {
                var czas = DateTime.Now - start; var cz = new List<string>();
                if (nowe > 0) cz.Add(nowe + (nowe == 1 ? Tr(" nowy") : Tr(" nowe"))); if (zmienione + cofniete.Count > 0) cz.Add((zmienione + cofniete.Count) + Tr(" zmienione")); if (kosz > 0) cz.Add(kosz + Tr(" do Kosza"));
                Dymek?.Invoke(Tr("🪞 Zaktualizowano zgodnie ze źródłem"), f.Nazwa + Tr(" (z ") + u.Nazwa + "): " + string.Join(", ", cz) + (kosz >= 100 ? Tr(" – usunięte w źródle, w Koszu 30 dni") : "") + " · " + (czas.TotalMinutes >= 1 ? (int)czas.TotalMinutes + " min " : "") + czas.Seconds + " s");
            }
        }
        static void Ostrzez(Folder f, Siec.Urz u, string co)
        {
            Problemy["lustro|" + f.Id] = Tr("Źródło niedostępne – ") + co + Tr(". Lustro wstrzymane, kopia zostaje.");
            bool nowe; lock (ostrzezone) nowe = ostrzezone.Add(f.Id);
            if (nowe) Dymek?.Invoke(Tr("⚠ Źródło puste albo niedostępne – lustro wstrzymane"), u.Nazwa + ": " + co + Tr(". Kopia zostaje bez zmian."));
        }
        static string NazwaKonfliktu(string p, string kto, long m)
        {
            var d = Path.GetDirectoryName(p.Replace('/', '\\')); var n = Path.GetFileNameWithoutExtension(p) + " (" + kto + " " + new DateTime(m, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH-mm") + ")" + Path.GetExtension(p);
            return (string.IsNullOrEmpty(d) ? n : Path.Combine(d, n)).Replace('\\', '/');
        }

        // pobranie: kawałki do .velivo-tmp (wznawianie), sprawdzenie SHA-256, stara treść do Kosza, potem podmiana
        static bool Pobierz(Folder f, Siec.Urz u, Wpis r, string cel)
        {
            var dst = Pelna(f, cel);
            try { var dr = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(f.Sciezka))); if (dr.AvailableFreeSpace - r.S < (2L << 30)) { Problemy["miejsce|" + f.Id] = Tr("Brakuje ") + Wielkosc(r.S + (2L << 30) - dr.AvailableFreeSpace) + " na " + dr.Name + Tr(" – pobieranie wstrzymane (zostawiam 2 GB wolnego)."); Dymek?.Invoke(Tr("💽 Za mało miejsca na ") + dr.Name, Problemy["miejsce|" + f.Id]); return false; } }
            catch (Exception) { }
            Problemy.TryRemove("miejsce|" + f.Id, out _);
            var tmpDir = Path.Combine(Path.GetFullPath(f.Sciezka), ".velivo-tmp");
            var di = Directory.CreateDirectory(tmpDir); di.Attributes |= FileAttributes.Hidden;
            var tmp = Path.Combine(tmpDir, r.H + ".part");
            var tr = new Transfer { Folder = f.Nazwa, P = cel, Kto = u.Nazwa, Rozmiar = r.S }; var key = "p|" + f.Id + "|" + cel; Trwa[key] = tr; Pracuje = true;
            try
            {
                using (var c = Siec.Polacz(u))
                {
                    var s = c.GetStream(); long off = File.Exists(tmp) ? new FileInfo(tmp).Length : 0; if (off > r.S) { File.Delete(tmp); off = 0; }
                    Siec.WyslijJson(s, Siec.Zapytanie("pobierz", new Dictionary<string, object> { ["f"] = f.Id, ["p"] = r.P, ["o"] = off }));
                    var h = Siec.OdbierzJson(s); if (!(h["ok"] is bool ok && ok)) return false;
                    long size = Convert.ToInt64(h["s"]); tr.Rozmiar = size; tr.Zrobione = off;
                    using (var fs = new FileStream(tmp, FileMode.Append, FileAccess.Write, FileShare.None, 1 << 20))
                        while (tr.Zrobione < size) { var ch = Siec.Odbierz(s); fs.Write(ch, 0, ch.Length); tr.Zrobione += ch.Length; if (Wstrzymane) return false; }
                }
                if (Sha(tmp) != r.H) { File.Delete(tmp); Log.Pisz(cel + ": suma się nie zgadza (zmienił się w trakcie) - następnym razem"); return false; }
                if (File.Exists(dst)) DoKosza(f, cel, "poprzednia wersja");
                Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Move(tmp, dst);
                File.SetLastWriteTimeUtc(dst, new DateTime(r.M, DateTimeKind.Utc));
                var fi = new FileInfo(dst);
                lock (Zamek) Indeks(f)[cel] = new Wpis { P = cel, H = r.H, B = r.H, S = fi.Length, M = fi.LastWriteTimeUtc.Ticks, T = DateTime.UtcNow.Ticks };
                Zdarzenie(f, cel, r.S, u.Nazwa, "ok", "pobrany z " + u.Nazwa);
                return true;
            }
            catch (Exception ex) { Log.Pisz("pobieranie " + cel + " z " + u.Nazwa + ": " + ex.Message + " (wznowię od miejsca przerwania)"); return false; }
            finally { Trwa.TryRemove(key, out _); Pracuje = !Trwa.IsEmpty; }
        }

        // 🗑 Kosz Velivo: usunięte i nadpisane pliki 30 dni (kosz\<folder>\<data>\ścieżka)
        static void DoKosza(Folder f, string rel, string powod)
        {
            var src = Pelna(f, rel); if (!File.Exists(src)) return;
            var dst = Path.Combine(KoszDir, Bezpieczna(f.Nazwa), DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"), rel.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (string.Equals(Path.GetPathRoot(Path.GetFullPath(src)), Path.GetPathRoot(Path.GetFullPath(dst)), StringComparison.OrdinalIgnoreCase)) File.Move(src, dst); else { File.Copy(src, dst, true); File.Delete(src); }
            Log.Pisz("kosz: " + f.Nazwa + "/" + rel + " – " + powod);
        }
        // spis zgadza się z plikiem na dysku (rozmiar i czas zapisu jak przy ostatnim przeglądzie)
        static bool Aktualny(Folder f, Wpis l) { try { var fi = new FileInfo(Pelna(f, l.P)); return fi.Exists && fi.Length == l.S && fi.LastWriteTimeUtc.Ticks == l.M; } catch (Exception) { return false; } }
        static string Bezpieczna(string n) { foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return n; }
        static void Sprzataj()
        {
            try { if (Directory.Exists(KoszDir)) foreach (var d in Directory.GetDirectories(KoszDir)) foreach (var t in Directory.GetDirectories(d)) if ((DateTime.Now - Directory.GetCreationTime(t)).TotalDays > 30) Directory.Delete(t, true); } catch (Exception) { }
        }

        internal static void Zdarzenie(Folder f, string plik, long rozmiar, string skad, string stan, string opis)
        { Ostatnie.Enqueue(new Zd { Folder = f.Nazwa, Plik = plik, Rozmiar = rozmiar, Skad = skad, Stan = stan }); while (Ostatnie.Count > 200) Ostatnie.TryDequeue(out _); Log.Pisz(f.Nazwa + "/" + plik + ": " + opis); }
        internal static string Wielkosc(long b) => b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0") + " GB" : b >= 1L << 20 ? (b / 1048576.0).ToString("0.0") + " MB" : (b / 1024.0).ToString("0") + " KB";

        // 🪞 przyjęcie lustra: co dojdzie ze źródła i co pójdzie do Kosza (tego nie ma w źródle)
        internal static string PodsumowanieLustra(Folder f, Siec.Urz u)
        {
            var R = SpisOd(u, f.Id) ?? throw new IOException(u.Nazwa + Tr(" nie udostępnia już tego folderu"));
            var idx = Indeks(f); if (Directory.Exists(f.Sciezka)) Skanuj(f);
            int nowe = 0, inne = 0, kosz; long b = 0;
            foreach (var r in R.Values.Where(x => !x.D)) { Wpis l; lock (Zamek) idx.TryGetValue(r.P, out l); if (l == null || l.D) { nowe++; b += r.S; } else if (l.H != r.H) { inne++; b += r.S; } }
            lock (Zamek) kosz = idx.Values.Count(x => !x.D && !(R.TryGetValue(x.P, out var r3) && !r3.D));
            return Tr("Źródło: ") + u.Nazwa + Tr(" (prawda). Ten folder będzie jego dokładną kopią.\n\nDojdzie ze źródła: ") + nowe + Tr(" plików") + (inne > 0 ? Tr(", zmieni się ") + inne : "") + " (" + Wielkosc(b) + ").\n" +
                (kosz > 0 ? Tr("Do Kosza tego komputera (nie ma ich w źródle): ") + kosz + Tr(" plików – 30 dni, można przywrócić.\n") : Tr("Nic nie pójdzie do Kosza.\n"));
        }
        // 🤝 pierwsze łączenie: co się stanie - nic nie jest kasowane
        internal static string Podsumowanie(Folder f, Siec.Urz u)
        {
            var R = SpisOd(u, f.Id) ?? throw new IOException(u.Nazwa + Tr(" nie udostępnia już tego folderu"));
            var idx = Indeks(f); if (Directory.Exists(f.Sciezka)) Skanuj(f);
            int nowe = 0, rozne = 0, takie = 0; long b = 0;
            foreach (var r in R.Values.Where(x => !x.D))
            {
                Wpis l; lock (Zamek) idx.TryGetValue(r.P, out l);
                if (l == null || l.D) { nowe++; b += r.S; } else if (l.H == r.H) takie++; else rozne++;
            }
            int moje; lock (Zamek) moje = idx.Values.Count(x => !x.D && !R.ContainsKey(x.P));
            return Tr("Dojdzie z ") + u.Nazwa + ": " + nowe + Tr(" plików (") + Wielkosc(b) + ").\n" + (moje > 0 ? Tr("Twoje pliki, których tam nie ma, pójdą do pozostałych komputerów: ") + moje + ".\n" : "") +
                (takie > 0 ? Tr("Takie same po obu stronach (bez przesyłania): ") + takie + ".\n" : "") + (rozne > 0 ? Tr("Różne o tej samej nazwie: ") + rozne + Tr(" – zostaną obie wersje.\n") : "") + Tr("\nNic nie zostanie usunięte.");
        }
    }
}
