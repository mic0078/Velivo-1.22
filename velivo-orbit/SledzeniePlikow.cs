using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🧭 pliki i foldery położone na planetach, księżycach, w ulubionych i bibliotekach idą za użytkownikiem, także gdy przeniesie je, nazwie inaczej albo wyrzuci w zwykłym Windows (właściciel 2026-12-28: „żeby nie było problemu”, „usunięcie też powinno być obserwowane”).
    // Nowe miejsce podaje dysk po stałym numerze pliku (NumerPliku), bez szukania. Usunięte znikają z widoku, ale zapis o nich zostaje, więc po przywróceniu z kosza są z powrotem tam, gdzie leżały; odłączony dysk to nie usunięcie
    static class SledzeniePlikow
    {
        internal static string Plik = Path.Combine(Dziennik.Folder, "numery-plikow.json"); static readonly object _kl = new object(); static Dictionary<string, string> numery; static volatile HashSet<string> nieMa = new HashSet<string>(); static int odswiezone; static bool odswiezane; const int Najwiecej = 6000;
        // plik na podłączonym dysku, którego już nie ma i nie wiadomo, gdzie jest
        internal static bool Usuniety(string p) { var n = nieMa; return n.Count > 0 && n.Contains(p.ToLowerInvariant()); }
        static Dictionary<string, string> Numery() { if (numery != null) return numery; try { if (File.Exists(Plik)) numery = new Dictionary<string, string>(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, string>>(File.ReadAllText(Plik, Encoding.UTF8)), StringComparer.OrdinalIgnoreCase); } catch (Exception ex) { Dziennik.Blad(ex, "numery plików"); } return numery ?? (numery = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)); }
        static bool Jest(string p) => File.Exists(p) || Directory.Exists(p);
        internal static string Nowa(string p, string stara, string nowa) => p.StartsWith(stara, StringComparison.OrdinalIgnoreCase) && (p.Length == stara.Length || p[stara.Length] == '\\') ? nowa + p.Substring(stara.Length) : p;

        // w tle: co się przeniosło i czy coś zniknęło albo wróciło
        internal static (List<(string stara, string nowa)> przeniesione, bool zmiana) Sprawdz(IEnumerable<string> sciezki)
        {
            lock (_kl)
            {
                var n = Numery(); var r = new List<(string, string)>(); var brak = new HashSet<string>(); var dyski = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); bool zapis = false, wszystkie = !odswiezane || unchecked(Environment.TickCount - odswiezone) > 600000; if (wszystkie) { odswiezane = true; odswiezone = Environment.TickCount; }
                bool Dysk(string p) { string k; try { k = Path.GetPathRoot(p); } catch (ArgumentException) { return false; } if (!dyski.TryGetValue(k, out var d)) dyski[k] = d = BazaProgramow.JestDysk(k); return d; }
                var l = sciezki.Where(p => p.Length > 3 && (p[1] == ':' && p[2] == '\\' || p.StartsWith(@"\\", StringComparison.Ordinal))).GroupBy(p => p, StringComparer.OrdinalIgnoreCase).Select(g => g.FirstOrDefault(p => p != p.ToLowerInvariant()) ?? g.Key).OrderBy(p => p.Length).Take(Najwiecej).ToList(); var zyja = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in l)
                {
                    if (!Dysk(p)) { zyja.Add(p); continue; } var q = p; foreach (var (a, b) in r) q = Nowa(q, a, b); if (q != p && n.TryGetValue(p, out var st)) { n.Remove(p); n[q] = st; zapis = true; } zyja.Add(q);   // razem ze swoim folderem
                    // program zapisujący plik często tworzy go od nowa, z nowym numerem, więc numery odświeżają się co jakiś czas
                    if (Jest(q)) { if (wszystkie || !n.ContainsKey(q)) { var nr = NumerPliku.Daj(q); if (nr != "" && (!n.TryGetValue(q, out var byl) || byl != nr)) { n[q] = nr; zapis = true; } } continue; }
                    var nowa = n.TryGetValue(q, out var numer) ? NumerPliku.Gdzie(numer) : null; if (nowa != null && !nowa.Equals(q, StringComparison.OrdinalIgnoreCase) && Jest(nowa)) { r.Add((q, nowa)); n.Remove(q); n[nowa] = numer; zyja.Remove(q); zyja.Add(nowa); zapis = true; } else brak.Add(q.ToLowerInvariant());
                }
                foreach (var k in n.Keys.Where(k => !zyja.Contains(k)).ToList()) { n.Remove(k); zapis = true; } bool inne = !brak.SetEquals(nieMa); nieMa = brak; if (zapis) Zapisz(); return (r, inne || r.Count > 0);
            }
        }
        static void Zapisz() { try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(numery), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "numery plików"); } }
    }

    sealed partial class Okno
    {
        int sledzoneO; bool sledzi;
        // rzeczy położone przez użytkownika; programy ze skrótów prowadzi BazaProgramow
        HashSet<string> Polozone() => new HashSet<string>(U.Miejsca.Keys.Concat(U.Kolka.Values.SelectMany(x => x)).Concat(U.Skroty).Concat(U.Przypiete).Concat(U.Stoi.Keys).Concat(U.Listwa ?? new List<string>()).Where(x => x.Length > 3 && (x[1] == ':' || x.StartsWith(@"\\", StringComparison.Ordinal))));
        void SprawdzPolozenie(bool zaraz = false)
        {
            if (sledzi || zamyka || !zaraz && unchecked(Environment.TickCount - sledzoneO) < 30000 || czyta) return; sledzi = true; sledzoneO = Environment.TickCount; var polozone = Polozone(); var wlasne = U.Wlasne.Keys.ToList();
            var reszta = U.ObokUlubione.Concat(U.FolderySkrotow.Keys).Concat(Biblioteki.Lista.SelectMany(b => b.Pliki.Concat(b.Foldery.Keys))).Concat(Ogladane.Lista.Select(x => x.P)).ToList();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var r = new List<(string stara, string nowa)>(); bool zmiana1 = false; try { polozone.RemoveWhere(BazaProgramow.Zna); var l = polozone.Concat(wlasne.Where(x => !BazaProgramow.Zna(x.ToLowerInvariant()))).Concat(reszta).ToList(); (r, zmiana1) = SledzeniePlikow.Sprawdz(l); } catch (Exception ex) { Dziennik.Blad(ex, "śledzenie plików"); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    sledzi = false; if (zamyka || !zmiana1) return; foreach (var (a, b) in r)
                    {
                        Przemianowane(a, b); var id = a.ToLowerInvariant(); string f = null; try { f = Path.GetDirectoryName(b); } catch (ArgumentException) { }
                        if (polozone.Contains(id) && !U.Wlasne.ContainsKey(b) && !cz.Pulpity.Any(p => p.Equals(f, StringComparison.OrdinalIgnoreCase))) U.Wlasne[b] = Path.GetFileName(b);   // leżało na pulpicie i stąd Orbit je znał; dalej trzyma je sam
                    }
                    if (r.Count > 0) { if (U.FolderySkrotow.Count > 0) { foreach (var n in nasluch) n.Dispose(); nasluch.Clear(); Nasluchuj(); } Zapisz(); Powiedz(r.Count == 1 ? Tr("Znalazłem w nowym miejscu: ") + Path.GetFileName(r[0].nowa) : Tr("Znalezione w nowych miejscach: ") + r.Count); } if (w.T == Typ.Biblioteka || w.T == Typ.Biblioteki || w.T == Typ.Ogladane || WLadowni) Rysuj(null, false); Wczytaj();
                }));
            });
        }
        // nowa ścieżka wszędzie: na planetach, w bibliotekach, w historii i w otwartych widokach
        void Przemianowane(string p, string nowa)
        {
            U.Przemianuj(p, nowa); foreach (var v in droga.Concat(new[] { w })) if (v.T == Typ.Folder && v.Sciezka != null && SledzeniePlikow.Nowa(v.Sciezka, p, nowa) is string s && s != v.Sciezka) { v.Sciezka = s; v.Tytul = NazwaFolderu(s); }
            if (wybranyL == p.ToLowerInvariant()) wybranyL = nowa.ToLowerInvariant(); foreach (var r in Wszystko) if (r.Otworz.Equals(p, StringComparison.OrdinalIgnoreCase)) { r.Otworz = nowa; r.Id = nowa.ToLowerInvariant(); r.Nazwa = Path.GetFileName(nowa); }
        }
    }
}
