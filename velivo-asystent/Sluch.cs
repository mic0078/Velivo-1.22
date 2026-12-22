using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VelivoAsystent
{
    // 👂 Velivo Vox - własny słuch (właściciel 2026-12-22: „tylko nasz silnik”, bez Microsoftu i Voska): Asystent słyszy zdania, które raz powiedziałeś i zna ich treść.
    // Jedno nagranie na zdanie wystarcza, pewne trafienia dokładają kolejne; nieznane zdanie wpisujesz raz - potem je słyszy. Porównanie dźwięku: Slowo.cs.
    // Zdania: zdania-pl.txt / zdania-en.txt (numer, tekst), głos (cechy, nie dźwięk): zdanie-pl-N.bin; wszystko zostaje na tym komputerze.
    static class Sluch
    {
        internal sealed class Zdanie { public int Id; public string Tekst; public bool Moje; public Wzor Wz; }
        internal static List<Zdanie> Zdania { get; private set; } = new List<Zdanie>();
        internal static int Znane => Zdania.Count(z => z.Wz.Wzory.Count > 0);
        static readonly object blok = new object(); static string jezyk;
        static string Plik => Path.Combine(Mowa.Folder, "zdania-" + jezyk + ".txt");

        const string Pl = "cukier|przypomnienia|która godzina|jaki dzień|pomoc|zadzwoń|tak|nie|stop|źle|powtórz|włącz film|włącz kanał|co leci|pauza|dalej|następny|poprzedni|wyłącz film|muzyka|głośniej|ciszej|ścisz głos|podgłośnij|wycisz|otwórz przeglądarkę|zamknij przeglądarkę|otwórz pocztę|otwórz stronę|otwórz program|otwórz folder|zamknij okno|pokaż pulpit|przeczytaj|lupa|większa lupa|zamknij lupę|rozmowy|ustawienia|wyłącz komputer|dziękuję|pierwszy|drugi|trzeci|czwarty|piąty|szósty|żaden|dziesięć|dwadzieścia|trzydzieści|pięćdziesiąt";
        const string En = "sugar|reminders|what time is it|what day is it|help|call|yes|no|stop|wrong|repeat|play a movie|play channel|what's on|pause|resume|next|previous|turn off movie|play music|louder|quieter|volume down|volume up|mute|open browser|close browser|open mail|open website|open program|open folder|close window|show desktop|read|magnifier|bigger|close magnifier|messages|settings|turn off computer|thank you|first|second|third|fourth|fifth|sixth|none|ten|twenty|thirty|fifty";

        internal static bool SamaOdpowiedz(string t) => Array.IndexOf("tak nie pierwszy drugi trzeci czwarty piąty szósty żaden dziesięć dwadzieścia trzydzieści pięćdziesiąt yes no first second third fourth fifth sixth none ten twenty thirty fifty".Split(' '), t) >= 0;

        internal static void Wczytaj(bool en)
        {
            lock (blok)
            {
                jezyk = en ? "en" : "pl"; var l = new List<Zdanie>(); var stale = (en ? En : Pl).Split('|');
                try { if (File.Exists(Plik)) foreach (var w in File.ReadAllLines(Plik)) { var p = w.Split('\t'); if (p.Length == 2 && int.TryParse(p[0], out var id)) l.Add(Nowe(id, p[1], !stale.Contains(p[1]))); } } catch (Exception ex) { Mowa.Dziennik("zdania: " + ex.Message); }
                foreach (var s in stale) if (!l.Any(z => z.Tekst == s)) l.Add(Nowe(l.Count == 0 ? 1 : l.Max(z => z.Id) + 1, s, false));
                l = stale.Select(s => l.First(z => z.Tekst == s)).Concat(l.Where(z => z.Moje)).ToList(); Zdania = l; Zapisz();
            }
        }
        static Zdanie Nowe(int id, string t, bool moje) { var w = new Wzor("zdanie-" + jezyk + "-" + id + ".bin", 1); w.Wczytaj(); return new Zdanie { Id = id, Tekst = t, Moje = moje, Wz = w }; }
        static void Zapisz() { try { Directory.CreateDirectory(Mowa.Folder); File.WriteAllLines(Plik, Zdania.Select(z => z.Id + "\t" + z.Tekst)); } catch (Exception ex) { Mowa.Dziennik("zdania: " + ex.Message); } }

        // zdanie o tej treści (nowe albo istniejące) z nagraniem Twojego głosu
        internal static Zdanie Dodaj(string tekst, float[][] c)
        {
            tekst = (tekst ?? "").Trim().ToLowerInvariant().Replace('\t', ' ').TrimEnd('.', '!', '?'); if (tekst.Length == 0) return null;
            lock (blok)
            {
                var z = Zdania.FirstOrDefault(x => x.Tekst == tekst);
                if (z == null) { z = Nowe(Zdania.Max(x => x.Id) + 1, tekst, true); Zdania = Zdania.Concat(new[] { z }).ToList(); Zapisz(); }
                if (c != null) z.Wz.Dodaj(c); return z;
            }
        }
        internal static void Usun(Zdanie z) { lock (blok) { z.Wz.Zapomnij(); if (z.Moje) { Zdania = Zdania.Where(x => x != z).ToList(); Zapisz(); } } }

        // granica podobieństwa: z Twoich nagrań „Velivo” (Twoja mowa, Twój mikrofon), luźniejsza - wybór jest między znanymi zdaniami, a nie „to albo nic”
        internal static double Prog => Slowo.Velivo.Gotowe ? Math.Max(5.5, Math.Min(11, Slowo.Prog * 1.5)) : 7;

        internal static List<(Zdanie z, double d)> Najblizsze(float[][] c) => Zdania.Where(z => z.Wz.Wzory.Count > 0).Select(z => (z, d: z.Wz.Najblizszy(c))).OrderBy(x => x.d).ToList();

        // null = nie zna; dwa różne zdania prawie tak samo blisko = też nie wie (zapyta, zamiast zgadywać)
        internal static Zdanie Rozpoznaj(float[][] c, out double d, out Zdanie drugi)
        {
            var l = Najblizsze(c); d = l.Count > 0 ? l[0].d : double.MaxValue; drugi = l.Count > 1 ? l[1].z : null;
            if (l.Count == 0 || d > Prog || l.Count > 1 && d > l[1].d * 0.93) return null;
            if (d <= Prog * 0.6 && l[0].z.Wz.Wzory.Count < 4) l[0].z.Wz.Dodaj(c);   // pewne trafienie - kolejne nagranie, wzór idzie za Twoim głosem
            return l[0].z;
        }
    }
}
