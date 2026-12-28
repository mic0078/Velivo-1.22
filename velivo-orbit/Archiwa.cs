using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📦 pakowanie (właściciel 2026-12-28: „brakuje spakuj, rozpakuj”): zwykły ZIP, który otworzy każdy komputer, obok tego, co pakujemy. Rozpakowywanie (właściciel 2026-12-23): zawsze do nowego folderu, więc nic nie jest nadpisywane; archiwum zostaje. ZIP sami, resztę WinRAR-em albo 7-Zipem użytkownika
    // (mają własne okno postępu i same pytają o hasło), a gdy ich nie ma - programem tar z Windows
    static class Archiwum
    {
        static readonly string[] _konce = { ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".cab", ".zipx" };
        internal static bool Jest(Rzecz r) => !r.Folder && !r.Program && r.Otworz.Length > 3 && _konce.Any(k => r.Otworz.EndsWith(k, StringComparison.OrdinalIgnoreCase));
        // „kopia.tar.gz” -> „kopia”; gdy taki folder już jest: „kopia (2)”
        internal static string Folder(string gdzie, string plik)
        {
            var n = Path.GetFileName(plik); foreach (var _ in new[] { 1, 2 }) { var k = _konce.FirstOrDefault(x => n.Length > x.Length && n.EndsWith(x, StringComparison.OrdinalIgnoreCase)); if (k != null) n = n.Substring(0, n.Length - k.Length); }
            int cz = n.LastIndexOf(".part", StringComparison.OrdinalIgnoreCase); if (cz > 0 && n.Substring(cz + 5).All(char.IsDigit) && n.Length > cz + 5) n = n.Substring(0, cz); n = n.TrimEnd('.', ' '); if (n == "") n = Tr("Rozpakowane"); var f = Path.Combine(gdzie, n); for (int i = 2; Directory.Exists(f) || File.Exists(f); i++) f = Path.Combine(gdzie, n + " (" + i + ")"); return f;
        }
        static string Rejestr(string klucz, string co) { foreach (var b in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine }) foreach (var w in new[] { RegistryView.Registry64, RegistryView.Registry32 }) using (var k = RegistryKey.OpenBaseKey(b, w)) using (var p = k.OpenSubKey(klucz)) if (p?.GetValue(co) is string s && s != "") return s.Trim('"'); return null; }
        internal static string WinRar() { var s = Rejestr(@"SOFTWARE\WinRAR", "exe64") ?? Rejestr(@"SOFTWARE\WinRAR", "exe32") ?? Rejestr(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\WinRAR.exe", ""); return s != null && File.Exists(s) ? s : null; }
        internal static string Siedem() { var s = Rejestr(@"SOFTWARE\7-Zip", "Path"); s = s == null ? null : Path.Combine(s, "7zG.exe"); return s != null && File.Exists(s) ? s : null; }

        // null = zrobione, "" = przerwane przez użytkownika, inaczej powód słowami; wątek w tle
        internal static string Rozpakuj(string plik, string cel, Action<int> procent, Func<bool> stop = null)
        {
            string b; bool zip = plik.EndsWith(".zip", StringComparison.OrdinalIgnoreCase); try { Directory.CreateDirectory(cel); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return Tr("Tu nie wolno zapisywać. Wybierz inny folder"); }
            string wr = WinRar(), sz = Siedem(); stop = stop ?? (() => false); b = zip ? Zip(plik, cel, procent, stop) : null; if (zip && b == null) { Splaszcz(cel); return null; }
            if (b == "") return Sprzataj(cel, ""); if (zip && b == Brak) return Sprzataj(cel, Tr("Na dysku brakuje miejsca")); if (zip) Oproznij(cel);   // hasło albo nietypowy ZIP - jeszcze raz prawdziwym programem do archiwów
            if (wr != null) b = Program(wr, "x -o+ -- \"" + plik + "\" \"" + cel + "\\\\\"", false, stop, k => k <= 1 ? null : k == 255 ? "" : k == 11 ? Tr("Złe hasło") : k == 5 ? Tr("Na dysku brakuje miejsca") : Tr("WinRAR nie rozpakował tego archiwum"));
            else if (sz != null) b = Program(sz, "x -y -o\"" + cel + "\" -- \"" + plik + "\"", false, stop, k => k <= 1 ? null : k == 255 ? "" : Tr("7-Zip nie rozpakował tego archiwum"));
            else { var tar = Path.Combine(Environment.SystemDirectory, "tar.exe"); b = File.Exists(tar) ? Program(tar, "-xf \"" + plik + "\" -C \"" + cel + "\"", true, stop, k => k == 0 ? null : Tr("Do tego archiwum potrzebny jest WinRAR albo 7-Zip")) : Tr("Do tego archiwum potrzebny jest WinRAR albo 7-Zip"); }
            if (b != null) return Sprzataj(cel, b); Splaszcz(cel); return null;
        }
        const string Brak = "miejsce";
        // spis treści z końca pliku: czy coś jest zaszyfrowane i jaką sumę ma mieć każdy plik (tego .NET nie mówi i nie sprawdza); null = to nie jest zwykły ZIP
        internal static List<(bool szyfr, uint crc)> SpisZip(string plik)
        {
            using (var f = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new BinaryReader(f))
            {
                int ile = (int)Math.Min(f.Length, 65557); if (ile < 22) return null; f.Position = f.Length - ile; var k = r.ReadBytes(ile); int p = ile - 22; while (p >= 0 && BitConverter.ToUInt32(k, p) != 0x06054B50) p--; if (p < 0) return null;
                long n = BitConverter.ToUInt16(k, p + 10), od = BitConverter.ToUInt32(k, p + 16); if ((n == 0xFFFF || od == 0xFFFFFFFF) && p >= 20 && BitConverter.ToUInt32(k, p - 20) == 0x07064B50) { f.Position = BitConverter.ToInt64(k, p - 12); if (r.ReadUInt32() != 0x06064B50) return null; f.Position += 28; n = r.ReadInt64(); f.Position += 8; od = r.ReadInt64(); }
                var l = new List<(bool, uint)>(); f.Position = od; for (long i = 0; i < n; i++) { if (r.ReadUInt32() != 0x02014B50) return null; f.Position += 4; int fl = r.ReadUInt16(); f.Position += 6; uint crc = r.ReadUInt32(); f.Position += 8; int a = r.ReadUInt16(), b = r.ReadUInt16(), c = r.ReadUInt16(); f.Position += 12 + a + b + c; l.Add(((fl & 1) != 0, crc)); } return l;
            }
        }
        static readonly uint[] _crc = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray();
        static uint Crc(uint c, byte[] b, int n) { for (int i = 0; i < n; i++) c = _crc[(c ^ b[i]) & 0xFF] ^ (c >> 8); return c; }
        // nazwy bez oznaczonego zapisu: poprawne UTF-8 (Linux, Mac) albo cp852 (starsze polskie archiwa z Windows)
        sealed class Nazwy : Encoding
        {
            static readonly Encoding _utf = new UTF8Encoding(false, true), _pl = GetEncoding(852);
            static Encoding Jakie(byte[] b, int i, int n) { try { _utf.GetCharCount(b, i, n); return _utf; } catch (DecoderFallbackException) { return _pl; } }
            public override int GetByteCount(char[] c, int i, int n) => _utf.GetByteCount(c, i, n);
            public override int GetBytes(char[] c, int i, int n, byte[] b, int bi) => _utf.GetBytes(c, i, n, b, bi);
            public override int GetCharCount(byte[] b, int i, int n) => Jakie(b, i, n).GetCharCount(b, i, n);
            public override int GetChars(byte[] b, int i, int n, char[] c, int ci) => Jakie(b, i, n).GetChars(b, i, n, c, ci);
            public override int GetMaxByteCount(int n) => _utf.GetMaxByteCount(n); public override int GetMaxCharCount(int n) => Math.Max(_utf.GetMaxCharCount(n), n);
        }
        static string Zip(string plik, string cel, Action<int> procent, Func<bool> stop)
        {
            try
            {
                var spis = SpisZip(plik); if (spis == null || spis.Any(x => x.szyfr)) return "zip";   // .NET nie zna haseł i po cichu zapisałby zaszyfrowane bzdury
                using (var z = ZipFile.Open(plik, ZipArchiveMode.Read, new Nazwy()))
                {
                    if (z.Entries.Count != spis.Count) return "zip"; int nr = -1; long razem = Math.Max(1, z.Entries.Sum(x => x.Length)), juz = 0; int bylo = -1; var korzen = Path.GetFullPath(cel).TrimEnd('\\') + "\\"; var dane = new byte[1 << 17];
                    foreach (var w in z.Entries)
                    {
                        nr++; uint suma = 0xFFFFFFFF;
                        var p = Path.GetFullPath(Path.Combine(cel, w.FullName.Replace('/', '\\'))); if (!p.StartsWith(korzen, StringComparison.OrdinalIgnoreCase)) return "ścieżka";   // plik, który chciałby wyjść poza folder
                        if (w.FullName.EndsWith("/", StringComparison.Ordinal) || w.FullName.EndsWith("\\", StringComparison.Ordinal)) { Directory.CreateDirectory(p); continue; } Directory.CreateDirectory(Path.GetDirectoryName(p));
                        using (var s = w.Open()) using (var f = new FileStream(p, FileMode.CreateNew, FileAccess.Write)) { int n; while ((n = s.Read(dane, 0, dane.Length)) > 0) { if (stop()) return ""; f.Write(dane, 0, n); suma = Crc(suma, dane, n); juz += n; int pr = (int)(juz * 100 / razem); if (pr != bylo) { bylo = pr; procent(Math.Min(100, pr)); } } }
                        if (~suma != spis[nr].crc) return "zip";   // uszkodzone archiwum
                        try { File.SetLastWriteTime(p, w.LastWriteTime.LocalDateTime); } catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException) { }
                    }
                }
                return null;
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) == 112 || (ex.HResult & 0xFFFF) == 39) { return Brak; }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException) { Dziennik.Blad(ex, "zip"); return "zip"; }
        }
        static string Program(string exe, string arg, bool cicho, Func<bool> stop, Func<int, string> wynik) { try { using (var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false, CreateNoWindow = cicho, WorkingDirectory = Path.GetDirectoryName(exe) })) { while (!p.WaitForExit(200)) if (stop()) { try { p.Kill(); } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { } p.WaitForExit(3000); return ""; } return wynik(p.ExitCode); } } catch (System.ComponentModel.Win32Exception ex) { Dziennik.Blad(ex, "archiwum"); return ex.Message; } }
        // ---------- pakowanie ----------
        static readonly HashSet<string> _spakowane = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".zip", ".rar", ".7z", ".gz", ".xz", ".bz2", ".cab", ".jpg", ".jpeg", ".png", ".webp", ".gif", ".heic", ".mp4", ".mkv", ".avi", ".mov", ".webm", ".mp3", ".m4a", ".aac", ".ogg", ".opus", ".flac", ".apk", ".docx", ".xlsx", ".pptx", ".jar" };   // drugi raz się nie zmniejszą, więc idą bez ściskania, za to szybko
        // jedna rzecz: jej nazwa, kilka: nazwa folderu, w którym leżą
        internal static string NowyZip(List<string> l) { var gdzie = Path.GetDirectoryName(l[0]); string n = l.Count > 1 ? Path.GetFileName(gdzie) : Directory.Exists(l[0]) ? Path.GetFileName(l[0]) : Path.GetFileNameWithoutExtension(l[0]); if (string.IsNullOrEmpty(n)) n = Tr("Spakowane"); var f = Path.Combine(gdzie, n + ".zip"); for (int i = 2; File.Exists(f) || Directory.Exists(f); i++) f = Path.Combine(gdzie, n + " (" + i + ").zip"); return f; }
        // null = zrobione, "" = przerwane, inaczej powód. Powstaje pod roboczą nazwą i dostaje właściwą dopiero cały, więc niedokończonego nikt nie weźmie za dobry
        internal static string Spakuj(List<string> l, string plik, Action<int> procent, Func<bool> stop, List<string> pominiete)
        {
            var rob = plik + ".~orbit"; try
            {
                var pliki = new List<(string p, string n)>(); var puste = new List<string>(); long razem = 0; void Zbierz(string p, string n)
                {
                    if (stop()) return; var at = File.GetAttributes(p); if ((at & FileAttributes.Directory) == 0) { pliki.Add((p, n)); razem += new FileInfo(p).Length; return; } if ((at & FileAttributes.ReparsePoint) != 0) return;   // łącze do innego folderu mogłoby prowadzić w kółko
                    int ile = 0; try { foreach (var x in Directory.EnumerateFileSystemEntries(p)) { ile++; Zbierz(x, n + "/" + Path.GetFileName(x)); } } catch (UnauthorizedAccessException) { pominiete.Add(p); } if (ile == 0) puste.Add(n + "/");
                }
                var zajete = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var p in l) { string n = Path.GetFileName(p), n0 = n; for (int i = 2; !zajete.Add(n); i++) n = Path.GetFileNameWithoutExtension(n0) + " (" + i + ")" + Path.GetExtension(n0); Zbierz(p, n); } long juz = 0; int bylo = -1; var dane = new byte[1 << 18];
                using (var f = new FileStream(rob, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16)) using (var z = new ZipArchive(f, ZipArchiveMode.Create, false, new UTF8Encoding(false)))
                {
                    foreach (var n in puste) z.CreateEntry(n);
                    foreach (var (p, n) in pliki)
                    {
                        if (stop()) break; FileStream s; try { s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { pominiete.Add(p); continue; }
                        using (s) { var w = z.CreateEntry(n, _spakowane.Contains(Path.GetExtension(p)) ? CompressionLevel.NoCompression : CompressionLevel.Optimal); var kiedy = File.GetLastWriteTime(p); if (kiedy.Year >= 1980 && kiedy.Year < 2108) w.LastWriteTime = kiedy; using (var c = w.Open()) { int k; while ((k = s.Read(dane, 0, dane.Length)) > 0) { if (stop()) break; c.Write(dane, 0, k); juz += k; int pr = razem == 0 ? 100 : (int)Math.Min(100, juz * 100 / razem); if (pr != bylo) { bylo = pr; procent(pr); } } } }
                    }
                }
                if (stop()) { File.Delete(rob); return ""; } if (pliki.Count > 0 && pominiete.Count >= pliki.Count) { File.Delete(rob); return Tr("Tych plików używa inny program"); } File.Move(rob, plik); return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                Dziennik.Blad(ex, "pakowanie"); try { File.Delete(rob); } catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException) { Dziennik.Blad(e2, "pakowanie"); } int k = ex.HResult & 0xFFFF; return k == 112 || k == 39 ? Tr("Na dysku brakuje miejsca") : ex is UnauthorizedAccessException ? Tr("Tu nie wolno zapisywać. Wybierz inny folder") : ex.Message;
            }
        }
        // tylko folder, który przed chwilą sami założyliśmy
        static void Oproznij(string cel) { try { Directory.Delete(cel, true); Directory.CreateDirectory(cel); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "archiwum"); } }
        static string Sprzataj(string cel, string b) { try { Directory.Delete(cel, true); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "archiwum"); } return b; }
        // w środku był jeden folder i nic poza nim - bez niepotrzebnego „gra\gra”
        static void Splaszcz(string cel)
        {
            try { var d = Directory.GetDirectories(cel); if (d.Length != 1 || Directory.GetFiles(cel).Length > 0) return; var t = cel + ".~orbit"; if (Directory.Exists(t)) return; Directory.Move(d[0], t); Directory.Delete(cel); Directory.Move(t, cel); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "archiwum"); }
        }
    }

    sealed partial class Okno
    {
        // rysunek planety albo księżyca o tej nazwie; pusty = pierwsza litera
        string RysunekDla(string m) => Rysunki.Dane.ContainsKey(m) ? m : Rysunki.DlaNazwy(U.Nazwa(m)) ?? "";
        void RozpakujMenu(Rzecz r)
        {
            var l = new List<(string, Action)> { (Tr("Tutaj, obok"), () => Rozpakuj(r, Path.GetDirectoryName(r.Otworz), null)) }; var rys = new List<string> { "pliki" };
            if (w.T == Typ.Zarzadca && Druga(zTu).Folder is string dr && !dr.Equals(Path.GetDirectoryName(r.Otworz), StringComparison.OrdinalIgnoreCase)) { l.Add((Tr("Do drugiego folderu"), () => Rozpakuj(r, dr, null))); rys.Add("zarzadca"); }
            void D(string m) { l.Add((U.Nazwa(m), () => Rozpakuj(r, Path.GetDirectoryName(r.Otworz), m))); rys.Add(RysunekDla(m)); }
            foreach (var m in U.Kregi(Wszystko).Where(m => m != "programy" && m != "dyski" && m != "komputer" && m != "pliki").Concat(U.KolejKolek).Distinct().Take(14)) D(m);
            l.Add((Tr("Nowy księżyc"), () => WybierzNazwe(Tr("Jaki księżyc?"), Tr("Nazwa księżyca"), U.KolejKolek, n => { var m = U.NoweKolko(n); Zapisz(); Rozpakuj(r, Path.GetDirectoryName(r.Otworz), m); }))); rys.Add("o-ksiezyc+");
            l.Add((Tr("Wybierz folder"), () => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Gdzie rozpakować?"), Kazdy = true, Cel = true, Wybor = f => { if (!f.Folder) return; while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); Rysuj(null, true); Rozpakuj(r, f.Otworz, null); } }, null))); rys.Add("dyski"); Krag(Srodek(), Tr("Gdzie rozpakować?"), l, true, rys.ToArray());
        }
        // planeta to miejsce w Orbicie, nie folder na dysku: pliki są w nowym folderze, a ten folder pojawia się na wybranej planecie
        void Rozpakuj(Rzecz r, string gdzie, string m)
        {
            if (string.IsNullOrEmpty(gdzie)) return; string cel = null, n = null;
            DoArchiwum(Tr("Rozpakowuję"), Path.GetFileName(r.Otworz), (p, stop) => { cel = Archiwum.Folder(gdzie, r.Otworz); n = Path.GetFileName(cel); return Archiwum.Rozpakuj(r.Otworz, cel, p, stop); }, b =>
            {
                if (b != null) { Melduj(b == "" ? Meldunki.Nowe : Meldunki.Blad, Tr(b == "" ? "Rozpakowywanie przerwane" : "Rozpakowywanie nieudane"), b == "" ? Tr("Archiwum jest nietknięte") : b); PoPlikach(); return; } var f = new Rzecz { Id = cel.ToLowerInvariant(), Nazwa = n, Otworz = cel, Folder = true };
                PoPlikach(); if (m != null) Przenies(f, m); Melduj(Meldunki.Gotowe, Tr("Rozpakowywanie wykonane"), n + (m == null ? "" : Tr(" jest teraz tutaj: ") + U.Nazwa(m)), Tr("Pokaż"), () => PokazWZarzadcy(gdzie, cel));
            });
        }
        void Spakuj(List<string> l)
        {
            string plik = null; var pominiete = new List<string>();
            DoArchiwum(Tr("Pakuję"), CoTo(l), (p, stop) => { plik = Archiwum.NowyZip(l); return Archiwum.Spakuj(l, plik, p, stop, pominiete); }, b =>
            {
                PoPlikach(); if (b != null) { Melduj(b == "" ? Meldunki.Nowe : Meldunki.Blad, Tr(b == "" ? "Pakowanie przerwane" : "Pakowanie nieudane"), b == "" ? Tr("Pliki są nietknięte") : b); return; }
                long ile = 0; try { ile = new FileInfo(plik).Length; } catch (IOException) { } var o = Path.GetFileName(plik) + " · " + KoszWindows.Rozmiar(ile);
                if (pominiete.Count > 0) Melduj(Meldunki.Blad, Tr("Nie wszystko spakowane"), Tr("Nieudane: ") + pominiete.Count + " · " + Path.GetFileName(pominiete[0]), Tr("Szczegóły"), () => Pytanie(Tr("Tego nie udało się spakować, bo używa tego inny program:") + "\n" + string.Join("\n", pominiete.Take(6)) + (pominiete.Count > 6 ? "\n" + Tr("i jeszcze: ") + (pominiete.Count - 6) : ""), Tr("Dobrze"), () => { }, true, 520, 0.036)); else Melduj(Meldunki.Gotowe, Tr("Spakowane"), o, Tr("Pokaż"), () => PokazWZarzadcy(Path.GetDirectoryName(plik), plik));
            });
        }
        // jedno po drugim; postęp widać w meldunku i na przycisku zarządcy w Sterach, a „Zatrzymaj” nie zostawia śmieci
        internal const string KluczArch = "archiwum"; readonly Queue<Action> archiwa = new Queue<Action>(); bool archTrwa; int archNr, archProcent; string archNazwa; volatile bool archStop; Thread archWatek;
        void PostepArchiwum() { if (meldunek?.Klucz == KluczArch) meldunek.Postep(archProcent / 100.0, archNazwa + "  " + archProcent + "%"); }
        void DoArchiwum(string co, string nazwa, Func<Action<int>, Func<bool>, string> praca, Action<string> po)
        {
            void Rusz()
            {
                archTrwa = true; archStop = false; archProcent = 0; archNazwa = nazwa; Dzwiek.Graj("odlozenie"); int nr = ++archNr; var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); if (archTrwa && nr == archNr) Melduj(Meldunki.Nowe, co, nazwa, Tr("Zatrzymaj"), () => archStop = true, klucz: KluczArch); }); z.Start();   // przy drobiazgu od razu widać wynik, bez mignięcia
                archWatek = new Thread(() =>
                {
                    string b; try { b = praca(p => Dispatcher.BeginInvoke(new Action(() => { if (!archTrwa) return; archProcent = p; PostepArchiwum(); if (trwa == null) { dolny.Postep(p / 100.0, co); listwa?.Postep(p / 100.0, co); } })), () => archStop); } catch (Exception ex) { Dziennik.Blad(ex, "archiwum"); b = ex.Message; }
                    Dispatcher.BeginInvoke(new Action(() => { archTrwa = false; if (trwa == null) { dolny.Postep(-1); listwa?.Postep(-1); } BezMeldunku(KluczArch); po(b); if (archiwa.Count > 0) archiwa.Dequeue()(); }));
                }) { IsBackground = true, Name = "Velivo-archiwum" }; archWatek.Start();
            }
            if (archTrwa) { archiwa.Enqueue(Rusz); Powiedz(Tr("W kolejce: zacznę, gdy skończę poprzednie")); } else Rusz();
        }

        // ---------- to, co pod prawym przyciskiem dodają inne programy ----------
        void WiecejOpcji(string plik, string nazwa, Point p)
        {
            Powiedz(Tr("Sprawdzam…")); ThreadPool.QueueUserWorkItem(_ =>
            {
                Process pr = null; List<MenuWindows.Pozycja> l = null; try { pr = MenuWindows.Pytaj(plik, out l); } catch (Exception ex) { Dziennik.Blad(ex, "menu Windows"); }
                Dispatcher.BeginInvoke(new Action(() => { if (pr == null || l == null || l.Count == 0) { if (pr != null) MenuWindows.Koniec(pr); Powiedz(Tr("Inne programy nic tu nie dodają")); return; } dymek.Visibility = Visibility.Collapsed; KragOpcji(pr, l, nazwa, p); }));
            });
        }
        void KragOpcji(Process pr, List<MenuWindows.Pozycja> l, string tytul, Point p)
        {
            const int naraz = 12; void Strona(int od)
            {
                bool wybrane = false; var k = l.Skip(od).Take(l.Count - od > naraz + 1 ? naraz : naraz + 1).Select(x => (x.T.Length > 44 ? x.T.Substring(0, 43) + "…" : x.T, (Action)(() => { wybrane = true; if (x.P != null) KragOpcji(pr, x.P, x.T, p); else MenuWindows.Wykonaj(pr, x.Id); }))).ToList(); if (l.Count - od > naraz + 1) k.Add((Tr("Pokaż więcej"), () => { wybrane = true; Strona(od + naraz); }));
                Krag(p, tytul, k, true, ""); poZamknieciu = () => { Dispatcher.BeginInvoke(new Action(() => { if (!wybrane) MenuWindows.Koniec(pr); })); };   // bez wyboru mały proces nie zostaje
            }
            Strona(0);
        }
        Action poZamknieciu;
    }
}
