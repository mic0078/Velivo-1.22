using System;

namespace VelivoAsystent
{
    // 🔊↔🎙 Velivo Vox - czyj to dźwięk: z tego, co komputer właśnie gra (głos Asystenta, film, telewizja), przewiduje, jak głośno powinno to wrócić
    // do mikrofonu (pogłos pokoju uczony na bieżąco, 36 odstępów po 10 ms). Wyraźnie więcej niż przewidziane = odezwał się człowiek.
    // Dzięki temu film nie budzi Asystenta, a Twój głos od razu przerywa jego mówienie (właściciel 2026-12-22). Tylko głośność - nic nie jest nagrywane.
    sealed class Echo
    {
        const int N = 512, K = 36;
        readonly double[] gra = new double[N], h = new double[K], x = new double[K]; readonly long[] kiedy = new long[N];
        readonly object blok = new object(); readonly bool[] okno = new bool[30]; int znane, ponad, oi; double szum = 1e-7, blad = 1;

        // co komputer gra: energia ramki 10 ms i jej numer
        internal void Gra(long t, double e) { lock (blok) { int i = (int)(t % N); if (kiedy[i] != t) { kiedy[i] = t; gra[i] = e; } else gra[i] = Math.Max(gra[i], e); } }

        // true = tej ramki mikrofonu głośniki nie tłumaczą
        internal bool Czlowiek(long t, double mik)
        {
            lock (blok)
            {
                double nor = 0, p = 0, naj = 0;
                for (int k = 0; k < K; k++) { long c = t - k; int i = (int)(((c % N) + N) % N); x[k] = c >= 0 && kiedy[i] == c ? gra[i] : 0; nor += x[k] * x[k]; p += h[k] * x[k]; if (x[k] > naj) naj = x[k]; }
                if (naj < 1e-6) { szum += (mik - szum) * (mik < szum ? 0.05 : mik > 8 * szum ? 0.002 : 0.02); return mik > 6 * szum; }
                p += szum; bool obcy = znane > 150 && mik > p * (3 + 2 * blad);
                double r = mik - p, krok = znane < 150 ? 0.5 : obcy ? 0.004 : 0.12;   // głosu człowieka prawie się nie uczy
                for (int k = 0; k < K; k++) h[k] = Math.Max(0, h[k] + krok * r * x[k] / (nor + 1e-12));
                if (!obcy) blad += (Math.Min(3, mik / p) - blad) * 0.01; znane++;
                return obcy;
            }
        }

        // odezwał się w trakcie mówienia Asystenta: co najmniej 0,16 s głosu w ostatnich 0,3 s
        internal bool Wtracil(bool c)
        {
            if (okno[oi]) ponad--; okno[oi] = c; if (c) ponad++; oi = (oi + 1) % okno.Length;
            if (ponad < 16) return false; Od(); return true;
        }
        internal void Od() { Array.Clear(okno, 0, okno.Length); ponad = 0; }
    }
}
