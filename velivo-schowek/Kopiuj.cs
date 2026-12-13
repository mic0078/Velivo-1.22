using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Windows;

namespace VelivoSchowek
{
    // 📋 „kopiuj na moje urządzenia” (Eksplorator, okno): plik albo folder do każdego mojego komputera w sieci - bez limitu wielkości (kawałki po 1 MB, jak foldery).
    // U odbiorcy: Pobrane\Velivo Schowek\<nazwa>, wpis w historii schowka i (ustawienie „od razu”) w schowku Windows jako plik - Ctrl+V wkleja plik.
    static class Kopiuj
    {
        internal static string Kolejka => Path.Combine(Log.Dir, "do-wyslania");
        internal static string Odbior => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Velivo Schowek");
        static readonly object zamek = new object();
        internal static readonly System.Collections.Concurrent.ConcurrentQueue<Tuple<string, string, bool>> Gotowe = new System.Collections.Concurrent.ConcurrentQueue<Tuple<string, string, bool>>();   // (nazwa, komputery, udane) - pod strefą w oknie

        // Eksplorator (osobny krótki proces): ścieżka do kolejki - wysyła działający program
        internal static void DoKolejki(string p) { Directory.CreateDirectory(Kolejka); File.WriteAllText(Path.Combine(Kolejka, DateTime.UtcNow.Ticks + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".txt"), p); }

        // działający program: kolejka po kolei (czeka do 30 s, aż widać moje komputery - zaraz po starcie)
        internal static void Wykonaj()
        {
            new Thread(() =>
            {
                lock (zamek)
                {
                    string[] pl; try { pl = Directory.Exists(Kolejka) ? Directory.GetFiles(Kolejka, "*.txt").OrderBy(x => x).ToArray() : new string[0]; } catch (Exception) { return; }
                    if (pl.Length == 0) return;
                    for (int i = 0; i < 30 && !Siec.WSieci.Any(); i++) Thread.Sleep(1000);
                    foreach (var f in pl) { string p; try { p = File.ReadAllText(f).Trim(); File.Delete(f); } catch (Exception) { continue; } Wyslij(p); }
                }
            }) { IsBackground = true, Name = "Schowek kopiuj" }.Start();
        }

        internal static void Wyslij(string src)
        {
            var cele = Siec.WSieci.ToList();
            if (cele.Count == 0) { Foldery.Dymek?.Invoke(Tr("⚠ Nie wysłano „") + Path.GetFileName(src.TrimEnd('\\')) + "”", Tr("Żaden z moich komputerów nie jest teraz w sieci.")); return; }
            var pliki = new List<(string Pelna, string Rel)>();
            if (Directory.Exists(src)) { var root = Path.GetFullPath(src).TrimEnd('\\'); var nazwa = Path.GetFileName(root); foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) pliki.Add((f, nazwa + "/" + f.Substring(root.Length + 1).Replace('\\', '/'))); }
            else if (File.Exists(src)) pliki.Add((src, Path.GetFileName(src)));
            if (pliki.Count == 0) return;
            long razem = pliki.Sum(x => new FileInfo(x.Pelna).Length); var start = DateTime.Now; var ok = new List<string>(); var zle = new List<string>();
            System.Threading.Tasks.Parallel.ForEach(cele, u =>   // każdy komputer naraz
            {
                try { foreach (var (p, rel) in pliki) Jeden(u, p, rel, pliki.Count == 1 || rel == pliki[0].Rel); lock (ok) ok.Add(u.Nazwa); }
                catch (Exception ex) { lock (ok) zle.Add(u.Nazwa + " (" + ex.Message + ")"); Log.Pisz("kopiuj do " + u.Nazwa + ": " + ex.Message); }
            });
            Gotowe.Enqueue(Tuple.Create(Path.GetFileName(src.TrimEnd('\\')), string.Join(", ", ok.Count > 0 ? ok : zle), ok.Count > 0)); while (Gotowe.Count > 20) Gotowe.TryDequeue(out _);
            var co = Path.GetFileName(src.TrimEnd('\\')); var czas = DateTime.Now - start;
            if (ok.Count > 0) Foldery.Dymek?.Invoke(Tr("✅ Skopiowano na moje urządzenia: ") + co, Foldery.Wielkosc(razem) + " → " + string.Join(", ", ok) + " · " + (czas.TotalMinutes >= 1 ? (int)czas.TotalMinutes + " min " : "") + czas.Seconds + " s" + (zle.Count > 0 ? Tr(" · nie udało się: ") + string.Join(", ", zle) : ""));
            else Foldery.Dymek?.Invoke(Tr("⚠ Nie wysłano „") + co + "”", string.Join(", ", zle));
        }

        // jeden plik do jednego komputera: nagłówek, kawałki po 1 MB, potwierdzenie (odbiorca sprawdza wielkość)
        static void Jeden(Siec.Urz u, string p, string rel, bool pierwszy)
        {
            using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
            using (var c = Siec.Polacz(u))
            {
                c.SendTimeout = 60000; var s = c.GetStream();
                Siec.WyslijJson(s, Siec.Zapytanie("plik", new Dictionary<string, object> { ["p"] = rel, ["s"] = fs.Length, ["pierwszy"] = pierwszy }));
                var tr = new Transfer { Folder = "Schowek", P = rel, Kto = u.Nazwa, Rozmiar = fs.Length, Wysylam = true }; var key = "k|" + u.Id + "|" + rel; Foldery.Trwa[key] = tr; Foldery.Pracuje = true;
                try
                {
                    var b = new byte[1 << 20]; int r; while ((r = fs.Read(b, 0, b.Length)) > 0) { var ch = new byte[r]; Buffer.BlockCopy(b, 0, ch, 0, r); Siec.Wyslij(s, ch); tr.Zrobione += r; }
                    var odp = Siec.OdbierzJson(s); if (!(odp["ok"] is bool ok && ok)) throw new IOException(odp.TryGetValue("e", out var e) ? e as string : "odmowa");
                }
                finally { Foldery.Trwa.TryRemove(key, out _); Foldery.Pracuje = !Foldery.Trwa.IsEmpty; }
            }
        }

        // odbiór (wątek sieci): do Pobrane\Velivo Schowek, nazwa wolna („ (2)”), potem historia i schowek;
        // z „f” (📱 telefon: przytrzymanie komputera) - do mojego wspólnego folderu o tym id, który sam rozsyła plik na inne moje komputery
        internal static void Przyjmij(Dictionary<string, object> m, Stream s)
        {
            var rel = (m["p"] as string ?? "").Replace('\\', '/'); long size = Convert.ToInt64(m["s"]); var kto = m["n"] as string ?? "?";
            Folder fol = null;
            if (m.TryGetValue("f", out var fo) && fo is string fid && fid.Length > 0)
            {
                lock (Foldery.Zamek) fol = Foldery.Lista.FirstOrDefault(x => x.Id == fid && !x.Wstrzymany);
                if (fol == null || Foldery.Wstrzymane || !Directory.Exists(fol.Sciezka)) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("wspólny folder jest niedostępny na tym komputerze (usunięty, wstrzymany albo odłączony dysk)") }); return; }
            }
            var baza = Path.GetFullPath(fol != null ? fol.Sciezka : Odbior).TrimEnd('\\');
            if (rel.Length == 0 || rel.Contains("..") || Path.IsPathRooted(rel)) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("zła nazwa") }); return; }
            var dst = Path.GetFullPath(Path.Combine(baza, rel.Replace('/', '\\')));
            if (!dst.StartsWith(baza + "\\", StringComparison.OrdinalIgnoreCase)) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("zła nazwa") }); return; }
            try { var dr = new DriveInfo(Path.GetPathRoot(baza)); if (dr.AvailableFreeSpace - size < (2L << 30)) { Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("za mało miejsca na ") + dr.Name }); return; } } catch (Exception) { }
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (m.TryGetValue("pierwszy", out var pw) && pw is bool b1 && b1 && rel.IndexOf('/') < 0) { int i = 2; var d0 = dst; while (File.Exists(dst)) dst = Path.Combine(Path.GetDirectoryName(d0), Path.GetFileNameWithoutExtension(d0) + " (" + i++ + ")" + Path.GetExtension(d0)); }
            string tmp;
            if (fol != null) { var di = Directory.CreateDirectory(Path.Combine(baza, ".velivo-tmp")); di.Attributes |= FileAttributes.Hidden; tmp = Path.Combine(di.FullName, Guid.NewGuid().ToString("N") + ".part"); }   // wspólny folder: niedokończony plik poza spisem (synchronizacja pomija .velivo-tmp)
            else tmp = dst + ".velivo-part";
            var tr = new Transfer { Folder = fol?.Nazwa ?? "Schowek", P = rel, Kto = kto, Rozmiar = size }; var key = "o|" + kto + "|" + rel; Foldery.Trwa[key] = tr; Foldery.Pracuje = true;
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    while (tr.Zrobione < size) { var ch = Siec.Odbierz(s); fs.Write(ch, 0, ch.Length); tr.Zrobione += ch.Length; }
                if (File.Exists(dst)) File.Delete(dst); File.Move(tmp, dst);
                Siec.WyslijJson(s, new Dictionary<string, object> { ["ok"] = true, ["dok"] = fol != null });   // „dok” - zapisane we wskazanym folderze (starsza wersja zapisze w Pobranych)
            }
            catch (Exception ex) { try { File.Delete(tmp); } catch (Exception) { } Log.Pisz("odbiór " + rel + " od " + kto + ": " + ex.Message); throw; }
            finally { Foldery.Trwa.TryRemove(key, out _); Foldery.Pracuje = !Foldery.Trwa.IsEmpty; }
            if (fol != null) { Foldery.Popchnij(); Foldery.Dymek?.Invoke(Tr("📄 Z ") + kto + ": " + Path.GetFileName(dst), Tr("zapisany we wspólnym folderze „") + fol.Nazwa + Tr("” – trafi też na Twoje inne komputery")); return; }
            // folder: jeden wpis (pierwszy poziom), plik: wpis z tym plikiem
            var gora = rel.IndexOf('/') >= 0 ? Path.Combine(Odbior, rel.Substring(0, rel.IndexOf('/'))) : dst;
            Application.Current.Dispatcher.BeginInvoke(new Action(() => Schowek.PrzyszedlPlik(gora, kto, size)));
        }
    }
}
