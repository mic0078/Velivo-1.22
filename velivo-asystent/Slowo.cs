using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VelivoAsystent
{
    // 🎙 słowo „Velivo” Twoim głosem: model mowy go nie zna, więc program uczy się wzoru z kilku nagrań (widmo mel, porównanie DTW).
    // Działa w tle tylko na odcinkach z głosem (cisza nic nie liczy), nic nie wysyła; wzory w %LOCALAPPDATA%\Velivo\Asystent\velivo-wzor.bin.
    static class Slowo
    {
        internal const int Hz = 16000;
        internal const int Pasma = 24;
        const int Ramka = 400, Krok = 160, Fft = 512;

        // cechy: log-energia w 24 pasmach mel co 10 ms, bez średniej (głośność i mikrofon nie zmieniają wyniku)
        internal static float[][] Cechy(short[] p)
        {
            int n = (p.Length - Ramka) / Krok + 1; if (n < 5) return null;
            var w = new float[n][]; var re = new double[Fft]; var im = new double[Fft];
            var sr = new double[Pasma];
            for (int i = 0; i < n; i++)
            {
                Array.Clear(re, 0, Fft); Array.Clear(im, 0, Fft);
                for (int k = 0; k < Ramka; k++) re[k] = p[i * Krok + k] / 32768.0 * (0.54 - 0.46 * Math.Cos(2 * Math.PI * k / (Ramka - 1)));
                FftL(re, im);
                var f = new float[Pasma];
                for (int b = 0; b < Pasma; b++)
                {
                    double s = 0; int a = Mel[b], c = Mel[b + 1], d = Mel[b + 2];
                    for (int k = a; k < d; k++) { double wg = k < c ? (k - a + 1.0) / (c - a + 1) : (d - k) / (double)(d - c); s += wg * (re[k] * re[k] + im[k] * im[k]); }
                    f[b] = (float)Math.Log(s + 1e-10); sr[b] += f[b];
                }
                w[i] = f;
            }
            for (int b = 0; b < Pasma; b++) { float m = (float)(sr[b] / n); for (int i = 0; i < n; i++) w[i][b] -= m; }
            return w;
        }

        // ile głośnych ramek ma ton głosu (powtarzalność fali 70–400 Hz): mowa ma go zawsze, także niewyraźna i sepleniąca; szmer, oddech, stuknięcie, klawiatura - nie
        // (właściciel 2026-12-22: Asystent włączał się sam w ciszy)
        internal static double Ton(short[] p)
        {
            const int okno = 480; int n = 0, glos = 0; double naj = 0; var en = new List<double>();
            for (int i = 0; i + okno + Hz / 70 < p.Length; i += Ramka) { double e = 0; for (int k = 0; k < okno; k++) e += p[i + k] * (double)p[i + k]; en.Add(e); naj = Math.Max(naj, e); }
            for (int r = 0; r < en.Count; r++)
            {
                if (en[r] < naj * 0.03) continue; n++;
                int i = r * Ramka; double sr = 0; for (int k = 0; k < okno; k++) sr += p[i + k]; sr /= okno; double best = 0;
                for (int t = Hz / 400; t <= Hz / 70; t++)
                {
                    double x = 0, a = 0, b = 0;
                    for (int k = 0; k < okno; k += 2) { double u = p[i + k] - sr, v = p[i + k + t] - sr; x += u * v; a += u * u; b += v * v; }
                    if (a > 0 && b > 0) best = Math.Max(best, x / Math.Sqrt(a * b));
                }
                if (best > 0.6) glos++;
            }
            return n == 0 ? 0 : glos / (double)n;
        }

        static readonly int[] Mel = PasmaMel();
        static int[] PasmaMel()
        {
            double m(double hz) => 2595 * Math.Log10(1 + hz / 700);
            double h(double me) => 700 * (Math.Pow(10, me / 2595) - 1);
            var r = new int[Pasma + 2]; double lo = m(100), hi = m(7000);
            for (int i = 0; i < r.Length; i++) r[i] = (int)Math.Floor(h(lo + (hi - lo) * i / (Pasma + 1)) * Fft / Hz);
            for (int i = 1; i < r.Length; i++) if (r[i] <= r[i - 1]) r[i] = r[i - 1] + 1;   // wąskie pasma na dole - co najmniej jeden prążek
            return r;
        }

        static void FftL(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { var t = re[i]; re[i] = re[j]; re[j] = t; } }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int u = i + k, v = u + len / 2;
                        double tr = re[v] * cr - im[v] * ci, ti = re[v] * ci + im[v] * cr;
                        re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti;
                        double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
                    }
                }
            }
        }

        // DTW: średni koszt ścieżki (odległość euklidesowa ramek); różne tempo mówienia nie przeszkadza
        internal static double Dtw(float[][] a, float[][] b)
        {
            int n = a.Length, m = b.Length;
            if (n > 2 * m || m > 2 * n) return double.MaxValue;   // dwa razy dłuższe/krótsze - to nie to słowo
            var prev = new double[m + 1]; var cur = new double[m + 1]; var pl = new int[m + 1]; var cl = new int[m + 1];
            for (int j = 1; j <= m; j++) prev[j] = double.MaxValue;
            for (int i = 1; i <= n; i++)
            {
                cur[0] = double.MaxValue;
                for (int j = 1; j <= m; j++)
                {
                    double d = 0; var x = a[i - 1]; var y = b[j - 1];
                    for (int k = 0; k < Pasma; k++) { double t = x[k] - y[k]; d += t * t; }
                    d = Math.Sqrt(d);
                    double best = prev[j - 1]; int bl = pl[j - 1];
                    if (prev[j] < best) { best = prev[j]; bl = pl[j]; }
                    if (cur[j - 1] < best) { best = cur[j - 1]; bl = cl[j - 1]; }
                    cur[j] = best + d; cl[j] = bl + 1;
                }
                var t1 = prev; prev = cur; cur = t1; var t2 = pl; pl = cl; cl = t2;
            }
            return prev[m] / Math.Max(1, pl[m]);
        }

        // 🎙 słowo „Velivo” i polecenia Twoim głosem (właściciel 2026-12-22: zmieniona wymowa po urazie języka, barwa i intonacja te same) -
        // każde ma swój wzór z Twoich nagrań; model mowy jest tylko zapasem (tytuły, imiona)
        internal static readonly Wzor Velivo = new Wzor("velivo-wzor.bin", 5);
        internal static readonly (string Klucz, string Pl, string En, string Tekst)[] Lista =
        {
            ("cukier", "Cukier", "Sugar", "cukier"), ("filmy", "Filmy i TV", "Films and TV", "filmy"), ("rozmowy", "Rozmowy", "Chats", "rozmowy"),
            ("zadzwon", "Zadzwoń", "Call", "zadzwoń"), ("poczta", "Poczta", "Mail", "otwórz pocztę"), ("czytaj", "Czytaj", "Read", "przeczytaj"),
            ("lupa", "Lupa", "Magnifier", "lupa"), ("pomoc", "Pomoc SOS", "SOS help", "pomoc"), ("pauza", "Pauza", "Pause", "pauza"),
            ("dalej", "Dalej", "Resume", "dalej"), ("glosniej", "Głośniej", "Louder", "głośniej"), ("ciszej", "Ciszej", "Quieter", "ciszej"), ("stop", "Stop", "Stop", "stop"),
        };
        internal static readonly Dictionary<string, Wzor> Polecenia = Lista.ToDictionary(x => x.Klucz, x => new Wzor("polecenie-" + x.Klucz + ".bin", 3));
        internal static bool Gotowe => Velivo.Gotowe;
        internal static double Prog => Velivo.Prog;
        internal static double Odleglosc(float[][] c) => Velivo.Odleglosc(c);
        internal static void Naucz(List<float[][]> n) => Velivo.Naucz(n);
        internal static void Zapomnij() => Velivo.Zapomnij();
        internal static void Wczytaj() { Velivo.Wczytaj(); foreach (var w in Polecenia.Values) w.Wczytaj(); }

        // polecenie z nagrania: najbliższy wzór w swoim progu i wyraźnie bliższy niż drugi (dwa podobne = niepewne → model mowy)
        internal static string Rozpoznaj(float[][] c, out double dist)
        {
            dist = double.MaxValue; string naj = null; double drugi = double.MaxValue;
            foreach (var x in Lista)
            {
                var w = Polecenia[x.Klucz]; if (!w.Gotowe) continue;
                double d = w.Odleglosc(c); if (d > w.Prog) continue;
                double wz = d / w.Prog;   // względem progu - polecenia o różnej długości porównywalne
                if (wz < dist) { drugi = dist; dist = wz; naj = x.Klucz; } else if (wz < drugi) drugi = wz;
            }
            return naj != null && dist < drugi * 0.85 ? naj : null;
        }
    }

    // wzór jednego słowa / polecenia: nagrania (widmo mel), próg z ich wzajemnych odległości, plik w folderze Asystenta;
    // uczy się dalej sam: pewne trafienie (wyraźnie w progu) dokłada się do wzoru, najstarsze wypada - wzór nadąża za zmianą głosu
    class Wzor
    {
        readonly string plik; readonly int min, nagran;
        internal List<float[][]> Wzory = new List<float[][]>();
        internal double Prog;
        const int Max = 8;
        internal Wzor(string nazwa, int min) { plik = Path.Combine(Mowa.Folder, nazwa); nagran = min; this.min = Math.Min(min, 3); }
        internal bool Gotowe => Wzory.Count >= min && Prog > 0;

        // budzi tylko, gdy dźwięk ma długość podobną do nagrań (0,7–1,5 ×) i pasuje do co najmniej 2 z nich (jedno przypadkowe podobieństwo nie wystarcza)
        // - zwraca drugą najmniejszą odległość (porównywaną z progiem) albo „za krótko/za długo”
        internal double Odleglosc(float[][] c)
        {
            if (Wzory.Count == 0) return double.MaxValue;
            double sr = 0; foreach (var w in Wzory) sr += w.Length; sr /= Wzory.Count;
            if (c.Length < sr * 0.7 || c.Length > sr * 1.5) return double.MaxValue;
            var d = Wzory.Select(w => Slowo.Dtw(c, w)).OrderBy(x => x).ToList();
            return d.Count > 1 ? d[1] : d[0];
        }

        // próg z nagrań: nagrania tego samego słowa są do siebie podobne - wzór przyjmuje to, co bliżej niż najdalsza para nagrań z zapasem 15 %
        // (było 35 % i jedno trafienie - właściciel 2026-12-20: budził się sam, bez słowa); liczony przy każdym wczytaniu, więc dawne wzory dostają nowy próg bez ponownej nauki
        static double ProgZ(List<float[][]> n)
        {
            double max = 0;
            for (int i = 0; i < n.Count; i++) for (int j = i + 1; j < n.Count; j++) max = Math.Max(max, Slowo.Dtw(n[i], n[j]));
            return max * 1.15;
        }

        internal void Naucz(List<float[][]> nagrania)
        {
            Wzory = nagrania; Prog = ProgZ(nagrania); Zapisz();
            Mowa.Dziennik("nauka " + Path.GetFileNameWithoutExtension(plik) + ": wzór z " + nagrania.Count + " nagrań, próg " + Prog.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        // pewne trafienie (≤ 80 % progu) dokłada się do wzoru; próg liczony od nowa - wzór idzie za Twoim głosem, nie rośnie bez końca
        internal void Douczy(float[][] c, double d)
        {
            if (!Gotowe || d > Prog * 0.8) return;
            var n = new List<float[][]>(Wzory) { c }; if (n.Count > Max) n.RemoveAt(0);
            var p = ProgZ(n); if (p > Prog) return;   // nauka może wzór tylko zacieśnić - próg sam rósł (9 → 11,8) i Asystent budził się w ciszy (właściciel 2026-12-22)
            Wzory = n; Prog = p; Zapisz();
        }

        // nagranie dopisane bez sprawdzania progu (moje polecenia: pierwsze nagranie i kolejne potwierdzone użycia), najstarsze wypada
        internal void Dodaj(float[][] c)
        {
            var n = new List<float[][]>(Wzory) { c }; if (n.Count > Max) n.RemoveAt(0);
            Wzory = n; Prog = ProgZ(n); Zapisz();
        }

        internal void Zapomnij() { Wzory = new List<float[][]>(); Prog = 0; try { File.Delete(plik); } catch (Exception) { } }

        void Zapisz()
        {
            try
            {
                Directory.CreateDirectory(Mowa.Folder);
                using (var w = new BinaryWriter(File.Create(plik)))
                {
                    w.Write(2); w.Write(Prog); w.Write(Wzory.Count);
                    foreach (var z in Wzory) { w.Write(z.Length); foreach (var f in z) foreach (var v in f) w.Write(v); }
                }
            }
            catch (Exception) { }
        }

        internal void Wczytaj()
        {
            try
            {
                if (!File.Exists(plik)) return;
                using (var r = new BinaryReader(File.OpenRead(plik)))
                {
                    int wer = r.ReadInt32(); if (wer != 1 && wer != 2) return;
                    r.ReadDouble(); int n = r.ReadInt32(); var l = new List<float[][]>();
                    for (int i = 0; i < n; i++) { int k = r.ReadInt32(); var z = new float[k][]; for (int j = 0; j < k; j++) { z[j] = new float[Slowo.Pasma]; for (int b = 0; b < Slowo.Pasma; b++) z[j][b] = r.ReadSingle(); } l.Add(z); }
                    if (wer == 1 && nagran > 1 && l.Count > nagran) l = l.Take(nagran).ToList();   // dawny zapis: przypadkowe dźwięki dopisane po Twoich nagraniach rozluźniały próg - zostają same nagrania
                    Wzory = l; Prog = ProgZ(l);
                }
            }
            catch (Exception) { Wzory = new List<float[][]>(); Prog = 0; }
        }
    }
}
