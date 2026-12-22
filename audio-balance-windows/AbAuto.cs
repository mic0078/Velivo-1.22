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
        double S = double.NaN, B = double.NaN, Lc = double.NaN, P = -70, N = -75;   // poziomy źródła (LUFS chwilowe, uśrednione ok. 15 s): mowa, tło, całość; szczyty; szum
        double nS, nB, nL, wyP, wyN, dost, celP = double.NaN; volatile bool nowy; readonly double[] ciche = new double[100]; int cichI;
        // 🔉 tło pod głosem: głośność co 0,1 s z ostatnich 15 s - głośne chwile to głos, ciche (przerwy między słowami) to tło
        readonly double[] bl = new double[150], blS = new double[150]; int blI; double tloDb, muz;   // muz - jaka część ostatnich sekund to na pewno muzyka
        // o ile podnieść tło (dB): różnica głos - tło do 20 dB to dobry miks (nowe filmy) - 0; 23-31 dB (stary film, tła nie słychać) - do 10 dB; ponad 33 dB za głosem jest cisza (czysty dubbing), nie tło - 0; granice z pomiaru na polskiej mowie z tłem i bez
        double Tlo(out double roznica)
        {
            roznica = 0; int n = 0; for (int k = 0; k < Math.Min(blI, 150); k++) if (bl[k] > -75) blS[n++] = bl[k];
            if (n < 30) return 0;
            Array.Sort(blS, 0, n); double glos = blS[n * 8 / 10], tlo = blS[n * 12 / 100]; roznica = glos - tlo;
            return Math.Min(10, Math.Min((roznica - 20) * 1.4, (33 - roznica) * 2.5));
        }
        int tick, bieg;   // wyP - moc wyniku (mowa, a bez mowy całość), dost - dostrojenie do celu LUFS
        AbSi.Rodzaj ost; string stan = "dobry", stanB = "dobry", kand; int kandN;
        DynDetection det = DynDetection.Peak; float thr = -20, ratio = 4, att = 10, rel = 150, knee = 6, mix = 60, mk = 2, expThr = -60, quiet, tgt;   // to, co teraz pracuje (płynne dochodzenie do wartości docelowych)

        public void Reset() { S = B = Lc = double.NaN; P = -70; N = -75; cichI = 0; nS = nB = nL = wyN = dost = 0; blI = 0; tloDb = 0; stan = "dobry"; kand = null; kandN = 0; thr = -20; ratio = 4; mix = 60; mk = 2; quiet = 0; tgt = 0; }

        public void NowyMaterial() => nowy = true;   // inny program / film / kanał: pomiar od nowa, ustawienia dochodzą płynnie (bez skoku)

        static double Ema(double v, double x, double a) => double.IsNaN(v) ? x : v + (x - v) * a;   // średnia w dB - pojedynczy głośny moment nie przesuwa poziomu

        public void Tick(AbProcessor p, AbSi.Rodzaj co, bool pewne, bool gra)
        {
            if (!On) { if (p.Pre.Auto != null || p.AutoQuiet >= 0 || p.AutoTarget != 0) { p.Pre.Auto = null; p.AutoQuiet = -1; p.AutoTarget = 0; Opis = ""; } return; }
            if (nowy) { nowy = false; S = B = Lc = double.NaN; P = -70; N = -75; cichI = 0; nS = nB = nL = wyN = dost = muz = 0; blI = 0; }
            double m = p.Raw.Momentary;
            if (gra && !p.Bypass && !p.LekHold && !p.Powiadomienie && m > -60)
            {   // pomiar (cisza, brak dźwięku i czytający lektor nic nie zmieniają - ustawienia stoją)
                const double a = 0.1 / 15;
                bieg = co == ost ? bieg + 1 : 0; ost = co;   // pomiar chwilowy (0,4 s) po zmianie treści zawiera jeszcze poprzednią - liczy się dopiero po 0,6 s
                if (p.Zaklocenie) { }   // obcy głośny dźwięk (Windows, wybuch) - to nie poziom mowy ani programu
                else if (pewne && bieg >= 6 && co == AbSi.Rodzaj.Mowa) { S = Ema(S, m, a); nS += 0.1; }
                else if (pewne && bieg >= 6 && (co == AbSi.Rodzaj.Muzyka || co == AbSi.Rodzaj.Efekty)) { B = Ema(B, m, a); nB += 0.1; }
                if (!p.Zaklocenie) { Lc = Ema(Lc, m, a); nL += 0.1; }
                if (!p.Zaklocenie) { bl[blI++ % 150] = p.Raw.Fast; muz += ((pewne && co == AbSi.Rodzaj.Muzyka ? 1 : 0) - muz) * 0.03; }
                double wy = p.Out.Momentary;
                if (!p.Zaklocenie && wy > -60 && (nS < 5 || !pewne || co == AbSi.Rodzaj.Mowa) && (wyN < 1 || wy > 10 * Math.Log10(wyP) - 10.7))
                { double pw = Math.Pow(10, (wy + 0.691) / 10); wyN += 0.1; wyP = wyN < 0.15 ? pw : wyP + (pw - wyP) / Math.Min(300, wyN * 10); }   // średnia moc z ok. 30 s
                P = Math.Max(m, P - 0.1);   // szczyty: opadają 1 dB/s
            }
            if (gra && nL > 0 && !p.Bypass && !p.LekHold && !p.Powiadomienie && !p.Zaklocenie && (!p.SiAktywna || pewne && co != AbSi.Rodzaj.Muzyka))
            {   // szum: najcichsza chwila z 10 s (także ciszej niż -60; dawniej wygasanie słowa liczyło się jako szum i cichy film nie dochodził do celu), rośnie powoli (0,5 dB/s); cicha muzyka to nie szum
                ciche[cichI++ % 100] = Math.Max(m, -75); double q = 0; for (int k = 0; k < Math.Min(cichI, 100); k++) if (ciche[k] < q) q = ciche[k];
                N = cichI < 50 ? -75 : cichI == 50 || q < N ? q : Math.Min(q, N + 0.05);
            }
            if (++tick % 10 != 0) return;
            if (nL < 3) { Opis = L.T("🤖 FULL AUTO: słucham materiału…"); Zastosuj(p); return; }
            double dial = nS >= 5 ? S : Lc, gapT = 0, dyn = P - dial, cel = p.EffTarget - (p.SiAktywna ? p.SiAdj : 0) - p.AutoTarget;   // cel bez własnego przesunięcia FULL AUTO; poprawka SI tylko, gdy SI działa (wyłączona nie wchodzi do celu)

            if (Math.Abs(cel - celP) > 0.3) wyP *= Math.Pow(10, (cel - celP) / 10);   // 🎯 zmieniony cel LUFS: średnia wyniku z ostatnich 30 s liczona już względem niego - dostrojenie nie goni starego celu
            celP = cel;

            // stan docelowy (pierwszeństwo: głośny lektor > duża dynamika > dobry miks); przerwy między kwestiami w filmie są zwykle 15–25 dB ciszej niż mowa
            // 📏 LRA źródła (EBU Tech 3342, od ok. 1 min materiału): duża dynamika (> 15 LU, kino) - wybuchy łapane już od 10 dB nad dialogiem;
            //    materiał wyrównany (< 5 LU, reklama, pop) - kompresor wstępny o połowę słabszy (nie ściska drugi raz ściśniętego)
            double lra = p.Raw.LraSek >= 60 ? p.Raw.Lra : double.NaN; bool lraDuza = lra > 15, lraMala = lra < 5;   // LRA dopiero po minucie dźwięku tego programu
            double chceT = muz < 0.4 ? Math.Max(0, Tlo(out gapT)) : 0; tloDb += Math.Clamp(chceT - tloDb, -1, 3);   // tło pod głosem, nie w samej muzyce (jej dynamika zostaje); bez czekania na pewne rozpoznanie mowy - trwało 10-16 s; podnoszone do 3 dB/s, oddawane 1 dB/s
            string chce = tloDb >= 2 ? "lektor" : dyn > (lraDuza ? 10 : 14) ? "dynamika" : "dobry";
            if (chce != stan) { if (chce == kand) kandN++; else { kand = chce; kandN = 1; } if (kandN >= (chce == "lektor" ? 1 : 3)) { stan = chce; kandN = 0; } } else kandN = 0;

            // punkt wyjścia = domyślny kompresor programu („Delikatnie (równoległa)” z Peak, wybór właściciela 14.12); odejście tylko przy rozpoznanym problemie
            var b = MainWindow.AbPreStartDef(); det = DynDetection.Peak;   /* FULL AUTO jak dotąd: dobry miks – Peak (domyślne Twojego kompresora to od 21.12 RMS) */ float tThr = (float)cel /* idzie za celem */, tRatio = b.Ratio, tMix = b.MixPercent, tMk = b.MakeupGainDb; att = b.AttackMs; rel = b.ReleaseMs; knee = b.KneeDb;
            if (stan == "dobry" && lraMala) tMix = Math.Min(tMix, 30);
            if (stan != "dobry") det = DynDetection.Rms;   // lektor i wybuchy - wartości dobrane dla RMS
            if (stan == "lektor") { double g = Math.Clamp(gapT, 20, 33) - 3; tThr = (float)(cel - 2.3 - g); tRatio = (float)(1 / (1 - Math.Min(0.6, tloDb / g))); tMix = 100; tMk = (float)tloDb; att = 40; rel = 900; knee = 12; }   // łagodna kompresja od poziomu tła: głos ściszony o tyle, ile dostaje podbicia (zostaje na swoim miejscu), tło w górę o całe podbicie; długi powrót - bez falowania   // kompresor stoi za wyrównaniem LUFS (głos już przy celu): tylko głos ponad celem, automatyczne podbicie oddaje to całości - tło słychać lepiej
            else if (stan == "dynamika") { tThr = (float)(cel + 3); tRatio = 4; tMix = 100; tMk = 0; att = 5; rel = 300; knee = 6; }   // wybuchy i krzyki ponad dialogiem
            // ekspander zawsze wyraźnie pod tłem - wycisza tylko szum, nigdy cichej muzyki
            float tExp = (float)Math.Clamp(Math.Min(N, nB >= 5 ? B : N) - 12, -80, -50);

            // cichy film: dodatkowe podbicie (jak „Bardzo ciche nagrania”, do +12 dB) tyle, ile brakuje mowie do celu, ale mowa zostaje co najmniej 12 dB nad najcichszymi chwilami
            double brak = cel - dial - (p.Profile?.MaxBoost ?? 12), snr = dial - N - 12;
            float tQuiet = (float)Math.Clamp(Math.Min(brak + 1, snr), 0, 12);

            // głośność (LUFS): dobrze zrealizowany materiał, którego mowa jest najwyżej 1 dB od celu (tolerancja EBU R128), zostaje na swoim poziomie (minimum ingerencji)
            float tTgt = stan == "dobry" && nS >= 5 && Math.Abs(dial - cel) <= 1 ? (float)(dial - cel) : 0;
            // 🎯 dostrojenie: strefa ±1 dB regulatora i podbicie kompresora zostawiały głośne nagrania ok. 2 dB ponad celem - wynik z ok. 30 s bardzo powoli (najwyżej 0,1 dB/s, ±3 dB) dochodzi do celu
            if (wyN >= 10 && !p.Zaklocenie) dost = Math.Clamp(dost + Math.Clamp((cel + tTgt - (10 * Math.Log10(wyP) - 0.691)) * 0.03, -0.1, 0.1), -3, 3);
            tTgt += (float)dost;

            // płynnie, ale nie ospale (właściciel 2026-12-22): próg 4 dB/s, stopień 0,5/s, Mix 10 %/s, podbicie 2 dB/s, cel 0,2 dB/s
            if (stan == "lektor") { thr = tThr; ratio = tRatio; mix = tMix; mk = tMk; }   // próg, stopień i podbicie tworzą jedną całość liczoną z płynnego „tloDb” - osobne dochodzenie ściszałoby po drodze głos
            else if (stanB == "lektor") thr = tThr;
            stanB = stan;
            thr = Krok(thr, tThr, 4); ratio = Krok(ratio, tRatio, 0.5f); mix = Krok(mix, tMix, 10); mk = Krok(mk, tMk, 2); expThr = Krok(expThr, tExp, 1); quiet = Krok(quiet, tQuiet, 3); tgt = Krok(tgt, tTgt, 0.2f);
            Zastosuj(p);

            string co2 = stan == "lektor" ? L.T("ciche tło pod głosem – podnoszę tylko tło: +") + tloDb.ToString("0") + " dB"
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
