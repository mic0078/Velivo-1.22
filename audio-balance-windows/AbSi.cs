using System;
using System.Diagnostics;
using System.Threading;

namespace Velivo
{
    // 🧠 SI Audio Balance (krok A – tylko pomiar, dźwięk bez zmian): co słychać – mowa, muzyka, efekty, cisza.
    // Nigdy nie zaburza Velivo Sonic: wątek dźwięku tylko odkłada kopię (mono, 16 kHz) do pierścienia bez blokad; SI liczy we własnym wątku
    // o niskim priorytecie co 100 ms z ostatnich 1,5 s; nie nadąża – bierze najnowsze. Bezpiecznik: średnio >2 % jednego rdzenia
    // albo spóźnienie filtra = SI wyłączona do końca sesji. Cechy klasyczne (bez modelu): udział cichych ramek (pauzy mowy),
    // zmienność ZCR (głoski dźwięczne/bezdźwięczne), skoki energii (efekty).
    public sealed class AbSi
    {
        public enum Rodzaj { Brak, Cisza, Mowa, Muzyka, Efekty }
        const int R = 32768, Okno = 24000, Ramka = 320;   // 16 kHz: pierścień ~2 s, okno 1,5 s, ramka 20 ms
        readonly float[] pier = new float[R]; long zap; float acc; int dz;   // zap - ile próbek zapisano (pisze tylko wątek dźwięku)
        readonly float[] okno = new float[Okno]; readonly double[] rms = new double[Okno / Ramka], zcr = new double[Okno / Ramka];
        Thread th; volatile bool dziala; double czasMs; int czasN;
        public volatile Rodzaj Teraz = Rodzaj.Brak; public volatile int Pewnosc; public volatile string Wylaczona;   // Wylaczona - powód zadziałania bezpiecznika
        public readonly byte[] Hist = new byte[600]; public int HistPos;   // ostatnie 60 s (co 100 ms) - pasek w oknie
        public static string Znak(Rodzaj r) => r switch { Rodzaj.Mowa => "🗣 " + L.T("mowa"), Rodzaj.Muzyka => "🎵 " + L.T("muzyka"), Rodzaj.Efekty => "💥 " + L.T("efekty"), Rodzaj.Cisza => "· · · " + L.T("cisza"), _ => "" };
        public string Opis => Wylaczona != null ? L.T("SI wyłączona (bezpiecznik): ") + Wylaczona : Teraz == Rodzaj.Brak ? "" : "SI: " + Znak(Teraz) + " " + Pewnosc + " %";
        // 🧠 nauka: ile czasu każdego rodzaju w każdym programie (sekundy, zapisywane co minutę) - panel „SI” pokazuje, co SI wie o programie
        public volatile string Program;   // ustawiane z okna (co gra)
        public readonly System.Collections.Generic.Dictionary<string, double[]> Wiedza = new System.Collections.Generic.Dictionary<string, double[]>();
        static string Plik => System.IO.Path.Combine(App.DataDir, "si-nauka.json");
        long zapis;
        public void Wczytaj() { try { var d = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, double[]>>(System.IO.File.ReadAllText(Plik)); if (d != null) lock (Wiedza) foreach (var kv in d) if (kv.Value?.Length >= 5) Wiedza[kv.Key] = kv.Value.Length == 6 ? kv.Value : new[] { kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3], kv.Value[4], 0 }; } catch (Exception) { } }
        void Ucz(Rodzaj r)
        {
            var pr = Program; if (pr == null || r == Rodzaj.Brak) return;
            lock (Wiedza) { if (!Wiedza.TryGetValue(pr, out var a)) Wiedza[pr] = a = new double[6]; a[(int)r] += 0.1; }
            long t = Environment.TickCount64; if (t - zapis < 60000) return; zapis = t;
            try { string j; lock (Wiedza) j = System.Text.Json.JsonSerializer.Serialize(Wiedza); System.IO.Directory.CreateDirectory(App.DataDir); System.IO.File.WriteAllText(Plik, j); } catch (Exception) { }
        }
        public void Zapomnij() { lock (Wiedza) Wiedza.Clear(); try { System.IO.File.Delete(Plik); } catch (Exception) { } }
        readonly Rodzaj[] glos = new Rodzaj[5]; int gi;

        // wątek dźwięku: stereo 48 kHz → mono 16 kHz (średnia z 3), bez blokad i bez alokacji
        public void Wrzuc(float[] buf, int frames)
        {
            if (!dziala) return;
            long z = zap;
            for (int i = 0; i < frames * 2; i += 2)
            {
                acc += buf[i] + buf[i + 1];
                if (++dz == 3) { pier[z & (R - 1)] = acc / 6; z++; acc = 0; dz = 0; }
            }
            Volatile.Write(ref zap, z);
        }

        public void Start()
        {
            if (dziala || Wylaczona != null) return;
            dziala = true; th = new Thread(Petla) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Audio Balance – SI" }; th.Start();
        }
        public void Stop() { dziala = false; Teraz = Rodzaj.Brak; var p = Proc; if (p != null) { p.SiAktywna = false; p.SiRodzaj = 0; } ostatni = null; }

        // 🧠 krok B: SI steruje silnikiem (tylko gdy pewna ≥ 70 %, inaczej dawne działanie) i sprawdza efekt końcowy:
        //    głośność mowy NA WYJŚCIU porównana z celem – powolna poprawka (ok. 1 dB na minutę mowy, najwyżej ±6 dB), zapamiętana dla programu
        public AbProcessor Proc; string ostatni; double outP; int outN;
        public const double MaxAdj = 6;
        void Steruj()
        {
            var p = Proc; if (p == null) return;
            var pr = Program;
            if (pr != ostatni) { ostatni = pr; outN = 0; double[] a = null; if (pr != null) lock (Wiedza) Wiedza.TryGetValue(pr, out a); p.SiAdj = a == null ? 0 : (float)a[5]; }   // nowy program: od razu poprawka z nauki
            p.SiRodzaj = Pewnosc >= 70 ? (int)Teraz : 0; p.SiAktywna = true;
            if (Teraz != Rodzaj.Mowa || Pewnosc < 70 || p.Bypass || pr == null) return;
            double outM = p.Out.Momentary; if (!(outM > -70)) return;
            double pw = Math.Pow(10, (outM + 0.691) / 10); outP = outN == 0 ? pw : outP + (pw - outP) / 80; outN++;   // mowa na wyjściu liczona tak samo jak w silniku (moc, ok. 8 s mowy)
            if (outN < 30) return;
            double cel = p.EffTarget - p.SiAdj, err = cel - (10 * Math.Log10(outP) - 0.691);
            if (double.IsNaN(err) || Math.Abs(err) > 10) return;   // poza zakresem – nie uczy
            if (err > 0 && p.Profile != null && p.PoziomDb >= p.Profile.MaxBoost - 0.5) return;   // silnik już na granicy podgłaśniania – nauka nie narasta bez skutku
            double adj = Math.Clamp(p.SiAdj + err * 0.0015, -MaxAdj, MaxAdj); p.SiAdj = (float)adj;
            lock (Wiedza) if (Wiedza.TryGetValue(pr, out var w)) w[5] = adj;
        }
        public void Bezpiecznik(string powod) { if (Wylaczona == null) { Wylaczona = powod; Stop(); } }
        public void Odblokuj() => Wylaczona = null;   // ponowne włączenie przełącznikiem przez użytkownika
        long spozOd; int spozN;
        // filtr spóźnia się czasem także bez SI (start, przełączanie, chwilowe obciążenie) - wyłącz dopiero, gdy z SI spóźnia się często: >5 razy w minucie
        public void Spoznienie(int n)
        {
            if (!dziala) return; long t = Environment.TickCount64;
            if (t - spozOd > 60000) { spozOd = t; spozN = 0; }
            if ((spozN += n) > 5) Bezpiecznik("filtr Velivo Sonic spóźnił się " + spozN + " razy w minucie");
        }

        void Petla()
        {
            var sw = new Stopwatch();
            while (dziala)
            {
                Thread.Sleep(100);
                long z = Volatile.Read(ref zap); if (z < Okno) continue;
                sw.Restart();
                for (int i = 0; i < Okno; i++) okno[i] = pier[(z - Okno + i) & (R - 1)];
                var (r, p) = Klasyfikuj(okno, rms, zcr);
                glos[gi++ % glos.Length] = r; int n = 0; foreach (var g in glos) if (g == r) n++;
                if (n >= 3 || Teraz == Rodzaj.Brak) { Teraz = r; Pewnosc = p; }   // większość z 0,5 s – bez migania
                Ucz(Teraz); Steruj(); Hist[HistPos] = (byte)Teraz; HistPos = (HistPos + 1) % Hist.Length;
                czasMs += sw.Elapsed.TotalMilliseconds; if (++czasN == 50)
                {   // bezpiecznik co 5 s: >2 % rdzenia (2 ms na 100 ms)
                    if (czasMs / czasN > 2) Bezpiecznik("SI liczyła za długo (" + (czasMs / czasN).ToString("0.0") + " ms na 100 ms)");
                    czasMs = 0; czasN = 0;
                }
            }
        }

        // czysta funkcja (testy): okno 1,5 s mono 16 kHz → rodzaj i pewność 0–100
        public static (Rodzaj, int) Klasyfikuj(float[] x, double[] rms, double[] zcr)
        {
            int nr = x.Length / Ramka; double sr = 0, mx = 0;
            for (int f = 0; f < nr; f++)
            {
                double e = 0; int zc = 0; int o = f * Ramka;
                for (int i = 0; i < Ramka; i++) { double v = x[o + i]; e += v * v; if (i > 0 && (x[o + i - 1] >= 0) != (v >= 0)) zc++; }
                rms[f] = Math.Sqrt(e / Ramka); zcr[f] = zc / (double)Ramka; sr += rms[f]; if (rms[f] > mx) mx = rms[f];
            }
            double sred = sr / nr, db = 20 * Math.Log10(sred + 1e-9);
            if (db < -55) return (Rodzaj.Cisza, 100);
            int cich = 0; double zs = 0, zq = 0, zn = 0;
            for (int f = 0; f < nr; f++)
            {
                if (rms[f] < 0.5 * sred) cich++;
                if (rms[f] > 0.1 * sred) { zs += zcr[f]; zq += zcr[f] * zcr[f]; zn++; }   // ZCR tylko z ramek z dźwiękiem
            }
            double ler = cich / (double)nr, zsd = zn > 1 ? Math.Sqrt(Math.Max(0, zq / zn - (zs / zn) * (zs / zn))) : 0;
            double skok = 20 * Math.Log10(mx / (sred + 1e-9) + 1e-9);
            double mowa = 0.5 * Math.Clamp((ler - 0.12) / 0.25, 0, 1) + 0.5 * Math.Clamp((zsd - 0.02) / 0.06, 0, 1);
            if (skok > 9 && ler > 0.5 && mowa < 0.6) return (Rodzaj.Efekty, (int)Math.Clamp((skok - 9) * 15 + 50, 50, 99));
            return mowa >= 0.5 ? (Rodzaj.Mowa, (int)(50 + mowa * 49)) : (Rodzaj.Muzyka, (int)(99 - mowa * 98));
        }
    }
}
