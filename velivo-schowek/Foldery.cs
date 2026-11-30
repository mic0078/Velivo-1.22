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
    sealed class Folder { public string Id, Nazwa, Sciezka; public bool Wstrzymany; }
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
        internal static List<Dictionary<string, object>> Ogloszenie() { lock (Zamek) return Lista.Where(f => !f.Wstrzymany).Select(f => new Dictionary<string, object> { ["id"] = f.Id, ["n"] = f.Nazwa }).ToList(); }
        // foldery innych komputerów, których tu jeszcze nie ma (zaproszenia)
        internal static List<(string Id, string Nazwa, Siec.Urz Od)> Zaproszenia()
        {
            var o = Odrzucone(); var l = new List<(string, string, Siec.Urz)>();
            foreach (var u in Siec.WSieci) foreach (var f in u.Foldery)
            {
                var id = f["id"] as string; if (id == null || o.Contains(id) || l.Any(x => x.Item1 == id)) continue;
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
                if (f.Length <= 2) return "Wybrano cały dysk " + f + "\\ – wybierz folder na nim (⋯ → Zmień miejsce), np. " + f + "\\Velivo Wspólne.";
                foreach (var sp in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.UserProfile })
                    if (string.Equals(f, Environment.GetFolderPath(sp).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return "Folder " + f + " jest systemowy – wybierz inny (⋯ → Zmień miejsce).";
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
            if (string.IsNullOrEmpty(rel) || rel.Contains("..") || Path.IsPathRooted(rel)) throw new IOException("zła ścieżka");
            var root = Path.GetFullPath(f.Sciezka).TrimEnd('\\') + "\\"; var p = Path.GetFullPath(Path.Combine(root, rel.Replace('/', '\\')));
            if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException("zła ścieżka"); return p;
        }

        // przegląd folderu: nowe / zmienione (SHA-256) / usunięte (wpis „usunięty” z treścią, którą miał); true = coś się zmieniło
        internal static bool Skanuj(Folder f)
        {
            if (!Directory.Exists(f.Sciezka)) { Problemy[f.Id] = "Nie ma folderu " + f.Sciezka; return false; }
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
                    var fi = new FileInfo(pl); if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalSeconds < 3) { jest.Remove(rel); continue; }   // jeszcze zapisywany - następnym razem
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
                catch (IOException) { }   // otwarty w innym programie - następnym razem
                catch (UnauthorizedAccessException) { }
            }
            lock (Zamek)
            {
                foreach (var w in idx.Values) if (!w.D && !jest.Contains(w.P) && !File.Exists(Path.Combine(root, w.P.Replace('/', '\\')))) { w.D = true; w.T = DateTime.UtcNow.Ticks; zm = true; }
                foreach (var k in idx.Values.Where(w => w.D && (DateTime.UtcNow.Ticks - w.T) > TimeSpan.FromDays(60).Ticks).Select(w => w.P).ToList()) idx.Remove(k);   // ślady usunięcia po 60 dniach
            }
            if (zm) ZapiszIndeks(f);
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
                Dictionary<string, object> m;
                try { m = Siec.OdbierzJson(s, 16 << 20); } finally { var p = poPierwszym; poPierwszym = null; p?.Invoke(); }   // pierwsze zapytanie: małe (obcy z internetu nie zajmie pamięci)
                c.ReceiveTimeout = 30000; if (!Siec.Swiezy(m)) return;
                var t = m["t"] as string; var kto = m["n"] as string ?? "?";
                if (t == "jestem") { Internet.JestemPrzyszlo(m, s); return; }   // 🌍 komputer poza domem
                if (t == "zwrotne") { zostaw = true; Internet.ZwrotnePrzyszlo(m, c); return; }
                if (t == "schowek") { schowek?.Invoke(m); Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true }); return; }
                if (t == "plik") { c.ReceiveTimeout = 120000; Kopiuj.Przyjmij(m, s); return; }   // 📋 kopiuj na moje urządzenia
                Folder f; lock (Zamek) f = Lista.FirstOrDefault(x => x.Id == m["f"] as string && !x.Wstrzymany);
                if (f == null || Wstrzymane) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false }); return; }
                if (t == "spis") { List<Wpis> l; lock (Zamek) l = Indeks(f).Values.ToList(); Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["w"] = l }); return; }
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
        internal static void Start()
        {
            new Thread(() =>
            {
                Sprzataj();
                while (true)
                {
                    znak.WaitOne(60000); Thread.Sleep(1500);   // zebranie kilku zmian naraz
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
                var d = new Dictionary<string, Wpis>(StringComparer.OrdinalIgnoreCase);
                foreach (var w in Siec.Json.ConvertToType<List<Wpis>>(r["w"])) d[w.P] = w;
                return d;
            }
        }

        static void Synchronizuj(Folder f)
        {
            if (Skanuj(f)) Siec.Ogloszenie("zmiana", f.Id, Ogloszenie());
            var idx = Indeks(f); bool zm = false; int pobrane = 0; long bajty = 0; var start = DateTime.Now; var od = new HashSet<string>();
            foreach (var u in Siec.WSieci.Where(x => x.Foldery.Any(y => y["id"] as string == f.Id)).ToList())
            {
                Dictionary<string, Wpis> R;
                try { R = SpisOd(u, f.Id); Problemy.TryRemove("pol|" + f.Id + "|" + u.Id, out _); }
                catch (Exception ex) { Log.Pisz(u.Nazwa + " spis: " + ex.Message); Problemy["pol|" + f.Id + "|" + u.Id] = "Nie mogę połączyć się z " + u.Nazwa + " (" + ex.Message + ") – sprawdź, czy Velivo Schowek ma zgodę w zaporze Windows na " + u.Nazwa + "."; continue; }   // widoczne, nie tylko w dzienniku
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
                            if (l != null && !l.D && l.H == r.H) { DoKosza(f, l.P, "usunięty na " + u.Nazwa); lock (Zamek) { l.D = true; l.T = DateTime.UtcNow.Ticks; } zm = true; Zdarzenie(f, r.P, l.S, u.Nazwa, "kosz", "usunięty na " + u.Nazwa + " – w Koszu 30 dni"); }
                            continue;
                        }
                        if (l == null || l.D)
                        {
                            if (l != null && l.D && l.H == r.H) continue;   // ja usunąłem tę treść - tamten usunie u siebie
                            if (Pobierz(f, u, r, r.P)) { zm = true; pobrane++; bajty += r.S; od.Add(u.Nazwa); }
                            continue;
                        }
                        if (l.H == r.H) { if (l.B != r.H) { lock (Zamek) l.B = r.H; zm = true; } continue; }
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
                            Dymek?.Invoke("⚠ " + Path.GetFileName(r.P) + " zmieniony na 2 komputerach", "Zostały obie wersje: nowsza z " + u.Nazwa + " i Twoja jako „" + Path.GetFileName(kopia) + "”.");
                            Zdarzenie(f, r.P, r.S, Siec.MojaNazwa + " i " + u.Nazwa, "konflikt", "zmieniony na 2 komputerach – obie wersje zostały");
                        }
                    }
                    catch (Exception ex) { Log.Pisz(f.Nazwa + "/" + r.P + ": " + ex.Message); }
                }
            }
            if (zm) { ZapiszIndeks(f); Siec.Ogloszenie("zmiana", f.Id, Ogloszenie()); }
            if (pobrane > 0)
            {
                var czas = DateTime.Now - start;
                Dymek?.Invoke("✅ Zsynchronizowane – " + f.Nazwa, (pobrane == 1 ? "1 plik" : pobrane + " plików") + " (" + Wielkosc(bajty) + ") z " + string.Join(", ", od) + " · " + (czas.TotalMinutes >= 1 ? (int)czas.TotalMinutes + " min " : "") + czas.Seconds + " s");
            }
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
            try { var dr = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(f.Sciezka))); if (dr.AvailableFreeSpace - r.S < (2L << 30)) { Problemy["miejsce|" + f.Id] = "Brakuje " + Wielkosc(r.S + (2L << 30) - dr.AvailableFreeSpace) + " na " + dr.Name + " – pobieranie wstrzymane (zostawiam 2 GB wolnego)."; Dymek?.Invoke("💽 Za mało miejsca na " + dr.Name, Problemy["miejsce|" + f.Id]); return false; } }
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
        static string Bezpieczna(string n) { foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return n; }
        static void Sprzataj()
        {
            try { if (Directory.Exists(KoszDir)) foreach (var d in Directory.GetDirectories(KoszDir)) foreach (var t in Directory.GetDirectories(d)) if ((DateTime.Now - Directory.GetCreationTime(t)).TotalDays > 30) Directory.Delete(t, true); } catch (Exception) { }
        }

        internal static void Zdarzenie(Folder f, string plik, long rozmiar, string skad, string stan, string opis)
        { Ostatnie.Enqueue(new Zd { Folder = f.Nazwa, Plik = plik, Rozmiar = rozmiar, Skad = skad, Stan = stan }); while (Ostatnie.Count > 200) Ostatnie.TryDequeue(out _); Log.Pisz(f.Nazwa + "/" + plik + ": " + opis); }
        internal static string Wielkosc(long b) => b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0") + " GB" : b >= 1L << 20 ? (b / 1048576.0).ToString("0.0") + " MB" : (b / 1024.0).ToString("0") + " KB";

        // 🤝 pierwsze łączenie: co się stanie - nic nie jest kasowane
        internal static string Podsumowanie(Folder f, Siec.Urz u)
        {
            var R = SpisOd(u, f.Id) ?? throw new IOException(u.Nazwa + " nie udostępnia już tego folderu");
            var idx = Indeks(f); if (Directory.Exists(f.Sciezka)) Skanuj(f);
            int nowe = 0, rozne = 0, takie = 0; long b = 0;
            foreach (var r in R.Values.Where(x => !x.D))
            {
                Wpis l; lock (Zamek) idx.TryGetValue(r.P, out l);
                if (l == null || l.D) { nowe++; b += r.S; } else if (l.H == r.H) takie++; else rozne++;
            }
            int moje; lock (Zamek) moje = idx.Values.Count(x => !x.D && !R.ContainsKey(x.P));
            return "Dojdzie z " + u.Nazwa + ": " + nowe + " plików (" + Wielkosc(b) + ").\n" + (moje > 0 ? "Twoje pliki, których tam nie ma, pójdą do pozostałych komputerów: " + moje + ".\n" : "") +
                (takie > 0 ? "Takie same po obu stronach (bez przesyłania): " + takie + ".\n" : "") + (rozne > 0 ? "Różne o tej samej nazwie: " + rozne + " – zostaną obie wersje.\n" : "") + "\nNic nie zostanie usunięte.";
        }
    }
}
