using System;

namespace Velivo
{
    // 🤖 FULL AUTO - jeden kontroler nad istniejącym silnikiem (regulator LUFS, kompresor, „Bardzo ciche”, limiter True Peak zostają te same):
    //    co 0,1 s (osobny wątek, nie wątek dźwięku) mierzy źródło - osobno poziom MOWY i poziom TŁA (muzyka / efekty, z rozpoznania Velivo Sonic SI),
    //    szczyty i szum - i raz na sekundę ustala RAZEM ustawienia kompresora i podbicia cichych nagrań. Regulator LUFS (prowadzony mową przez SI)
    //    dociąga wynik do celu. Decyzje z histerezą (stan musi trwać 5 s), parametry zmieniają się płynnie - bez skoków i pompowania.
    //    Stany: dobry miks - bez kompresji (minimum ingerencji); głośny lektor nad cichym tłem - kompresja tylko ponad poziomem mowy, regulator podciąga
    //    całość, więc tło staje się słyszalne; duża dynamika (wybuchy) - kompresja ponad dialogiem; cichy film - podbicie, ale tylko tyle, na ile pozwala szum.
    //    Oddzielić głosu od muzyki w zwykłym miksie stereo się nie da - sterowanie jest w czasie (kiedy mówi, kiedy nie), nie w paśmie.
    public sealed class AbAuto
    {
        public volatile bool On;
        public volatile string Opis = "";
        double S = double.NaN, B = double.NaN, Lc = double.NaN, P = -70, N = -40;   // poziomy źródła (LUFS chwilowe, uśrednione ok. 15 s): mowa, tło, całość; szczyty; szum
        double nS, nB, nL; int tick, bieg; AbSi.Rodzaj ost; string stan = "dobry", kand; int kandN;
        DynDetection det = DynDetection.Peak; float thr = -20, ratio = 4, att = 10, rel = 150, knee = 6, mix = 60, mk = 2, expThr = -60, quiet, tgt;   // to, co teraz pracuje (płynne dochodzenie do wartości docelowych)

        public void Reset() { S = B = Lc = double.NaN; P = -70; N = -40; nS = nB = nL = 0; stan = "dobry"; kand = null; kandN = 0; thr = -20; ratio = 4; mix = 60; mk = 2; quiet = 0; tgt = 0; }

        static double Ema(double v, double x, double a) => double.IsNaN(v) ? x : v + (x - v) * a;   // średnia w dB - pojedynczy głośny moment nie przesuwa poziomu

        public void Tick(AbProcessor p, AbSi.Rodzaj co, bool pewne, bool gra)
        {
            if (!On) { if (p.Pre.Auto != null || p.AutoQuiet >= 0 || p.AutoTarget != 0) { p.Pre.Auto = null; p.AutoQuiet = -1; p.AutoTarget = 0; Opis = ""; } return; }
            double m = p.Raw.Momentary;
            if (gra && !p.Bypass && !p.LekHold && m > -60)
            {   // pomiar (cisza, brak dźwięku i czytający lektor nic nie zmieniają - ustawienia stoją)
                const double a = 0.1 / 15;
                bieg = co == ost ? bieg + 1 : 0; ost = co;   // pomiar chwilowy (0,4 s) po zmianie treści zawiera jeszcze poprzednią - liczy się dopiero po 0,6 s
                if (pewne && bieg >= 6 && co == AbSi.Rodzaj.Mowa) { S = Ema(S, m, a); nS += 0.1; }
                else if (pewne && bieg >= 6 && (co == AbSi.Rodzaj.Muzyka || co == AbSi.Rodzaj.Efekty)) { B = Ema(B, m, a); nB += 0.1; }
                Lc = Ema(Lc, m, a); nL += 0.1;
                P = Math.Max(m, P - 0.1);   // szczyty: opadają 1 dB/s
                N = m < N ? m : N + 0.05;   // szum: najcichsze chwile, rośnie powoli (0,5 dB/s)
            }
            if (++tick % 10 != 0) return;
            if (nL < 5) { Opis = L.T("🤖 FULL AUTO: słucham materiału…"); Zastosuj(p); return; }
            double dial = nS >= 5 ? S : Lc, gap = nS >= 5 && nB >= 5 ? S - B : 0, dyn = P - dial, cel = p.EffTarget - (p.SiAktywna ? p.SiAdj : 0) - p.AutoTarget;   // cel bez własnego przesunięcia FULL AUTO; poprawka SI tylko, gdy SI działa (wyłączona nie wchodzi do celu)

            // stan docelowy (pierwszeństwo: głośny lektor > duża dynamika > dobry miks); przerwy między kwestiami w filmie są zwykle 15–25 dB ciszej niż mowa
            // 📏 LRA źródła (EBU Tech 3342, od ok. 1 min materiału): duża dynamika (> 15 LU, kino) - wybuchy łapane już od 10 dB nad dialogiem;
            //    materiał wyrównany (< 5 LU, reklama, pop) - kompresor wstępny o połowę słabszy (nie ściska drugi raz ściśniętego)
            double lra = p.Raw.LraSek >= 60 ? p.Raw.Lra : double.NaN; bool lraDuza = lra > 15, lraMala = lra < 5;   // LRA dopiero po minucie dźwięku tego programu
            string chce = gap > 28 ? "lektor" : dyn > (lraDuza ? 10 : 14) ? "dynamika" : "dobry";
            if (chce != stan) { if (chce == kand) kandN++; else { kand = chce; kandN = 1; } if (kandN >= 5) { stan = chce; kandN = 0; } } else kandN = 0;

            // punkt wyjścia = domyślny kompresor programu („Delikatnie (równoległa)” z Peak, wybór właściciela 14.12); odejście tylko przy rozpoznanym problemie
            var b = MainWindow.AbPreStartDef(); det = DynDetection.Peak;   /* FULL AUTO jak dotąd: dobry miks – Peak (domyślne Twojego kompresora to od 21.12 RMS) */ float tThr = b.ThresholdDb, tRatio = b.Ratio, tMix = b.MixPercent, tMk = b.MakeupGainDb; att = b.AttackMs; rel = b.ReleaseMs; knee = b.KneeDb;
            if (stan == "dobry" && lraMala) tMix = Math.Min(tMix, 30);
            if (stan != "dobry") det = DynDetection.Rms;   // lektor i wybuchy - wartości dobrane dla RMS
            if (stan == "lektor") { tThr = (float)(cel - 6); tRatio = 2.5f; tMix = 100; tMk = 3; att = 30; rel = 500; knee = 10; }   // kompresor stoi za wyrównaniem LUFS (głos już przy celu): tylko głos ponad celem, automatyczne podbicie oddaje to całości - tło słychać lepiej
            else if (stan == "dynamika") { tThr = (float)(cel + 3); tRatio = 4; tMix = 100; tMk = 0; att = 5; rel = 300; knee = 6; }   // wybuchy i krzyki ponad dialogiem
            // ekspander zawsze wyraźnie pod tłem - wycisza tylko szum, nigdy cichej muzyki
            float tExp = (float)Math.Clamp(Math.Min(N, nB >= 5 ? B : N) - 12, -80, -50);

            // cichy film: dodatkowe podbicie (jak „Bardzo ciche nagrania”, do +12 dB) tyle, ile brakuje mowie do celu, ale mowa zostaje co najmniej 12 dB nad najcichszymi chwilami
            double brak = cel - dial - (p.Profile?.MaxBoost ?? 12), snr = dial - N - 12;
            float tQuiet = (float)Math.Clamp(Math.Min(brak + 1, snr), 0, 12);

            // głośność (LUFS): dobrze zrealizowany materiał, którego mowa jest najwyżej 3 dB od celu, zostaje na swoim poziomie (minimum ingerencji)
            float tTgt = stan == "dobry" && nS >= 5 && Math.Abs(dial - cel) <= 3 ? (float)(dial - cel) : 0;

            // płynnie: próg 1 dB/s, stopień 0,5/s, Mix 5 %/s, podbicie 1 dB/s, cel 0,2 dB/s
            thr = Krok(thr, tThr, 1); ratio = Krok(ratio, tRatio, 0.5f); mix = Krok(mix, tMix, 5); mk = Krok(mk, tMk, 0.5f); expThr = Krok(expThr, tExp, 1); quiet = Krok(quiet, tQuiet, 1); tgt = Krok(tgt, tTgt, 0.2f);
            Zastosuj(p);

            string co2 = stan == "lektor" ? L.T("głośny głos nad cichym tłem – ściszam tylko głos, tło podciąga regulator")
                : stan == "dynamika" ? L.T("duża dynamika – kompresuję wybuchy ponad dialogiem")
                : L.T("dobry miks – Twoje brzmienie bez zmian") + (Math.Abs(tgt) >= 0.5f ? L.T(", poziom filmu zostaje") : "");
            Opis = L.T("🤖 FULL AUTO: ") + co2 + (quiet >= 0.5f ? L.T(" · cichy film: +") + quiet.ToString("0") + " dB" : "")
                + " · " + L.T("mowa ") + (nS >= 5 ? S.ToString("0") : "–") + L.T(", tło ") + (nB >= 5 ? B.ToString("0") : "–") + L.T(", szum ") + N.ToString("0") + " LUFS" + (double.IsNaN(lra) ? "" : " · LRA " + lra.ToString("0"));
        }
        static float Krok(float v, float t, float max) => v + Math.Clamp(t - v, -max, max);
        void Zastosuj(AbProcessor p)
        {
            p.Pre.Auto = new DynParams { IsEnabled = true, DetectionMode = det, ThresholdDb = thr, Ratio = Math.Max(1, ratio), AttackMs = att, ReleaseMs = rel, KneeDb = knee,
                MakeupGainDb = mk, MixPercent = mix, ExpanderThresholdDb = expThr, ExpanderRatio = 1.5f };
            p.AutoQuiet = quiet; p.AutoTarget = tgt;
        }
    }
}
