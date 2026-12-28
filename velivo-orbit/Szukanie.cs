using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VelivoOrbit
{
    // 🔎 jak dobrze nazwa pasuje do tego, co ktoś wpisał: bez wielkości liter i ogonków, słowa w dowolnej kolejności, skrót z pierwszych liter, jedna-dwie literówki
    static class Szukanie
    {
        internal static string Prosto(string s)
        {
            var b = new StringBuilder(); foreach (var c in s.Replace('ł', 'l').Replace('Ł', 'L').Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
            return string.Join(" ", b.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
        // 0 = nie pasuje; im więcej, tym lepiej
        internal static int Ocena(string nazwa, string pytanie)
        {
            string n = Prosto(nazwa), q = Prosto(pytanie); if (q == "" || n == "") return 0; if (n == q) return 100; if (n.StartsWith(q, StringComparison.Ordinal)) return 90; var sn = n.Split(' '); var sq = q.Split(' ');
            if (sq.All(x => sn.Any(y => y.StartsWith(x, StringComparison.Ordinal)))) return 80; string nz = n.Replace(" ", ""), qz = q.Replace(" ", ""); if (nz.StartsWith(qz, StringComparison.Ordinal)) return 75; if (q.Length > 1 && n.Contains(q)) return 65; if (qz.Length > 2 && nz.Contains(qz)) return 60;
            if (qz.Length > 1 && qz.Length <= 5 && sn.Length >= qz.Length && string.Concat(sn.Select(x => x[0])).StartsWith(qz, StringComparison.Ordinal)) return 55;
            // literówki: każde wpisane słowo podobne do początku któregoś słowa nazwy
            if (sq.All(x => sn.Any(y => Blisko(x, y)))) return 40; return qz.Length > 4 && Blisko(qz, nz) ? 35 : 0;
        }
        internal static bool Blisko(string x, string y) { if (y.StartsWith(x, StringComparison.Ordinal)) return true; int ile = x.Length >= 8 ? 2 : x.Length >= 4 ? 1 : 0; if (ile == 0 || y.Length < x.Length - ile) return false; for (int d = Math.Max(1, x.Length - ile); d <= Math.Min(y.Length, x.Length + ile); d++) if (Roznica(x, y.Substring(0, d)) <= ile) return true; return false; }
        // zamienione sąsiednie litery liczą się jak jedna pomyłka
        static int Roznica(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) { int k = a[i - 1] == b[j - 1] ? 0 : 1; d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + k); if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1); }
            return d[a.Length, b.Length];
        }
        // nazwa albo plik programu („winword” znajdzie Worda)
        internal static int Ocena(Rzecz r, string q) { int o = Ocena(r.Nazwa.Split('\n')[0], q); if (o >= 60 || !r.Program || r.Cel.Length < 5) return o; try { return Math.Max(o, Ocena(Path.GetFileNameWithoutExtension(r.Cel), q) * 3 / 4); } catch (ArgumentException) { return o; } }
    }
}
