using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // ⚡ to, co Orbit widział ostatnio: lista rzeczy i ich ikony. Kręgi są od razu po starcie, a prawdziwy odczyt idzie w tle i poprawia tylko to, co się zmieniło.
    // Wszystko w Orbit\pamiec - można usunąć w każdej chwili, odtworzy się samo
    static class Pamiec
    {
        public sealed class Wpis { public string Id { get; set; } public string N { get; set; } public string O { get; set; } public string C { get; set; } public string A { get; set; } public string U { get; set; } public string D { get; set; } public string G { get; set; } public string R { get; set; } public int F { get; set; } public int I { get; set; } public long T { get; set; } public long S { get; set; } }
        public sealed class Zawartosc { public string Jezyk { get; set; } public string Wersja { get; set; } public List<Wpis> L { get; set; } }
        internal static string Folder = Path.Combine(Dziennik.Folder, "pamiec"); static string Lista => Path.Combine(Folder, "lista.json");
        // inny język albo wersja programu (inne rozpoznawanie miejsc) = czytamy od nowa
        static readonly string _wersja = typeof(Pamiec).Assembly.ManifestModule.ModuleVersionId.ToString(); static string Jezyk => Tr("pl-PL");

        internal static string Zapis(List<Rzecz> l) => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Zawartosc { Jezyk = Jezyk, Wersja = _wersja, L = l.Select(r => new Wpis { Id = r.Id, N = r.Nazwa, O = r.Otworz, C = r.Cel, A = r.Arg, U = r.Aumid, D = r.Dom, G = r.IkonaZ, R = r.Surowa, F = (r.Program ? 1 : 0) | (r.Folder ? 2 : 0) | (r.Pulpit ? 4 : 0) | (r.Pasek ? 8 : 0) | (r.Niedostepny ? 16 : 0) | (r.GraSieci ? 32 : 0), I = r.Ile, T = r.Ostatnio.Ticks, S = r.Dodano.Ticks }).ToList() });
        // null = nie ma czego pokazać; tekst - do porównania z nowym odczytem
        internal static List<Rzecz> Wczytaj(out string tekst)
        {
            tekst = null;
            try
            {
                if (!File.Exists(Lista)) return null; var t = File.ReadAllText(Lista, Encoding.UTF8); var l = Odczytaj(t); if (l == null || l.Count == 0) return null; tekst = t; return l;
            }
            catch (Exception ex) { Dziennik.Blad(ex, "pamięć"); return null; }
        }
        internal static List<Rzecz> Odczytaj(string t)
        {
            var z = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Zawartosc>(t); if (z?.L == null || z.Jezyk != Jezyk || z.Wersja != _wersja) return null; return z.L.Where(w => !string.IsNullOrEmpty(w.Id) && !string.IsNullOrEmpty(w.N)).Select(w => new Rzecz { Id = w.Id, Nazwa = w.N, Otworz = w.O ?? "", Cel = w.C ?? "", Arg = w.A ?? "", Aumid = w.U, Dom = w.D ?? "", IkonaZ = w.G, Surowa = w.R, Program = (w.F & 1) != 0, Folder = (w.F & 2) != 0, Pulpit = (w.F & 4) != 0, Pasek = (w.F & 8) != 0, Niedostepny = (w.F & 16) != 0, GraSieci = (w.F & 32) != 0, Ile = w.I, Ostatnio = new DateTime(w.T), Dodano = new DateTime(w.S) }).ToList();
        }
        internal static void Zachowaj(string tekst)
        {
            try { Directory.CreateDirectory(Folder); var t = Lista + ".tmp"; File.WriteAllText(t, tekst, new UTF8Encoding(false)); if (File.Exists(Lista)) File.Replace(t, Lista, null); else File.Move(t, Lista); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć"); }
        }

        // ---------- ikony ----------
        // w wybranym miejscu i zawsze też w zwykłym folderze (PlikiRobocze); czytane z wybranego, a czego tam nie ma, wraca ze zwykłego. Nazwa pliku zależy od rzeczy i daty jej programu: po aktualizacji programu ikona jest brana od nowa
        static string PlikIkony(Rzecz r)
        {
            long data = 0; foreach (var s in new[] { r.Cel, r.Otworz }) if (s.Length > 3 && s[1] == ':' && File.Exists(s)) { data = File.GetLastWriteTimeUtc(s).Ticks; break; }
            using (var h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(r.Otworz.ToLowerInvariant() + "|" + r.Cel.ToLowerInvariant() + "|" + data + (r.IkonaZ == null ? "" : "|" + r.IkonaZ.ToLowerInvariant())))).Replace("-", "").Substring(0, 24) + ".png";
        }
        static readonly Queue<Rzecz> stare = new Queue<Rzecz>(); internal static bool SaStare => stare.Count > 0;   // tylko z wątku ikon
        // zapamiętana ikona zawsze od razu; starsza niż 14 dni jest odświeżana dopiero, gdy nic innego nie czeka - inaczej co dwa tygodnie wszystkie szły z Windows naraz w trakcie startu (2026-12-27)
        internal static ImageSource Ikona(Rzecz r, Func<ImageSource> zWindows)
        {
            string p, n = null; try { n = PlikIkony(r); p = Path.Combine(Folder, n); if (PlikiRobocze.Folder is string f) { var q = Path.Combine(f, "ikony", n); if (File.Exists(q)) p = q; else if (File.Exists(p)) try { File.Copy(p, q); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "ikona do pamięci"); PlikiRobocze.Zawiodl(); } } if (File.Exists(p)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(File.ReadAllBytes(p)); b.EndInit(); b.Freeze(); if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(p)).TotalDays > 14) stare.Enqueue(r); else if (Ikony.BezRamki(b) is ImageSource s) { stare.Enqueue(r); return s; } return b; } } catch (Exception ex) { Dziennik.Blad(ex, "ikona z pamięci"); }
            var i = zWindows(); if (n != null) ZapiszIkone(n, i); return i;
        }
        // jedna na raz; null = Windows jej teraz nie dał i zostaje zapamiętana
        internal static ImageSource OdswiezStara(out Rzecz r, Func<Rzecz, ImageSource> zWindows) { r = stare.Dequeue(); var i = zWindows(r); ZapiszIkone(PlikIkony(r), i); return i; }
        static void ZapiszIkone(string n, ImageSource i)
        {
            if (i is BitmapSource z) try { Directory.CreateDirectory(Folder); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(z)); using (var m = new MemoryStream()) { e.Save(m); File.WriteAllBytes(Path.Combine(Folder, n), m.ToArray()); if (PlikiRobocze.Folder is string f) try { File.WriteAllBytes(Path.Combine(f, "ikony", n), m.ToArray()); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "ikona do pamięci"); PlikiRobocze.Zawiodl(); } } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is System.Runtime.InteropServices.COMException) { Dziennik.Blad(ex, "ikona do pamięci"); }
        }
        // ikony nieodświeżone od roku należą do rzeczy, których już nie ma
        internal static void Porzadek() { PamiecFolderow.Porzadek(); try { if (Directory.Exists(Folder)) foreach (var f in new DirectoryInfo(Folder).GetFiles("*.png")) if ((DateTime.UtcNow - f.LastWriteTimeUtc).TotalDays > 365) f.Delete(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć"); } }
    }
}
