using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using VelivoSaveVault;

namespace VelivoRamDysk
{
    sealed class Cache
    {
        public string Nazwa, Sciezka, Folder; public bool Niski;   // Niski: LocalLow - piszą tam też programy o niskich uprawnieniach
        public bool Przeniesiony, Zaplanowany, BrakCelu; public string Cel; public long Rozmiar; public bool Osiagalny => !Przeniesiony || !BrakCelu;
        public string Stare => Sciezka + ".velivo-stare";
    }

    // 🎨 Pamięć shaderów (gotowe efekty gier) w folderze wybranym przez użytkownika. Podczas pracy trzyma ją sterownik, więc program tylko zapisuje wybór;
    // folder podmienia samo Windows przy ponownym uruchomieniu, przed zalogowaniem (jednorazowe zadanie: zmiana nazwy + junction), a zawartość przenosi potem program.
    sealed class Shadery
    {
        internal const string Zadanie = "Velivo Shadery", Nasz = @"\Velivo Shadery\"; static string Plik => Path.Combine(Ram.Dane, "shadery.json");
        readonly IEkran ekran; readonly FileLog log; readonly object zamek = new object(); readonly Dictionary<string, string[]> plan = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);   // folder pamięci → nowe miejsce, dotychczasowe miejsce ("" = pierwsze przeniesienie)
        readonly Dictionary<string, string> doScalenia = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // folder pamięci → dawne miejsce, z którego zawartość ma jeszcze przejść
        DateTime planOd;
        internal string Folder; internal volatile string Praca; internal volatile Cache[] Lista = new Cache[0]; internal volatile bool Gotowe;
        internal Shadery(IEkran e, FileLog l)
        {
            ekran = e; log = l; var j = Json.LoadObj(Plik); if (j == null) return;
            Folder = Json.Str(Json.Get(j, "folder"), null); foreach (var x in Json.StrList(Json.Get(j, "przenosiny"))) { var w = x.Split('|'); if (w.Length == 3) plan[w[0]] = new[] { w[1], w[2] }; } foreach (var x in Json.StrList(Json.Get(j, "do-scalenia"))) { var w = x.Split('|'); if (w.Length == 2) doScalenia[w[0]] = w[1]; } DateTime.TryParse(Json.Str(Json.Get(j, "plan-od")), null, System.Globalization.DateTimeStyles.RoundtripKind, out planOd);
        }
        void Zapisz() { FileX.EnsureDir(Ram.Dane); if (!Json.Save(Plik, new Dictionary<string, object> { ["folder"] = Folder, ["przenosiny"] = plan.Select(x => (object)(x.Key + "|" + x.Value[0] + "|" + x.Value[1])).ToList(), ["do-scalenia"] = doScalenia.Select(x => (object)(x.Key + "|" + x.Value)).ToList(), ["plan-od"] = planOd.ToString("o") })) throw new IOException(Tr("nie da się zapisać ustawień programu")); }
        void Log(string t, Waga w) { log.Write(t); ekran.Dziennik(t, w); }

        static IEnumerable<Cache> Znane()
        {
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), low = la + "Low"; Cache C(string n, string p, bool niski = false) => new Cache { Nazwa = n, Sciezka = p, Folder = n, Niski = niski };
            // sterownik NVIDIA zmieniał miejsce kilka razy; LocalLow\NVIDIA\DXCache potwierdzone pomiarem u właściciela (2026-12-23, Silent Hill 2: 257 MB)
            yield return C("NVIDIA DirectX (gry)", Path.Combine(low, @"NVIDIA\DXCache"), true); yield return C("NVIDIA DirectX", Path.Combine(low, @"NVIDIA\PerDriverVersion\DXCache"), true); yield return C("NVIDIA DirectX (starsze sterowniki)", Path.Combine(la, @"NVIDIA\DXCache")); yield return C("NVIDIA OpenGL i Vulkan", Path.Combine(la, @"NVIDIA\GLCache"));
            yield return C("AMD DirectX", Path.Combine(la, @"AMD\DxCache")); yield return C("AMD DirectX 12", Path.Combine(la, @"AMD\DxcCache")); yield return C("AMD DirectX 9", Path.Combine(la, @"AMD\Dx9Cache")); yield return C("AMD Vulkan", Path.Combine(la, @"AMD\VkCache")); yield return C("AMD OpenGL", Path.Combine(la, @"AMD\GLCache"));
            yield return C("Intel", Path.Combine(low, @"Intel\ShaderCache"), true); yield return C("Windows DirectX", Path.Combine(la, "D3DSCache"));
            var st = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; if (st == null) yield break; int n = 0;
            var bib = Regex.Matches(FileX.TryRead(Path.Combine(st, @"steamapps\libraryfolders.vdf")) ?? "", "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).Concat(new[] { st.Replace('/', '\\') }).Select(FileX.TrimSlash).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var b in bib.Where(Lokalny)) yield return C(++n == 1 ? "Steam" : "Steam " + n, Path.Combine(b, @"steamapps\shadercache"));
        }

        // biblioteka Steam na innym komputerze: jej shadery przenosi tamten komputer
        static bool Lokalny(string p) { try { return p.Length > 2 && p[1] == ':' && new DriveInfo(p.Substring(0, 1)).DriveType != DriveType.Network; } catch (Exception) { return false; } }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        // wołane z wątku w tle: co jest na tym komputerze, co przeniesione, co czeka na ponowne uruchomienie
        internal void Sprawdz(bool rozmiary)
        {
            lock (zamek)
            {
                bool poStarcie = plan.Count > 0 && DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()) > planOd && GetTickCount64() > 180000, zmiana = false; var l = new List<Cache>();
                foreach (var c in Znane())
                {
                    c.Przeniesiony = FileX.IsReparse(c.Sciezka);
                    // Windows zmienił nazwę, a przekierowanie nie powstało (właściciel 2026-12-23, GLCache): folder wraca pod swoją nazwę, inaczej zniknąłby z listy razem z zawartością
                    if (!c.Przeniesiony && !Directory.Exists(c.Sciezka) && Directory.Exists(c.Stare) && Przenies(() => Directory.Move(c.Stare, c.Sciezka)))
                    {
                        // zadanie Windows już się wykonało i usunęło, więc następny restart nic by nie dał: próba od razu, a gdy folder jest zajęty, program mówi to wprost zamiast prosić o restart
                        var p = plan.TryGetValue(c.Sciezka, out var gdzie) ? gdzie[0] : null; zmiana |= plan.Remove(c.Sciezka); if (p == null || !OdRazu(c, p)) Log(Tr(p == null ? "Shadery wróciły na swoje miejsce: " : "Windows nie przeniósł shaderów, zostały na miejscu: ") + c.Nazwa, Waga.Uwaga); else { c.Przeniesiony = true; Log(Tr("Shadery przeniesione: ") + c.Nazwa, Waga.Dobrze); }
                    }
                    if (!c.Przeniesiony && !Directory.Exists(c.Sciezka)) { zmiana |= plan.Remove(c.Sciezka); continue; }
                    if (c.Przeniesiony) { c.Cel = Lacze.Cel(c.Sciezka); c.BrakCelu = !Directory.Exists(c.Sciezka); if (plan.TryGetValue(c.Sciezka, out var cel) && c.Cel != null && c.Cel.Equals(cel[0], StringComparison.OrdinalIgnoreCase)) { plan.Remove(c.Sciezka); if (cel[1] != "") doScalenia[c.Sciezka] = cel[1]; zmiana = true; Log(Tr("Shadery przeniesione: ") + c.Nazwa, Waga.Dobrze); } }
                    if (poStarcie && plan.Remove(c.Sciezka)) { zmiana = true; Log(Tr("Windows nie przeniósł shaderów, zostały na miejscu: ") + c.Nazwa, Waga.Uwaga); }
                    c.Zaplanowany = plan.ContainsKey(c.Sciezka); l.Add(c);
                }
                // po usunięciu ustawień: wybrany folder widać z samych przekierowań
                if (Folder == null) { var x = l.FirstOrDefault(y => y.Cel != null && y.Cel.IndexOf(Nasz, StringComparison.OrdinalIgnoreCase) > 2); if (x != null) { Folder = x.Cel.Substring(0, x.Cel.IndexOf(Nasz, StringComparison.OrdinalIgnoreCase)); zmiana = true; } }
                // dawnego miejsca już nie ma, a jego dysk jest (np. RAM po restarcie, folder skasowany ręcznie): nie ma czego przenosić. Gdy brakuje całego dysku, wpis czeka na jego podłączenie
                foreach (var k in doScalenia.Where(x => !Directory.Exists(x.Value) && Directory.Exists(Path.GetPathRoot(x.Value))).Select(x => x.Key).ToList()) { doScalenia.Remove(k); zmiana = true; }
                if (zmiana) Zapisz();
                foreach (var c in l.Where(x => !x.BrakCelu && Directory.Exists(x.Stare))) { Praca = Tr("Przenoszę zawartość: ") + c.Nazwa; Lista = l.ToArray(); ekran.Odswiez(); bool ok = Scal(c.Stare, c.Sciezka); if (!Directory.Exists(c.Sciezka)) break; if (!ok) { Niedokonczone(c); continue; } FileX.DeleteTree(c.Stare); Log(Tr(c.Przeniesiony ? "Zawartość na nowym miejscu: " : "Shadery wróciły na swoje miejsce: ") + c.Nazwa, Waga.Dobrze); }
                // pamięć wróciła w miejsce, z którego miała jeszcze przejść reszta: to już ten sam folder, więc nie wolno go sprzątać
                foreach (var c in l.Where(x => x.Cel != null && doScalenia.TryGetValue(x.Sciezka, out var z) && z.TrimEnd('\\').Equals(x.Cel.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) { doScalenia.Remove(c.Sciezka); Zapisz(); }
                foreach (var c in l.Where(x => !x.BrakCelu && doScalenia.TryGetValue(x.Sciezka, out var z) && Directory.Exists(z)))
                {
                    var z = doScalenia[c.Sciezka]; Praca = Tr("Przenoszę zawartość: ") + c.Nazwa; Lista = l.ToArray(); ekran.Odswiez(); bool ok = Scal(z, c.Sciezka); if (!Directory.Exists(c.Sciezka)) break;   // dysk odłączony w trakcie: dawna zawartość zostaje, dokończę następnym razem
                    if (!ok) { Niedokonczone(c); continue; }
                    Sprzatnij(z); doScalenia.Remove(c.Sciezka); Zapisz(); Log(Tr("Zawartość na nowym miejscu: ") + c.Nazwa, Waga.Dobrze);
                }
                if (rozmiary) foreach (var c in l) { long s = 0; if (!c.BrakCelu) FileX.Walk(c.Sciezka, -1, f => { try { s += f.Length; } catch (IOException) { } }, null); c.Rozmiar = s; } else foreach (var c in l) c.Rozmiar = Lista.FirstOrDefault(x => x.Sciezka == c.Sciezka)?.Rozmiar ?? 0;
                Praca = null; Lista = l.ToArray(); Gotowe = true;
            }
            ekran.Odswiez();
        }

        // bez ponownego uruchamiania, gdy sterownik akurat nie trzyma folderu: nazwa, przekierowanie, a przy niepowodzeniu wszystko z powrotem
        static bool OdRazu(Cache c, string cel)
        {
            if (!Directory.Exists(cel) || !Przenies(() => Directory.Move(c.Sciezka, c.Stare))) return false; if (c.Niski) Okna.Cicho("icacls.exe", "\"" + cel + "\" /setintegritylevel (OI)(CI)L", 10000);
            if (Lacze.Mklink(c.Sciezka, cel)) return true; if (!Directory.Exists(c.Sciezka)) Przenies(() => Directory.Move(c.Stare, c.Sciezka)); return false;
        }

        // dawne miejsce znika tylko wtedy, gdy założył je ten program; folder założony ręcznie przez użytkownika zostaje
        // razem z ostatnim folderem znika też pusty „Velivo Shadery”; Directory.Delete bez zawartości nie usunie niczego, co ma w środku choć jeden plik
        static void Sprzatnij(string f)
        {
            if (f.IndexOf(Nasz, StringComparison.OrdinalIgnoreCase) <= 0) return; FileX.DeleteTree(f); var g = Path.GetDirectoryName(f.TrimEnd('\\'));
            try { if ((g + "\\").EndsWith(Nasz, StringComparison.OrdinalIgnoreCase) && Directory.Exists(g)) Directory.Delete(g); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        // przekierowanie założone przez ten program (nie przez użytkownika ani inny program)
        internal bool Nasze(Cache c) => c.Cel != null && c.Cel.IndexOf(Nasz, StringComparison.OrdinalIgnoreCase) > 0;
        // czy pamięć leży już w wybranym folderze
        internal bool NaMiejscu(Cache c) => c.Przeniesiony && (Folder == null || c.Cel != null && c.Cel.StartsWith(Folder.TrimEnd('\\') + Nasz, StringComparison.OrdinalIgnoreCase));

        // para plików i cały podfolder to jedna całość: przenoszone razem albo wcale, nigdy na wierzch nowszych. true = w nowym miejscu jest już wszystko, więc dawny folder może zniknąć;
        // false = coś zajęte albo nie do odczytania: dawny folder zostaje w całości, reszta przejdzie następnym razem
        internal static bool Scal(string z, string doo)
        {
            string[] foldery, pliki; try { foldery = Directory.GetDirectories(z); pliki = Directory.GetFiles(z); } catch (Exception) { return false; }   // „nie widzę plików” to nie to samo co „nie ma plików”
            bool calosc = true; foreach (var d in foldery) { var c = Path.Combine(doo, Path.GetFileName(d)); if (Directory.Exists(c)) continue; var t = c + ".velivo-tmp"; FileX.DeleteTree(t); if (!KopiujFolder(d, t) || !Przenies(() => Directory.Move(t, c))) { FileX.DeleteTree(t); calosc = false; } }
            foreach (var g in pliki.GroupBy(Para, StringComparer.OrdinalIgnoreCase))
            {
                var cele = g.Select(x => Path.Combine(doo, Path.GetFileName(x))).ToList(); if (cele.Any(File.Exists)) continue; bool ok = g.All(x => Kopiuj(x, Path.Combine(doo, Path.GetFileName(x)) + ".velivo-tmp"));
                var gotowe = new List<string>(); if (ok) foreach (var c in cele) { if (!Przenies(() => File.Move(c + ".velivo-tmp", c))) { ok = false; break; } gotowe.Add(c); }
                if (ok) continue; calosc = false; foreach (var c in gotowe.Concat(cele.Select(x => x + ".velivo-tmp"))) try { File.Delete(c); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return calosc;
        }
        // NVIDIA: 0002a9dbe05356e1.nvph i 7c2aa9dbe05356e1.nvph to para, różnią się tylko czterema pierwszymi znakami (zmierzone u właściciela 2026-12-23); pozostałe pary mają tę samą nazwę i różne rozszerzenia
        internal static string Para(string plik) { var n = Path.GetFileNameWithoutExtension(plik); return n.Length == 16 && Path.GetExtension(plik).Equals(".nvph", StringComparison.OrdinalIgnoreCase) ? n.Substring(4) : n; }
        static bool Przenies(Action a) { try { a(); return true; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; } }
        static bool KopiujFolder(string z, string doo) { try { Directory.CreateDirectory(doo); return Directory.GetFiles(z).All(f => Kopiuj(f, Path.Combine(doo, Path.GetFileName(f)))) && Directory.GetDirectories(z).All(d => KopiujFolder(d, Path.Combine(doo, Path.GetFileName(d)))); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; } }
        // plik otwarty przez sterownik nie jest kopiowany, bo mógłby być niepełny
        static bool Kopiuj(string z, string doo) { try { using (var a = new FileStream(z, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var b = new FileStream(doo, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) a.CopyTo(b, 1 << 20); return true; } catch (Exception) { return false; } }
        readonly HashSet<string> niedokonczone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Niedokonczone(Cache c) { if (niedokonczone.Add(c.Sciezka)) Log(Tr("Część shaderów jest teraz zajęta, więc dawny folder zostaje. Dokończę przy następnym otwarciu programu: ") + c.Nazwa, Waga.Uwaga); }

        // czy folder się nadaje; null = tak
        internal static string Sprawdzony(string f, string ramdysk, IEnumerable<Cache> l)
        {
            if (string.IsNullOrEmpty(f) || f.Length < 3 || f[1] != ':' || f.IndexOfAny(new[] { '%', '"' }) >= 0) return Tr("Wybierz folder na dysku tego komputera.");
            if (ramdysk != null && f.StartsWith(ramdysk, StringComparison.OrdinalIgnoreCase)) return Tr("Dysk w RAM czyści się po wyłączeniu komputera i gry budowałyby shadery od nowa. Wybierz zwykły dysk.");
            var t = new DriveInfo(f.Substring(0, 1)).DriveType; if (t != DriveType.Fixed && t != DriveType.Removable) return Tr("To nie jest dysk tego komputera. Wybierz dysk wbudowany albo na USB.");
            return l.Any(c => FileX.PathEqualsOrUnder(f, c.Sciezka) || c.Cel != null && FileX.PathEqualsOrUnder(f, c.Cel)) ? Tr("Ten folder jest w środku pamięci shaderów. Wybierz inny.") : null;
        }
        internal string UstawFolder(string f, string ramdysk) { var b = Sprawdzony(f, ramdysk, Lista); if (b == null) { Folder = f; Zapisz(); } return b; }

        // zapisanie wyboru; null = czeka na ponowne uruchomienie
        internal string Zaplanuj(List<Cache> co, string ramdysk)
        {
            lock (zamek)
            {
                var b = Sprawdzony(Folder, ramdysk, co); if (b != null) return b; long ile = co.Sum(c => c.Rozmiar); if (new DriveInfo(Folder.Substring(0, 1)).AvailableFreeSpace < ile + (1L << 30)) return Tr("Na wybranym dysku jest za mało miejsca. Potrzeba: ") + K.Mb(ile + (1L << 30));
                var wiersze = new List<string>(); var nowe = new Dictionary<string, string[]>();
                foreach (var c in co) { var cel = Path.Combine(Folder, "Velivo Shadery", c.Folder); if (!c.Przeniesiony && Directory.Exists(c.Stare) && Scal(c.Stare, c.Sciezka)) FileX.DeleteTree(c.Stare); if (Directory.Exists(c.Stare) || doScalenia.TryGetValue(c.Sciezka, out var reszta) && Directory.Exists(reszta) && !(c.Przeniesiony && c.Cel != null && c.Cel.TrimEnd('\\').Equals(reszta.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return Tr("Część shaderów z poprzednich przenosin jest jeszcze zajęta. Uruchom komputer ponownie, otwórz program i spróbuj jeszcze raz: ") + c.Nazwa; Directory.CreateDirectory(cel); if (c.Przeniesiony && c.Cel == null) return Tr("Nie wiem, dokąd prowadzi przekierowanie, więc go nie ruszam: ") + c.Nazwa; var stare = c.Przeniesiony ? c.Cel : ""; nowe[c.Sciezka] = new[] { cel, stare }; wiersze.Add(c.Sciezka + "|" + cel + "|" + (c.Niski ? "1" : "0") + "|" + stare); }
                var plik = Path.Combine(Ram.Dane, "shadery-plan.txt"); File.WriteAllLines(plik, wiersze, Encoding.UTF8);
                b = Ram.JakoAdmin("--shadery-plan \"" + plik + "\""); File.Delete(plik); if (b != null) return b;
                plan.Clear(); foreach (var x in nowe) plan[x.Key] = x.Value; planOd = DateTime.UtcNow; Zapisz(); Log(Tr("Shadery czekają na ponowne uruchomienie komputera: ") + string.Join(", ", co.Select(c => c.Nazwa)), Waga.Dobrze); return null;
            }
        }
        internal string Anuluj() { lock (zamek) { var b = Ram.JakoAdmin("--shadery-anuluj"); if (b != null) return b; plan.Clear(); Zapisz(); Log(Tr("Przenoszenie shaderów anulowane"), Waga.Info); return null; } }
        // powrót od razu, bez ponownego uruchamiania: znika samo przekierowanie, pliki otwarte przez sterownik zostają w folderze docelowym i wracają następnym razem
        internal string Przywroc(Cache c)
        {
            lock (zamek)
            {
                if (c.Cel == null) return Tr("Nie wiem, dokąd prowadzi przekierowanie, więc go nie ruszam: ") + c.Nazwa;
                if (new DriveInfo(c.Sciezka.Substring(0, 1)).AvailableFreeSpace < c.Rozmiar + (1L << 30)) return Tr("Na dysku ") + c.Sciezka.Substring(0, 2) + Tr(" jest za mało miejsca. Potrzeba: ") + K.Mb(c.Rozmiar + (1L << 30));
                Praca = Tr("Przenoszę zawartość: ") + c.Nazwa; ekran.Odswiez();
                try { if (!FileX.IsReparse(c.Sciezka) || !FileX.RemoveLink(c.Sciezka)) return Tr("Windows nie pozwolił usunąć przekierowania: ") + c.Nazwa; Directory.CreateDirectory(c.Sciezka); if (Directory.Exists(c.Cel)) { if (Scal(c.Cel, c.Sciezka)) Sprzatnij(c.Cel); else { doScalenia[c.Sciezka] = c.Cel; Zapisz(); Niedokonczone(c); } } if (Directory.Exists(c.Stare) && Scal(c.Stare, c.Sciezka)) FileX.DeleteTree(c.Stare);
                    Log(Tr("Shadery wróciły na swoje miejsce: ") + c.Nazwa, Waga.Dobrze); return null; }
                finally { Praca = null; }
            }
        }

        // ---------- część z uprawnieniami administratora ----------
        // Windows uruchamia wprost cmd.exe z gotowymi poleceniami (nie ten program); gdy przekierowanie się nie uda, folder wraca pod starą nazwę; zadanie na końcu usuwa się samo
        internal static string Polecenie(string p, string cel, string stare)
        {
            if (stare != "") return "/c rmdir \"" + p + "\" && (mklink /J \"" + p + "\" \"" + cel + "\" || mklink /J \"" + p + "\" \"" + stare + "\")";   // zmiana miejsca: rmdir usuwa samo przekierowanie
            var n = Path.GetFileName(p); return "/c ren \"" + p + "\" \"" + n + ".velivo-stare\" && (mklink /J \"" + p + "\" \"" + cel + "\" || ren \"" + p + ".velivo-stare\" \"" + n + "\")";
        }
        internal static string Xml(IEnumerable<string[]> w)
        {
            string Akcja(string exe, string arg) => Ram.Akcja(Path.Combine(Environment.SystemDirectory, exe), arg);
            var a = new StringBuilder(); foreach (var x in w) { a.Append(Akcja("cmd.exe", Polecenie(x[0], x[1], x[3]))); if (x[2] == "1") a.Append(Akcja("icacls.exe", "\"" + x[1] + "\" /setintegritylevel (OI)(CI)L")); } a.Append(Akcja("schtasks.exe", "/delete /f /tn \"" + Zadanie + "\"")); return Ram.ZadanieXml(a.ToString());
        }
        internal static int AdminPlan(string plik)
        {
            var w = File.ReadAllLines(plik, Encoding.UTF8).Select(x => x.Split('|')).ToList(); if (w.Count == 0 || w.Count > 14 || w.Any(x => x.Length != 4 || (x[0] + x[1] + x[3]).IndexOfAny(new[] { '%', '"' }) >= 0 || !Path.IsPathRooted(x[0]) || (x[3] == "" ? FileX.IsReparse(x[0]) || !Directory.Exists(x[0]) : !FileX.IsReparse(x[0]) || !string.Equals(Lacze.Cel(x[0]), x[3], StringComparison.OrdinalIgnoreCase)) || !Directory.Exists(x[1]))) return 2;
            return Ram.UtworzZadanie(Zadanie, Xml(w));
        }
        internal static int AdminAnuluj() => Ram.Uruchom("schtasks.exe", "/delete /f /tn \"" + Zadanie + "\"");
    }
}
