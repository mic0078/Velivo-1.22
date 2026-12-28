using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media;

namespace VelivoOrbit
{
    sealed class OPliku { internal string Plik; internal double Dl; internal ImageSource Klatka; internal string Brak; internal int Kiedy; internal bool ZKlatka, ZDlugoscia; }   // Dl - sekundy, 0 = nieznane; Brak - dlaczego teraz nie da się odtworzyć

    // 🎞 klatka, długość i to, czy plik teraz jest - czytane w tle, bo wyłączony komputer w sieci potrafi odpowiadać pół minuty. Każdy dysk ma swój wątek, więc nieczynny nie zatrzymuje pozostałych
    static class Nagrania
    {
        sealed class Dysk { internal readonly Queue<Prosba> Pilne = new Queue<Prosba>(), Reszta = new Queue<Prosba>(); internal bool Dziala; internal int Sprawdzony; internal string Brak; internal bool Byl; }
        sealed class Prosba { internal string P; internal bool Klatka; internal Func<bool> Jeszcze; }
        const int Wazne = 30000, NajKlatek = 200; static readonly object _kl = new object(); static readonly Dictionary<string, OPliku> wiedza = new Dictionary<string, OPliku>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, Dysk> dyski = new Dictionary<string, Dysk>(StringComparer.OrdinalIgnoreCase); static readonly Queue<OPliku> klatki = new Queue<OPliku>();
        internal static Action<OPliku> Gotowe;   // wołane poza oknem
        internal static Func<string, ImageSource> CzytajKlatke = Ikony.Klatka; internal static Func<string, double> CzytajDlugosc = DymekPliku.Dlugosc;

        internal static OPliku Znane(string p) { lock (_kl) return wiedza.TryGetValue(p, out var n) ? n : null; }
        internal static void Dlugosc(string p, double s) { if (s <= 0) return; lock (_kl) { var n = Wez(p); n.Dl = s; n.ZDlugoscia = true; } }
        static OPliku Wez(string p) { if (!wiedza.TryGetValue(p, out var n)) wiedza[p] = n = new OPliku { Plik = p, Kiedy = unchecked(Environment.TickCount - 2 * Wazne) }; return n; }
        // klatka = widać na ekranie, więc przed resztą; jeszcze - czy to nadal komuś potrzebne
        internal static void Chce(string p, bool klatka, Func<bool> jeszcze)
        {
            string r; try { r = Path.GetPathRoot(p); } catch (ArgumentException) { return; } if (string.IsNullOrEmpty(r)) return;
            lock (_kl)
            {
                var n = Wez(p); if (unchecked(Environment.TickCount - n.Kiedy) < Wazne && n.ZDlugoscia && (!klatka || n.ZKlatka)) return;
                if (!dyski.TryGetValue(r, out var d)) dyski[r] = d = new Dysk(); (klatka ? d.Pilne : d.Reszta).Enqueue(new Prosba { P = p, Klatka = klatka, Jeszcze = jeszcze }); Monitor.PulseAll(_kl); if (d.Dziala) return; d.Dziala = true;
                var w = new Thread(() => Czytaj(r, d)) { IsBackground = true, Name = "Velivo-nagrania", Priority = ThreadPriority.BelowNormal }; w.SetApartmentState(ApartmentState.STA); w.Start();
            }
        }
        static void Czytaj(string r, Dysk d)
        {
            while (true)
            {
                Prosba x; OPliku n; lock (_kl) { while (d.Pilne.Count + d.Reszta.Count == 0) if (!Monitor.Wait(_kl, 5000) && d.Pilne.Count + d.Reszta.Count == 0) { d.Dziala = false; return; } x = d.Pilne.Count > 0 ? d.Pilne.Dequeue() : d.Reszta.Dequeue(); n = Wez(x.P); }
                try
                {
                    if (!x.Jeszcze() || unchecked(Environment.TickCount - n.Kiedy) < Wazne && n.ZDlugoscia && (!x.Klatka || n.ZKlatka)) continue;
                    if (!d.Byl || unchecked(Environment.TickCount - d.Sprawdzony) > Wazne) { d.Brak = Directory.Exists(r) ? null : DymekPliku.WSieci(r) ? "komputer wyłączony" : "dysk odłączony"; d.Sprawdzony = Environment.TickCount; d.Byl = true; }
                    var brak = d.Brak ?? (File.Exists(x.P) ? null : "nie ma pliku"); double dl = n.Dl; ImageSource kl = null; bool film = FilmTla.ToFilm(x.P), klatka = x.Klatka && !n.ZKlatka;
                    if (brak == null) { if (!n.ZDlugoscia && dl <= 0) dl = CzytajDlugosc(x.P); if (klatka && film) kl = CzytajKlatke(x.P); }
                    lock (_kl) { n.Brak = brak; n.Kiedy = Environment.TickCount; if (n.Dl <= 0) n.Dl = dl; if (brak == null) { n.ZDlugoscia = true; if (klatka) { n.ZKlatka = true; n.Klatka = kl; if (kl != null) { klatki.Enqueue(n); if (klatki.Count > NajKlatek) { var s = klatki.Dequeue(); s.Klatka = null; s.ZKlatka = false; } } } } }
                    Gotowe?.Invoke(n);
                }
                catch (Exception ex) { Dziennik.Blad(ex, "nagranie"); lock (_kl) { n.Kiedy = Environment.TickCount; n.ZDlugoscia = n.ZKlatka = true; } }
            }
        }
    }

    // zapis danych, których nie wolno zgubić: najpierw obok, potem podmiana, poprzedni zostaje jako .bak; pliku, którego nie dało się odczytać, nie zastępuje pusty
    sealed class PlikDanych<T> where T : class, new()
    {
        internal string Plik; readonly object _kl = new object(); string czeka; bool zablokowany; internal PlikDanych(string nazwa) { Plik = Path.Combine(Dziennik.Folder, nazwa); }
        static JavaScriptSerializer Js => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        internal T Wczytaj()
        {
            zablokowany = false; foreach (var p in new[] { Plik, Plik + ".bak" })
                try { if (File.Exists(p) && Js.Deserialize<T>(File.ReadAllText(p, Encoding.UTF8)) is T t) return t; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, p); zablokowany = true; }
                catch (Exception ex) { Dziennik.Blad(ex, p); try { File.Copy(p, p + ".zly", true); } catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException) { Dziennik.Blad(e2, p); } }
            return new T();
        }
        // treść od razu, zapis na dysk w tle
        internal void Zachowaj(T t) { Interlocked.Exchange(ref czeka, Js.Serialize(t)); ThreadPool.QueueUserWorkItem(_ => Zapisz()); }
        internal bool Zapisz()
        {
            lock (_kl)
            {
                if (zablokowany) return false; var c = Interlocked.Exchange(ref czeka, null); if (c == null) return true; try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, c, new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, Plik + ".bak"); else File.Move(t, Plik); return true; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, Plik); Interlocked.CompareExchange(ref czeka, c, null); return false; }
            }
        }
    }

    // 🕘 co było oglądane i słuchane w podglądzie Orbita i w którym miejscu się skończyło. Zostaje tylko na tym komputerze; można wyłączyć i wyczyścić
    public sealed class Slad { public string P = ""; public double Poz, Dl; public long Kiedy; }
    public sealed class SpisOgladanych { public bool Wlaczona = true; public List<Slad> L = new List<Slad>(); }
    static class Ogladane
    {
        internal static readonly PlikDanych<SpisOgladanych> Dane = new PlikDanych<SpisOgladanych>("ogladane.json"); static SpisOgladanych s; const int Najwiecej = 300; static int zapisane;
        static SpisOgladanych S { get { if (s != null) return s; s = Dane.Wczytaj(); s.L = s.L ?? new List<Slad>(); s.L.RemoveAll(x => string.IsNullOrEmpty(x?.P)); return s; } }
        internal static void Przemianuj(Func<string, string> n) { bool zm = false; foreach (var x in S.L) { var q = n(x.P); if (q == x.P) continue; x.P = q; zm = true; } if (zm) Dane.Zachowaj(S); }
        internal static List<Slad> Lista => S.L;   // najnowsze pierwsze
        internal static bool Wlaczona { get => S.Wlaczona; set { S.Wlaczona = value; Dane.Zachowaj(S); } }
        internal static Slad Znajdz(string p) => S.L.Find(x => x.P.Equals(p, StringComparison.OrdinalIgnoreCase));
        internal static void Zanotuj(string p, double poz, double dl, bool koniec)
        {
            if (!S.Wlaczona) return; S.L.RemoveAll(x => x.P.Equals(p, StringComparison.OrdinalIgnoreCase)); S.L.Insert(0, new Slad { P = p, Poz = Math.Round(poz, 1), Dl = Math.Round(dl, 1), Kiedy = DateTime.Now.Ticks }); if (S.L.Count > Najwiecej) S.L.RemoveRange(Najwiecej, S.L.Count - Najwiecej);
            if (koniec || unchecked(Environment.TickCount - zapisane) > 30000) { zapisane = Environment.TickCount; Dane.Zachowaj(S); }
        }
        internal static void Usun(ICollection<string> l) { S.L.RemoveAll(x => l.Contains(x.P)); Dane.Zachowaj(S); }
        internal static void Wyczysc() { S.L.Clear(); Dane.Zachowaj(S); }
        internal static bool DoKonca(Slad x) => x.Dl > 0 && x.Poz >= x.Dl - Math.Max(3, x.Dl * 0.03);
        internal static void OdNowa() => s = null;
    }

    // 📚 własne biblioteki: spis ścieżek, pliki zostają na swoim miejscu. Dodany folder pokazuje też to, co przybyło; gdy dysk jest odłączony, zostaje ostatni znany spis
    public sealed class Biblioteka { public string Id = "", Nazwa = ""; public List<string> Pliki = new List<string>(), Pomin = new List<string>(); public Dictionary<string, List<string>> Foldery = new Dictionary<string, List<string>>(); }
    public sealed class SpisBibliotek { public List<Biblioteka> L = new List<Biblioteka>(); public Dictionary<string, double> Czasy = new Dictionary<string, double>(); }
    static class Biblioteki
    {
        internal static readonly PlikDanych<SpisBibliotek> Dane = new PlikDanych<SpisBibliotek>("biblioteki.json"); static SpisBibliotek s; const int NajZFolderu = 5000;
        static SpisBibliotek S
        {
            get
            {
                if (s != null) return s; s = Dane.Wczytaj(); s.L = s.L ?? new List<Biblioteka>(); s.L.RemoveAll(x => x == null || string.IsNullOrEmpty(x.Id)); s.Czasy = s.Czasy ?? new Dictionary<string, double>(); foreach (var b in s.L) { b.Pliki = b.Pliki ?? new List<string>(); b.Pomin = b.Pomin ?? new List<string>(); b.Foldery = b.Foldery ?? new Dictionary<string, List<string>>(); }
                foreach (var c in s.Czasy) Nagrania.Dlugosc(c.Key, c.Value); return s;
            }
        }
        internal static void Przemianuj(Func<string, string> n)
        {
            bool zm = false; List<string> L(List<string> l) { if (l == null) return null; var x = l.Select(n).ToList(); if (!x.SequenceEqual(l)) zm = true; return x; }
            foreach (var b in S.L) { b.Pliki = L(b.Pliki); b.Pomin = L(b.Pomin); var f = new Dictionary<string, List<string>>(); foreach (var x in b.Foldery) { var k = n(x.Key); if (k != x.Key) zm = true; f[k] = L(x.Value); } b.Foldery = f; } if (!zm) return; foreach (var k in S.Czasy.Keys.Where(k => n(k) != k).ToList()) { var v = S.Czasy[k]; S.Czasy.Remove(k); S.Czasy[n(k)] = v; } Zachowaj();
        }
        internal static List<Biblioteka> Lista => S.L; internal static Biblioteka Znajdz(string id) => S.L.Find(x => x.Id == id); internal static void Zachowaj() => Dane.Zachowaj(S); internal static void OdNowa() => s = null;
        internal static Biblioteka Nowa(string nazwa) { var b = new Biblioteka { Id = Guid.NewGuid().ToString("N"), Nazwa = nazwa }; S.L.Add(b); Zachowaj(); return b; }
        internal static void Usun(Biblioteka b) { S.L.Remove(b); var zyja = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var x in S.L) zyja.UnionWith(Pliki(x)); foreach (var k in new List<string>(S.Czasy.Keys)) if (!zyja.Contains(k)) S.Czasy.Remove(k); Zachowaj(); }
        internal static List<string> Pliki(Biblioteka b)
        {
            var bylo = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var l = new List<string>(); foreach (var p in b.Pliki) if (!SledzeniePlikow.Usuniety(p) && bylo.Add(p)) l.Add(p); if (b.Foldery.Count == 0) return l; var bez = new HashSet<string>(b.Pomin, StringComparer.OrdinalIgnoreCase); foreach (var f in b.Foldery.Where(x => !SledzeniePlikow.Usuniety(x.Key)).Select(x => x.Value)) if (f != null) foreach (var p in f) if (!bez.Contains(p) && bylo.Add(p)) l.Add(p); return l;
        }
        internal static bool Ma(Biblioteka b, string p) => b.Pliki.Exists(x => x.Equals(p, StringComparison.OrdinalIgnoreCase)) || Pliki(b).Exists(x => x.Equals(p, StringComparison.OrdinalIgnoreCase));
        internal static int Dodaj(Biblioteka b, IEnumerable<string> l) { int n = 0; foreach (var p in l) { if (Ma(b, p)) continue; b.Pomin.RemoveAll(x => x.Equals(p, StringComparison.OrdinalIgnoreCase)); if (!Ma(b, p)) b.Pliki.Add(p); n++; } if (n > 0) Zachowaj(); return n; }
        internal static void Folder(Biblioteka b, string f, List<string> pliki) { string k = null; foreach (var x in b.Foldery.Keys) if (x.Equals(f, StringComparison.OrdinalIgnoreCase)) k = x; b.Foldery[k ?? f] = pliki; Zachowaj(); }
        internal static void Wyjmij(Biblioteka b, ICollection<string> l) { b.Pliki.RemoveAll(l.Contains); foreach (var p in l) if (Ma(b, p)) b.Pomin.Add(p); Zachowaj(); }
        internal static void Czas(OPliku n) { if (n.Dl <= 0 || s == null) return; var k = n.Plik.ToLowerInvariant(); if (S.Czasy.TryGetValue(k, out var t) && Math.Abs(t - n.Dl) < 0.5) return; S.Czasy[k] = Math.Round(n.Dl, 1); czasy = true; }
        static bool czasy; internal static void ZachowajCzasy() { if (!czasy) return; czasy = false; Zachowaj(); }
        // wołane w tle; null = folder teraz niedostępny
        internal static List<string> Przejrzyj(string f)
        {
            if (!Directory.Exists(f)) return null; var l = new List<string>(); var stos = new Stack<string>(); stos.Push(f); bool pierwszy = true;
            while (stos.Count > 0 && l.Count < NajZFolderu)
            {
                var d = stos.Pop(); try { var pl = Directory.GetFiles(d); Array.Sort(pl, StringComparer.CurrentCultureIgnoreCase); foreach (var p in pl) if (l.Count < NajZFolderu && Okno.DoBiblioteki(p)) l.Add(p); var fo = Directory.GetDirectories(d); Array.Sort(fo, StringComparer.CurrentCultureIgnoreCase); Array.Reverse(fo); foreach (var x in fo) if ((File.GetAttributes(x) & FileAttributes.ReparsePoint) == 0) stos.Push(x); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { if (pierwszy) return null; } pierwszy = false;
            }
            return l;
        }
    }
}
