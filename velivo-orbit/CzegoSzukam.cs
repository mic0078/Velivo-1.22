using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🗣 „zdjęcia z lipca z koncertu” → rodzaj, czas i słowa do znalezienia, po polsku i po angielsku. Każdy zrozumiany warunek wraca jako osobna pigułka, więc widać, co Orbit zrozumiał, i można go zdjąć
    sealed class CzegoSzukam
    {
        internal sealed class Warunek { internal string Napis, Rys; internal List<int> Slowa = new List<int>(); }
        internal readonly List<Warunek> Warunki = new List<Warunek>(); readonly List<string> oryginal = new List<string>(), slowa = new List<string>(); HashSet<string> roz; bool foldery; DateTime od = DateTime.MinValue, doT = DateTime.MaxValue; internal string Dysk { get; private set; }
        internal int Komplet => (1 << slowa.Count) - 1; internal bool Puste => Warunki.Count == 0;

        internal static readonly HashSet<string> Zdjecia = Z("jpg jpeg png gif bmp tif tiff webp heic heif raw cr2 cr3 nef arw dng svg psd"), Filmy = Z("mp4 mkv avi mov wmv webm m4v mpg mpeg ts m2ts mts 3gp flv vob"), Muzyka = Z("mp3 wav flac m4a ogg opus aac wma mid midi aif aiff ape wv"), Dokumenty = Z("pdf doc docx odt rtf txt md xls xlsx ods csv ppt pptx odp pages numbers key epub mobi tex html htm"), Paczki = Z("zip rar 7z tar gz iso");
        static HashSet<string> Z(string s) => new HashSet<string>(s.Split(' ').Select(x => "." + x), StringComparer.OrdinalIgnoreCase);
        static readonly (string poczatki, string nazwa, string rys, HashSet<string> r)[] _rodzaje = { ("zdjec fotk fotograf obrazk obrazy obrazow grafik photo picture image", "Zdjęcia", "zdjecia", Zdjecia), ("film wideo video movie klip", "Filmy", "wideo", Filmy), ("muzyk piosenk utwor dzwiek music song audio melodi", "Muzyka", "muzyka", Muzyka), ("dokument document pisma", "Dokumenty", "praca", Dokumenty), ("archiw paczk spakowan archive", "Paczki", "o-paczka", Paczki), ("nagran recording", "Nagrania", "wideo", new HashSet<string>(Filmy.Concat(Muzyka), StringComparer.OrdinalIgnoreCase)), ("tabel arkusz spreadsheet excel", "Arkusze", "praca", Z("xls xlsx ods csv")), ("prezentacj presentation slajd", "Prezentacje", "praca", Z("ppt pptx odp key")) };
        static readonly HashSet<string> _pomin = S("z ze w we na do od o i a u za po dla przez moje moj moja mojego mojej pokaz znajdz szukaj gdzie jest sa byl byla the from in of my with show find and on for is where are"), _folder = S("folder foldery folderow katalog katalogi folders directory"), _ten = S("tym ten tego this"), _zeszly = S("zeszly zeszlym zeszlego zeszla ostatni ostatnim ostatniego ostatnie poprzedni poprzednim poprzedniego ubiegly ubieglym ubieglego last previous past");
        static HashSet<string> S(string s) => new HashSet<string>(s.Split(' ')); static Dictionary<string, int> M(params string[] l) { var d = new Dictionary<string, int>(); for (int i = 0; i < l.Length; i++) foreach (var x in l[i].Split(' ')) d[x] = i; return d; }
        static readonly Dictionary<string, int> _miesiace = M("styczen stycznia styczniu january jan", "luty lutego lutym february feb", "marzec marca marcu march", "kwiecien kwietnia kwietniu april apr", "maj maja maju may", "czerwiec czerwca czerwcu june jun", "lipiec lipca lipcu july jul", "sierpien sierpnia sierpniu august aug", "wrzesien wrzesnia wrzesniu september sept", "pazdziernik pazdziernika pazdzierniku october oct", "listopad listopada listopadzie november nov", "grudzien grudnia grudniu december dec"),
            _dni = M("niedziela niedziele niedzieli sunday", "poniedzialek poniedzialku monday", "wtorek wtorku tuesday", "sroda srode srody wednesday", "czwartek czwartku thursday", "piatek piatku friday", "sobota sobote soboty saturday");

        internal CzegoSzukam(string tekst, DateTime teraz)
        {
            var s = tekst.Split(new[] { ' ', '\t', ',', ';', '"', '„', '”', '?' }, StringSplitOptions.RemoveEmptyEntries); oryginal.AddRange(s); var p = s.Select(x => Prosto(x).Replace(" ", "")).ToArray(); var d = teraz.Date;
            void W(string napis, string rys, params int[] i) => Warunki.Add(new Warunek { Napis = napis, Rys = rys, Slowa = i.ToList() }); bool czas = false; void Czas1(DateTime a, DateTime b, string napis, params int[] i) { if (czas) return; czas = true; od = a; doT = b; W(napis, null, i); }
            int? Rok(int i) => i >= 0 && i < p.Length && p[i].Length == 4 && int.TryParse(p[i], out int r) && r >= 1980 && r <= teraz.Year ? r : (int?)null; var zuzyte = new HashSet<int>();
            for (int i = 0; i < p.Length; i++)
            {
                var x = p[i]; if (x == "" || zuzyte.Contains(i)) continue; int j = i + 1; string n = j < p.Length ? p[j] : "";
                if ((_ten.Contains(x) || _zeszly.Contains(x)) && n != "" && !czas)
                {
                    bool ten = _ten.Contains(x); zuzyte.Add(j); if (n.StartsWith("tydz", StringComparison.Ordinal) || n.StartsWith("tygodn", StringComparison.Ordinal) || n == "week") { var pon = d.AddDays(-(((int)d.DayOfWeek + 6) % 7)); if (ten) Czas1(pon, pon.AddDays(7), Tr("ten tydzień"), i, j); else Czas1(pon.AddDays(-7), pon, Tr("zeszły tydzień"), i, j); continue; }
                    if (n.StartsWith("miesi", StringComparison.Ordinal) || n == "month") { var m = new DateTime(d.Year, d.Month, 1).AddMonths(ten ? 0 : -1); Czas1(m, m.AddMonths(1), Miesiac(m), i, j); continue; } if (n == "rok" || n == "roku" || n == "year") { int r = d.Year - (ten ? 0 : 1); Czas1(new DateTime(r, 1, 1), new DateTime(r + 1, 1, 1), r.ToString(), i, j); continue; } zuzyte.Remove(j); if (ten) continue;
                }
                if (_miesiace.TryGetValue(x, out int mi) && !czas) { int? r = Rok(j) ?? Rok(i - 1); var m = new DateTime(r ?? d.Year, mi + 1, 1); if (r == null && m > d) m = m.AddYears(-1); if (Rok(j) != null) { zuzyte.Add(j); Czas1(m, m.AddMonths(1), Miesiac(m), i, j); } else Czas1(m, m.AddMonths(1), Miesiac(m), i); continue; }
                if (_dni.TryGetValue(x, out int dn) && !czas) { var t = d.AddDays(-((((int)d.DayOfWeek - dn) % 7 + 7) % 7)); Czas1(t, t.AddDays(1), t.ToString("dddd, d MMMM", Kultura), i); continue; }
                if (x == "dzis" || x == "dzisiaj" || x == "today" || x.StartsWith("dzisiejsz", StringComparison.Ordinal)) { Czas1(d, d.AddDays(1), Tr("dzisiaj"), i); continue; } if (x == "wczoraj" || x == "yesterday" || x.StartsWith("wczorajsz", StringComparison.Ordinal)) { Czas1(d.AddDays(-1), d, Tr("wczoraj"), i); continue; } if (x == "przedwczoraj") { Czas1(d.AddDays(-2), d.AddDays(-1), Tr("przedwczoraj"), i); continue; }
                if (Rok(i) is int rk && !czas && !(j < p.Length && _miesiace.ContainsKey(n))) { Czas1(new DateTime(rk, 1, 1), new DateTime(rk + 1, 1, 1), rk.ToString(), i); continue; } if (Rok(i) != null && !czas) { zuzyte.Add(j); int mr = _miesiace[n]; var m = new DateTime(Rok(i).Value, mr + 1, 1); Czas1(m, m.AddMonths(1), Miesiac(m), i, j); continue; }
                if ((x == "dysk" || x == "dysku" || x == "disk" || x == "drive") && n.Length == 1 && char.IsLetter(n[0]) && Dysk == null) { zuzyte.Add(j); Dysk = char.ToUpperInvariant(n[0]) + ":"; W(Tr("Dysk ") + Dysk, "dyski", i, j); continue; }
                if (roz == null && !foldery)
                {
                    if (_folder.Contains(x)) { foldery = true; W(Tr("Foldery"), "pliki", i); continue; } var ro = _rodzaje.FirstOrDefault(q => q.poczatki.Split(' ').Any(z => x.StartsWith(z, StringComparison.Ordinal))); if (ro.nazwa != null) { roz = ro.r; W(Tr(ro.nazwa), ro.rys, i); continue; }
                    var e = "." + x; if (Zdjecia.Contains(e) || Filmy.Contains(e) || Muzyka.Contains(e) || Paczki.Contains(e) || Dokumenty.Contains(e) && x != "key" && x != "pages" && x != "numbers") { roz = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { e }; if (x == "jpg") roz.Add(".jpeg"); W(x.ToUpperInvariant(), null, i); continue; }
                }
                if (_pomin.Contains(x) || slowa.Count >= 8) continue; slowa.Add(Rdzen(x)); W(s[i], null, i);
            }
        }
        // tekst bez zdjętego warunku
        internal string Bez(Warunek w) => string.Join(" ", Warunki.Where(x => x != w).SelectMany(x => x.Slowa).OrderBy(i => i).Select(i => oryginal[i]));
        internal static string Miesiac(DateTime m) => char.ToUpper(m.ToString("MMMM", Kultura)[0]) + m.ToString("MMMM", Kultura).Substring(1) + " " + m.Year;
        internal static System.Globalization.CultureInfo Kultura => System.Globalization.CultureInfo.GetCultureInfo(Tr("pl-PL"));
        // „koncertu” ma znaleźć „Koncerty”: porównuje się początek słowa bez końcówki
        internal static string Rdzen(string x) => x.Length <= 4 || x.Any(char.IsDigit) ? x : x.Substring(0, Math.Max(4, x.Length - 2));

        internal bool Rodzaj(bool katalog, string r) => foldery ? katalog : roz != null ? !katalog && roz.Contains(r) : !katalog || slowa.Count > 0;
        internal bool Czas(DateTime k) => k >= od && k < doT;
        // które słowa są w nazwie, po jednym bicie na słowo
        internal int Pasuje(string nazwa, bool literowki)
        {
            if (slowa.Count == 0) return 0; var n = " " + Prosto(nazwa); int w = 0; for (int i = 0; i < slowa.Count; i++) if (n.IndexOf(" " + slowa[i], StringComparison.Ordinal) >= 0 || slowa[i].Length >= 5 && n.IndexOf(slowa[i], StringComparison.Ordinal) >= 0 || literowki && n.Split(' ').Any(x => Szukanie.Blisko(slowa[i], x))) w |= 1 << i; return w;
        }
        // jak Szukanie.Prosto, ale bez rozkładania liter na części, bo tu idzie przez setki tysięcy nazw
        static readonly char[] _male = Male(); static char[] Male() { var t = new char[0x250]; for (int i = 0; i < t.Length; i++) { char c = (char)i; var f = c.ToString().Normalize(NormalizationForm.FormD)[0]; f = c == 'ł' || c == 'Ł' ? 'l' : f; t[i] = char.IsLetterOrDigit(f) ? char.ToLowerInvariant(f) : ' '; } return t; }
        internal static string Prosto(string s)
        {
            var b = new char[s.Length]; int n = 0; bool przerwa = false; foreach (var c in s) { char x = c < _male.Length ? _male[c] : char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' '; if (x == ' ') { przerwa = n > 0; continue; } if (przerwa) { if (n == b.Length) break; b[n++] = ' '; przerwa = false; } if (n == b.Length) break; b[n++] = x; } return new string(b, 0, n);
        }
    }
}
