using System;
using System.Collections.Generic;
using System.Linq;

namespace VelivoAsystent
{
    // 🧠 własna AI Velivo Vox (Velivo Labs - MichAel; właściciel 2026-12-22): mała sieć neuronowa w naszym kodzie - bez obcych modeli, plików i pobierania.
    // Uczy się na komputerze użytkownika po starcie (w tle, kilka sekund) z naszych zdań (Vox, VoxNauka) i ze zdań, których nauczył użytkownik; po każdej poprawce uczy się dalej.
    // Wejście: słowa, ich początki i kawałki po 3 litery (odmiana i niewyraźne końcówki nie przeszkadzają), pary słów; ukryte 48; wyjście: czynność albo „nic” (rozmowa).
    sealed class VoxAi
    {
        const int Wej = 8192, Ukr = 48;
        readonly string[] kl; readonly float[] e = new float[Wej * Ukr], v, b; readonly Random los;
        internal int Zdan;

        internal VoxAi(IEnumerable<string> czynnosci, int ziarno) { los = new Random(ziarno); kl = czynnosci.Distinct().ToArray(); v = new float[kl.Length * Ukr]; b = new float[kl.Length]; for (int i = 0; i < e.Length; i++) e[i] = (float)(los.NextDouble() - 0.5) / 8; }

        static int Skrot(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; return (int)(h % Wej); }
        internal static int[] Cechy(IList<string> sl)
        {
            var l = new HashSet<int>(); string p = "^";
            foreach (var s0 in sl)
            {
                var s = Vox.Bez(s0); l.Add(Skrot("w" + s)); if (s.Length > 4) l.Add(Skrot("p" + s.Substring(0, 4))); if (s.Length > 6) l.Add(Skrot("q" + s.Substring(0, 6)));
                var o = "<" + s + ">"; for (int i = 0; i + 3 <= o.Length; i++) l.Add(Skrot("t" + o.Substring(i, 3)));
                l.Add(Skrot("d" + p + "|" + s)); p = s;
            }
            l.Add(Skrot("d" + p + "|$")); return l.ToArray();
        }

        float[] Licz(int[] x, float[] h, float[] w)
        {
            Array.Clear(h, 0, Ukr); foreach (var i in x) for (int k = 0, o = i * Ukr; k < Ukr; k++) h[k] += e[o + k];
            float n = 1f / (float)Math.Sqrt(Math.Max(1, x.Length)); for (int k = 0; k < Ukr; k++) h[k] = (float)Math.Tanh(h[k] * n);
            float mx = float.MinValue; for (int c = 0; c < kl.Length; c++) { float s = b[c]; for (int k = 0, o = c * Ukr; k < Ukr; k++) s += v[o + k] * h[k]; w[c] = s; if (s > mx) mx = s; }
            float sum = 0; for (int c = 0; c < w.Length; c++) sum += w[c] = (float)Math.Exp(w[c] - mx); for (int c = 0; c < w.Length; c++) w[c] /= sum;
            return w;
        }

        internal void Ucz(List<(string a, IList<string> sl, float waga)> zdania, int epok, float krok, Func<IList<string>, Random, IList<string>> psuj)
        {
            var ile = new int[kl.Length]; var ds = zdania.Select(z => (c: Array.IndexOf(kl, z.a), z.sl, z.waga)).Where(z => z.c >= 0).ToArray(); foreach (var z in ds) ile[z.c]++; Zdan = ds.Length;
            var h = new float[Ukr]; var w = new float[kl.Length]; var g = new float[Ukr];
            for (int ep = 0; ep < epok; ep++)
            {
                float lr = krok * (1 - 0.8f * ep / epok); for (int i = ds.Length - 1; i > 0; i--) { int j = los.Next(i + 1); var t = ds[i]; ds[i] = ds[j]; ds[j] = t; }
                foreach (var z in ds)
                {
                    var x = Cechy(psuj == null ? z.sl : psuj(z.sl, los)); if (x.Length == 0) continue; Licz(x, h, w);
                    float r = lr * z.waga * (float)Math.Min(2, Math.Sqrt(20.0 / ile[z.c])); Array.Clear(g, 0, Ukr);
                    for (int c = 0; c < kl.Length; c++) { float d = w[c] - (c == z.c ? 0.95f : 0.05f / (kl.Length - 1)); for (int k = 0, o = c * Ukr; k < Ukr; k++) { g[k] += d * v[o + k]; v[o + k] -= r * d * h[k]; } b[c] -= r * d; }
                    float n = r / (float)Math.Sqrt(x.Length) * 3; for (int k = 0; k < Ukr; k++) g[k] *= (1 - h[k] * h[k]) * n; foreach (var i in x) for (int k = 0, o = i * Ukr; k < Ukr; k++) e[o + k] -= g[k];
                }
            }
        }

        internal Dictionary<string, float> Ocena(IList<string> sl) { var w = Licz(Cechy(sl), new float[Ukr], new float[kl.Length]); var d = new Dictionary<string, float>(); for (int c = 0; c < kl.Length; c++) d[kl[c]] = w[c]; return d; }
    }
}
