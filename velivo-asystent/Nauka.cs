using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace VelivoAsystent
{
    // 🧠 Velivo Vox - nauka z używania (właściciel 2026-12-22). Zasada: uczy się tylko z tego, co POTWIERDZONE - polecenie wykonane i nie poprawione („źle”).
    // Usłyszane → czeka 20 s albo do następnego polecenia → potwierdzone (nagranie dokładane po sprawdzianie) albo poprawione (nagranie idzie do właściwego zdania,
    // a para pomylonych zdań jest zapamiętana i następnym razem dopytywana). Historia: zdarzenia.dat (najwyżej 3000), zaszyfrowana.
    static class Nauka
    {
        internal enum Wynik { Dobrze, Poprawione, Nieznane, Nauczone }
        sealed class Zdarzenie { public DateTime Kiedy; public Wynik W; public string Zdanie, Mialo; public double D; }
        static List<Zdarzenie> hist; static readonly object blok = new object(); static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static (Sluch.Zdanie z, float[][] c, double d, DateTime kiedy)? czeka;
        static int niezapisane;

        static List<Zdarzenie> Hist()
        {
            if (hist != null) return hist; var l = new List<Zdarzenie>(); var b = Skarbiec.Czytaj("zdarzenia.dat");
            if (b != null) foreach (var w in Encoding.UTF8.GetString(b).Split('\n')) { var p = w.Split('\t'); if (p.Length == 5 && long.TryParse(p[0], out var t) && Enum.TryParse(p[1], out Wynik wy) && double.TryParse(p[4], NumberStyles.Float, Inv, out var d)) l.Add(new Zdarzenie { Kiedy = new DateTime(t), W = wy, Zdanie = p[2], Mialo = p[3], D = d }); }
            return hist = l;
        }
        static void Dopisz(Wynik w, string zdanie, string mialo, double d)
        {
            var h = Hist(); h.Add(new Zdarzenie { Kiedy = DateTime.Now, W = w, Zdanie = zdanie, Mialo = mialo ?? "", D = d }); if (h.Count > 3000) h.RemoveRange(0, h.Count - 3000);
            if (++niezapisane >= 10 || w != Wynik.Dobrze) Zapisz();
        }
        internal static void Zapisz() { lock (blok) { if (hist == null || niezapisane == 0) return; niezapisane = 0; Skarbiec.Zapisz("zdarzenia.dat", Encoding.UTF8.GetBytes(string.Join("\n", hist.Select(z => z.Kiedy.Ticks + "\t" + z.W + "\t" + z.Zdanie + "\t" + z.Mialo + "\t" + z.D.ToString("0.00", Inv))))); } }

        // rozpoznane zdanie czeka na potwierdzenie; poprzednie, niepoprawione, jest już pewne
        internal static void Uslyszane(Sluch.Zdanie z, float[][] c, double d) { lock (blok) { Potwierdz(); czeka = (z, c, d, DateTime.UtcNow); } }
        internal static void PoCzasie() { lock (blok) if (czeka != null && (DateTime.UtcNow - czeka.Value.kiedy).TotalSeconds > 20) Potwierdz(); }
        static void Potwierdz()
        {
            var x = czeka; czeka = null; if (x == null) return; var v = x.Value; bool dodane = false;
            if (Sluch.Bezpieczne(v.z, v.c)) { v.z.Wz.DodajNajlepsze(v.c, 5); dodane = true; }
            Dopisz(Wynik.Dobrze, v.z.Tekst, null, v.d); Mowa.Dziennik("nauka: potwierdzone „" + v.z.Tekst + "”" + (dodane ? ", nagranie dodane (" + v.z.Wz.Wzory.Count + ")" : ", nagranie pominięte – mogłoby się mylić z innym zdaniem"));
        }
        // „źle”: ostatnie rozpoznanie wycofane, nic z niego nie zostaje; oddaje nagranie, żeby trafiło do właściwego zdania
        internal static (string zdanie, float[][] c, double d)? Wycofaj() { lock (blok) { var x = czeka; czeka = null; return x == null ? ((string, float[][], double)?)null : (x.Value.z.Tekst, x.Value.c, x.Value.d); } }
        internal static void Poprawione(string slyszal, string mialo, double d) { lock (blok) { niezapisane++; Dopisz(Wynik.Poprawione, slyszal, mialo, d); } }
        internal static void Nowe(string zdanie) { lock (blok) { niezapisane++; Dopisz(Wynik.Nauczone, zdanie, null, 0); } }
        internal static void Nieznane(double d) { lock (blok) { niezapisane++; Dopisz(Wynik.Nieznane, "", null, d > 1e6 ? 99 : d); } }

        // ile razy mylił te dwa zdania - wtedy wymaga wyraźniejszej różnicy, zamiast zgadywać
        internal static int Mylone(string a, string b) { lock (blok) return Hist().Count(z => z.W == Wynik.Poprawione && (z.Zdanie == a && z.Mialo == b || z.Zdanie == b && z.Mialo == a)); }

        // granica z prawdziwych, potwierdzonych trafień (najdalsze 3 % odrzucone); najwyżej ±25 % od granicy z nagrań - nauka nie rozluźnia słuchu bez końca
        internal static double Granica(double z0)
        {
            lock (blok)
            {
                var l = Hist().Where(z => z.W == Wynik.Dobrze && z.D > 0).Select(z => z.D).ToList(); if (l.Count < 30) return z0;
                l = l.Skip(Math.Max(0, l.Count - 300)).OrderBy(x => x).ToList(); return Math.Max(z0 * 0.75, Math.Min(z0 * 1.25, l[(int)(l.Count * 0.97)] * 1.2));
            }
        }

        // do okna „Moja nauka”: z ostatnich 200 zdań - ile dobrze, ile poprawionych, ile nieznanych; najczęstsze zdania i pomyłki
        internal static (int dobrze, int zle, int nieznane, int nauczone, List<(string z, int n)> czeste, List<(string slyszal, string mialo, int n)> pomylki) Podsumowanie()
        {
            lock (blok)
            {
                var h = Hist(); var o = h.Where(z => z.W != Wynik.Nauczone).ToList(); o = o.Skip(Math.Max(0, o.Count - 200)).ToList();
                return (o.Count(z => z.W == Wynik.Dobrze), o.Count(z => z.W == Wynik.Poprawione), o.Count(z => z.W == Wynik.Nieznane), h.Count(z => z.W == Wynik.Nauczone),
                    h.Where(z => z.W == Wynik.Dobrze).GroupBy(z => z.Zdanie).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).Take(6).ToList(),
                    h.Where(z => z.W == Wynik.Poprawione).GroupBy(z => (z.Zdanie, z.Mialo)).Select(g => (g.Key.Zdanie, g.Key.Mialo, g.Count())).OrderByDescending(x => x.Item3).Take(4).ToList());
            }
        }
        internal static void Zapomnij() { lock (blok) { hist = new List<Zdarzenie>(); czeka = null; niezapisane = 0; Skarbiec.Usun("zdarzenia.dat"); } }
    }
}
