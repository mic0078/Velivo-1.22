using System;
using System.Globalization;

namespace VelivoOrbit
{
    // 🧮 działanie wpisane w szukaniu: + - * / x × ÷ : ^ ( ) i procent („15% z 200”). Tylko całe, poprawne działanie; zwykłe słowa, daty z kropkami i same liczby to nie działanie
    static class Liczenie
    {
        internal static string Wynik(string t)
        {
            if (t.Length > 80) return null; var l = new Czytanie(t.ToLowerInvariant().Replace("−", "-").Replace("–", "-").Replace("×", "*").Replace("÷", "/")); double w; try { w = l.Calosc(); } catch (FormatException) { return null; }
            if (!l.Dzialanie || double.IsNaN(w) || double.IsInfinity(w)) return null; w = Math.Abs(w) >= 1e15 ? w : (double)Math.Round((decimal)w, 10); return w.ToString(Math.Abs(w) >= 1e15 ? "G10" : "#,##0.##########", CultureInfo.CurrentCulture).Replace('\u00a0', ' ').Replace('\u202f', ' ');
        }
        sealed class Czytanie
        {
            readonly string s; int i, glebokosc; internal bool Dzialanie;
            internal Czytanie(string s) { this.s = s; }
            char Znak() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; return i < s.Length ? s[i] : '\0'; }
            bool Jest(char c) { if (Znak() != c) return false; i++; return true; }
            internal double Calosc() { var w = Suma(); if (Znak() != '\0') throw new FormatException(); return w; }
            double Suma() { if (++glebokosc > 40) throw new FormatException(); var w = Iloczyn(); while (true) { if (Jest('+')) w += Iloczyn(); else if (Jest('-')) w -= Iloczyn(); else { glebokosc--; return w; } Dzialanie = true; } }
            double Iloczyn() { var w = Potega(); while (true) { if (Jest('*') || Jest('x')) w *= Potega(); else if (Jest('/') || Jest(':')) w /= Potega(); else return w; Dzialanie = true; } }
            double Potega() { bool minus = false; while (Znak() == '-' || Znak() == '+') { if (++glebokosc > 40) throw new FormatException(); if (s[i++] == '-') minus = !minus; } var w = Czynnik(); if (Jest('^')) { Dzialanie = true; if (++glebokosc > 40) throw new FormatException(); w = Math.Pow(w, Potega()); } return minus ? -w : w; }
            double Czynnik()
            {
                double w; if (Jest('(')) { w = Suma(); if (!Jest(')')) throw new FormatException(); } else w = Liczba();
                if (!Jest('%')) return w; w /= 100; Dzialanie = true; Znak(); int l = string.CompareOrdinal(s, i, "z ", 0, 2) == 0 ? 2 : string.CompareOrdinal(s, i, "of ", 0, 3) == 0 ? 3 : 0; if (l == 0) return w; i += l; return w * Czynnik();
            }
            double Liczba() { Znak(); int p = i, kropek = 0; while (i < s.Length && (s[i] >= '0' && s[i] <= '9' || s[i] == '.' || s[i] == ',')) { if (s[i] == '.' || s[i] == ',') kropek++; i++; } if (i == p || kropek > 1 || !double.TryParse(s.Substring(p, i - p).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var w)) throw new FormatException(); return w; }
        }
    }
}
