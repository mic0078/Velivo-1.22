using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Velivo
{
    // 🔎 dopasowanie tego, co powiedział użytkownik (model mowy Velivo Asystenta), do nazw: kanały, filmy (Odtwarzacz), osoby (Komunikator)
    static class Dopasowanie
    {
        // porównanie mowy z nazwą: małe litery, bez ogonków i znaków, liczebniki jako cyfry („tvp jeden” = „TVP 1 HD”, „tvn dwadzieścia cztery” = „TVN 24”);
        // dokładna nazwa (bez „hd”, „pl”…) = 1, nazwa zawierająca powiedziane słowa = 0,9–1 (krótsza wyżej), inaczej średnia podobieństwa słów (odległość edycyjna)
        internal static readonly Dictionary<string, int> Liczebniki = new Dictionary<string, int>
        {
            ["zero"] = 0, ["jeden"] = 1, ["jedynka"] = 1, ["dwa"] = 2, ["dwojka"] = 2, ["trzy"] = 3, ["trojka"] = 3, ["cztery"] = 4, ["czworka"] = 4, ["piec"] = 5, ["piatka"] = 5, ["szesc"] = 6, ["siedem"] = 7, ["osiem"] = 8, ["dziewiec"] = 9, ["dziesiec"] = 10,
            ["jedenascie"] = 11, ["dwanascie"] = 12, ["trzynascie"] = 13, ["czternascie"] = 14, ["pietnascie"] = 15, ["szesnascie"] = 16, ["siedemnascie"] = 17, ["osiemnascie"] = 18, ["dziewietnascie"] = 19,
            ["dwadziescia"] = 20, ["trzydziesci"] = 30, ["czterdziesci"] = 40, ["piecdziesiat"] = 50, ["szescdziesiat"] = 60, ["siedemdziesiat"] = 70, ["osiemdziesiat"] = 80, ["dziewiecdziesiat"] = 90,
            ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["twenty"] = 20
        };
        internal static readonly HashSet<string> Dodatki = new HashSet<string> { "hd", "fhd", "uhd", "sd", "4k", "pl", "hevc", "tv" };
        internal static string Norm(string s)
        {
            var d = (s ?? "").ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD); var b = new StringBuilder();
            foreach (var ch in d) { if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue; b.Append(char.IsLetterOrDigit(ch) ? ch : ' '); }
            var w = new List<string>();
            foreach (var x in b.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Liczebniki.TryGetValue(x, out var n)) { w.Add(x); continue; }
                if (w.Count > 0 && n < 10 && int.TryParse(w[w.Count - 1], out var p) && p >= 20 && p % 10 == 0) w[w.Count - 1] = (p + n).ToString();   // „dwadzieścia cztery” = 24
                else w.Add(n.ToString());
            }
            return string.Join(" ", w);
        }
        // brzmienie zamiast pisowni: model mowy zapisuje tytuł tak, jak go słyszy („matriks” = „Matrix”, „szerlok” = „Sherlock”, „dżoker” = „Joker”)
        static string Fon(string w)
        {
            var b = new StringBuilder(w.Replace("dz", "j").Replace("sch", "s").Replace("sh", "s").Replace("sz", "s").Replace("cz", "c").Replace("ch", "h").Replace("ph", "f").Replace("th", "t")
                .Replace("ck", "k").Replace("qu", "kw").Replace("x", "ks").Replace("w", "v").Replace("y", "i").Replace("j", "i").Replace("rz", "z").Replace("q", "k"));
            for (int i = b.Length - 1; i > 0; i--) if (b[i] == b[i - 1]) b.Remove(i, 1);   // podwójne litery jak pojedyncze
            return b.ToString();
        }

        // podobieństwo brzmienia dwóch słów 0–1 („przylądarka” = „przeglądarka”) - bez obniżki, do słów poleceń
        internal static double Brzmienie(string a, string b)
        {
            var x = Fon(Norm(a)); var y = Fon(Norm(b)); return 1 - Lev(x, y) / (double)Math.Max(1, Math.Max(x.Length, y.Length));
        }

        internal static double Podobne(string q, string n)
        {
            if (n.Length == 0) return 0;
            var bez = string.Join(" ", n.Split(' ').Where(x => !Dodatki.Contains(x))); if (bez.Length == 0) bez = n;
            if (q == bez || q == n) return 1;
            if ((" " + n + " ").Contains(" " + q + " ")) return 0.9 + 0.1 * q.Length / n.Length;
            var nw = n.Split(' '); var qw = q.Split(' ').Where(x => x.Length > 1 || char.IsDigit(x[0])).ToArray(); if (qw.Length == 0) qw = q.Split(' ');   // „o”, „w” - wtrącenia modelu mowy
            double suma = 0;
            foreach (var w in qw) { var fw = Fon(w); suma += nw.Max(x => { var fx = Fon(x); return 1 - Lev(fw, fx) / (double)Math.Max(1, Math.Max(fw.Length, fx.Length)); }); }
            // model mowy dzieli i skleja słowa inaczej („amator” → „o matur”): całość bez odstępów porównana z 1–3 kolejnymi słowami nazwy
            var fq = Fon(q.Replace(" ", "")); double razem = 0;
            for (int i = 0; i < nw.Length; i++) for (int k = 1; k <= 3 && i + k <= nw.Length; k++)
            { var fx = Fon(string.Concat(nw.Skip(i).Take(k))); razem = Math.Max(razem, 1 - Lev(fq, fx) / (double)Math.Max(1, Math.Max(fq.Length, fx.Length))); }
            suma = Math.Max(suma, razem * qw.Length);
            return suma / qw.Length * 0.9;   // podobne, ale nie dokładne - zawsze niżej niż trafienie słowo w słowo
        }

        // odległość edycyjna (Levenshtein) - też sprawdzanie podróbek adresów banków (Bank.cs)
        internal static int Lev(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
    }
}
