using System;
using System.Threading;

namespace Velivo
{
    // 🧠 SI Audio Balance (krok A – tylko pomiar, dźwięk bez zmian): co słychać – mowa, muzyka, efekty, cisza.
    // Nigdy nie zaburza Velivo Sonic: wątek dźwięku tylko odkłada kopię (mono, 16 kHz) do pierścienia bez blokad; SI liczy we własnym wątku
    // o niskim priorytecie co 100 ms z ostatnich 1,5 s; nie nadąża – bierze najnowsze. Bezpiecznik: średnio >2 % jednego rdzenia
    // albo spóźnienie filtra = SI odpoczywa 2, 4, 8, 15, potem 30 min i wraca sama (właściciel 2026-12-19: nie może zostać wyłączona do ręcznego włączenia). Cechy klasyczne (bez modelu): udział cichych ramek (pauzy mowy),
    // zmienność ZCR (głoski dźwięczne/bezdźwięczne), skoki energii (efekty).
    public sealed class AbSi
    {
        public enum Rodzaj { Brak, Cisza, Mowa, Muzyka, Efekty }
        double poziom = -100;   // typowy poziom tego, co gra (dBFS) - odniesienie dla ciszy
        const int R = 32768, Okno = 24000, Ramka = 320;   // 16 kHz: pierścień ~2 s, okno 1,5 s, ramka 20 ms
        readonly float[] pier = new float[R]; long zap; float acc; int dz;   // zap - ile próbek zapisano (pisze tylko wątek dźwięku)
        readonly float[] okno = new float[Okno]; readonly double[] F = new double[NC]; readonly double[] rms = new double[Okno / Ramka], zcr = new double[Okno / Ramka];
        Thread th; volatile bool dziala, chce; double czasMs; int czasN; long startT, wracaO; int razy; Timer powrot;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr h, out long c, out long e, out long k, out long u);
        static double CzasCpuMs() => GetThreadTimes(GetCurrentThread(), out _, out _, out var k, out var u) ? (k + u) / 10000.0 : 0;   // czas procesora tego wątku - bez czekania w kolejce (zajęty komputer nie zawyża pomiaru)
        public bool Wlaczona => chce;   // zaznaczona „SI steruje dźwiękiem” - także wtedy, gdy nic nie gra
        public volatile Rodzaj Teraz = Rodzaj.Brak; public volatile int Pewnosc; public volatile string Wylaczona;   // Wylaczona - powód zadziałania bezpiecznika
        public readonly byte[] Hist = new byte[600]; public int HistPos;   // ostatnie 60 s (co 100 ms) - pasek w oknie
        public static string Znak(Rodzaj r) => r switch { Rodzaj.Mowa => "🗣 " + L.T("mowa"), Rodzaj.Muzyka => "🎵 " + L.T("muzyka"), Rodzaj.Efekty => "💥 " + L.T("efekty"), Rodzaj.Cisza => "· · · " + L.T("cisza"), _ => "" };
        // 👁 co SI robi teraz z Velivo Sonic – pełne zdanie do okna (widżet ma krótkie Opis)
        public string Dzialanie
        {
            get
            {
                if (Wylaczona != null || Teraz == Rodzaj.Brak) return Opis;
                var p = Proc; string co = Pewnosc < Prog ? L.T("niepewna – Velivo Sonic działa jak bez SI") : Teraz switch
                {
                    Rodzaj.Mowa => L.T("dialog prowadzi cel"), Rodzaj.Muzyka => L.T("muzyka bez podciągania po dialogach"),
                    Rodzaj.Efekty => L.T("efekty ściszane 2× szybciej"), _ => L.T("cisza – wzmocnienie stoi")
                };
                return Opis + " → " + co + (p != null && Math.Abs(p.SiAdj) >= 0.1 ? L.T(" · poprawka celu ") + p.SiAdj.ToString("+0.0;-0.0") + L.T(" dB dla tego profilu") : "") + (Brzmienie != null ? L.T(" · brzmienie: ") + Brzmienie + L.T(" (Twój wybór)") : "") + (Oszczednie ? L.T(" · Velivo Sonic obciążony – SI liczy rzadziej") : "");
            }
        }
        public volatile string Brzmienie;   // 🎚 brzmienie korektora przełączone przez Velivo Sonic (Twój wybór dla tej treści)
        public bool Oszczednie => spozN >= 2 && Environment.TickCount64 - spozOd < 60000;   // 🎚 filtr spóźnia się – SI ustępuje mu miejsca
        public string Opis => Wylaczona != null ? L.T("SI wyłączona (bezpiecznik): ") + Wylaczona + L.T(" – wróci sama za ") + Math.Max(1, (int)Math.Ceiling((wracaO - Environment.TickCount64) / 60000.0)) + " min" : Teraz == Rodzaj.Brak ? "" : L.T("SI: ") + Znak(Teraz) + " " + Pewnosc + " %";
        // 🧠 nauka: ile czasu każdego rodzaju w każdym programie (sekundy, zapisywane co minutę) - panel „SI” pokazuje, co SI wie o programie
        public volatile string Program;   // ustawiane z okna (co gra)
        public volatile string Profil = "";   // 👤 Twój profil i siła (np. film/night) – SI uczy się osobno dla każdego profilu, nie na sztywno
        // poprawka SI (dB) osobno dla programu i profilu: klucz „program|profil”
        public readonly System.Collections.Generic.Dictionary<string, double> Poprawki = new System.Collections.Generic.Dictionary<string, double>();
        static string PlikPoprawek => System.IO.Path.Combine(App.DataDir, "si-poprawki.json");
        void ZapiszPoprawki() { try { string j; lock (Poprawki) j = System.Text.Json.JsonSerializer.Serialize(Poprawki); System.IO.Directory.CreateDirectory(App.DataDir); System.IO.File.WriteAllText(PlikPoprawek, j); } catch (Exception) { } }
        public readonly System.Collections.Generic.Dictionary<string, double[]> Wiedza = new System.Collections.Generic.Dictionary<string, double[]>();
        static string Plik => System.IO.Path.Combine(App.DataDir, "si-nauka.json");
        long zapis;
        public void Wczytaj() { try { var pp = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, double>>(System.IO.File.ReadAllText(PlikPoprawek)); if (pp != null) lock (Poprawki) foreach (var kv in pp) Poprawki[kv.Key] = kv.Value; } catch (Exception) { }
            try { var d = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, double[]>>(System.IO.File.ReadAllText(Plik)); if (d != null) lock (Wiedza) foreach (var kv in d) if (kv.Value?.Length >= 5) Wiedza[kv.Key] = kv.Value.Length == 6 ? kv.Value : new[] { kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3], kv.Value[4], 0 }; } catch (Exception) { } }
        void Ucz(Rodzaj r)
        {
            var pr = Program; if (pr == null || r == Rodzaj.Brak) return;
            lock (Wiedza) { if (!Wiedza.TryGetValue(pr, out var a)) { if (Wiedza.Count >= 500) Wiedza.Remove(System.Linq.Enumerable.First(System.Linq.Enumerable.OrderBy(Wiedza, kv => kv.Value[1] + kv.Value[2] + kv.Value[3] + kv.Value[4])).Key); Wiedza[pr] = a = new double[6]; } a[(int)r] += 0.1; }   // najwyżej 500 filmów / kanałów / programów – najkrócej słuchane wypadają
            long t = Environment.TickCount64; if (t - zapis < 60000) return; zapis = t;
            try { string j; lock (Wiedza) j = System.Text.Json.JsonSerializer.Serialize(Wiedza); System.IO.Directory.CreateDirectory(App.DataDir); System.IO.File.WriteAllText(Plik, j); } catch (Exception) { }
            ZapiszPoprawki();
        }
        // 👤 Cel (LUFS) zmieniony ręcznie dla tego, co gra (zapisuje go 📋 Zapisane ustawienia): poprawka SI dla tego źródła od zera, SI uczy się od nowa względem Twojego celu
        public void CelZmieniony(string pr) { if (pr == null) return; lock (Wiedza) if (Wiedza.TryGetValue(pr, out var w)) w[5] = 0; lock (Poprawki) foreach (var k in System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(Poprawki.Keys, k => k.StartsWith(pr + "|")))) Poprawki.Remove(k); ZapiszPoprawki(); zerujDla = pr; var p0 = Proc; if (p0 != null && !dziala) p0.SiAdj = 0; }
        public void Zapomnij() { try { System.IO.File.Delete(PlikModelu); } catch (Exception) { } Array.Clear(W); Array.Clear(Ok); Array.Clear(Ile); Probki = 0; TrafModel = TrafReguly = double.NaN; Prog = 70; lock (Wiedza) Wiedza.Clear(); lock (Poprawki) Poprawki.Clear(); try { System.IO.File.Delete(PlikPoprawek); System.IO.File.Delete(Plik); } catch (Exception) { } }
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
            chce = true; if (dziala || Wylaczona != null) return;
            WczytajModel(); dziala = true; startT = Environment.TickCount64; czasMs = 0; czasN = 0; th = new Thread(Petla) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Audio Balance – SI" }; th.Start();
        }
        public void Stop() { chce = false; Zatrzymaj(); }   // wyłączona przez Ciebie - bez powrotu
        void Zatrzymaj() { if (dziala) ZapiszModel(); dziala = false; Teraz = Rodzaj.Brak; var p = Proc; if (p != null) { p.SiAktywna = false; p.SiRodzaj = 0; } ostatni = null; }

        // 🧠 krok B: SI steruje silnikiem (tylko gdy pewna ≥ 70 %, inaczej dawne działanie) i sprawdza efekt końcowy:
        //    głośność mowy NA WYJŚCIU porównana z celem – powolna poprawka (ok. 1 dB na minutę mowy, najwyżej ±6 dB), zapamiętana dla programu
        public AbProcessor Proc; string ostatni; volatile string zerujDla;   // zerujDla: Twój cel zmieniony w oknie – poprawkę SI zeruje sam wątek SI (bez wyścigu z nauką)
        double outP, nauka; int outN;   // nauka: poprawka liczona w trakcie programu – zapisywana, ale stosowana dopiero od następnego razu (głośność w trakcie filmu stoi na celu LUFS)
        public const double MaxAdj = 6;
        void Steruj()
        {
            var p = Proc; if (p == null || !dziala) return;   // wyłączona w trakcie liczenia – nie włącza się z powrotem
            var pr = Program;
            var z = zerujDla; if (z != null && z == pr) { zerujDla = null; p.SiAdj = 0; nauka = 0; outN = 0; }
            var klucz = pr == null ? null : pr + "|" + Profil;   // program i Twój profil: zmiana profilu = poprawka nauczona dla tego profilu (nowy profil od zera)
            if (klucz != ostatni)
            {
                ostatni = klucz; outN = 0; double v = 0;
                if (klucz != null) lock (Poprawki) if (!Poprawki.TryGetValue(klucz, out v)) { double[] a = null; lock (Wiedza) Wiedza.TryGetValue(pr, out a); v = a != null && !System.Linq.Enumerable.Any(Poprawki.Keys, k => k.StartsWith(pr + "|")) ? a[5] : 0; }   // dawna nauka (bez profilu) – raz, dla pierwszego profilu
                p.SiAdj = (float)v; nauka = v;
            }
            p.SiRodzaj = Pewnosc >= Prog ? (int)Teraz : 0; p.SiAktywna = true;
            if (Teraz != Rodzaj.Mowa || Pewnosc < Prog || p.Bypass || p.Powiadomienie || p.Zaklocenie || pr == null) return;
            double outM = p.Out.Momentary; if (!(outM > -70)) return;
            double pw = Math.Pow(10, (outM + 0.691) / 10); outP = outN == 0 ? pw : outP + (pw - outP) / 80; outN++;   // mowa na wyjściu liczona tak samo jak w silniku (moc, ok. 8 s mowy)
            if (outN < 30) return;
            double cel = p.EffTarget - p.SiAdj, err = cel - (10 * Math.Log10(outP) - 0.691);
            if (double.IsNaN(err) || Math.Abs(err) > 10) return;   // poza zakresem – nie uczy
            if (err > 0 && p.Profile != null && p.PoziomDb >= p.Profile.MaxBoost - 0.5) return;   // silnik już na granicy podgłaśniania – nauka nie narasta bez skutku
            double adj = Math.Clamp(nauka + (p.SiAdj + err - nauka) * 0.0015, -MaxAdj, MaxAdj); nauka = adj;   // ocena potrzebnej poprawki bez pętli na wyjściu; p.SiAdj w trakcie programu się nie zmienia
            lock (Wiedza) if (Wiedza.TryGetValue(pr, out var w)) w[5] = adj;
            lock (Poprawki) Poprawki[klucz] = adj;
        }
        // 🛡 bezpiecznik: SI odpoczywa i wraca sama, jeśli jest włączona (2, 4, 8, 15, potem co 30 min); po godzinie spokojnej pracy liczy od nowa
        public void Bezpiecznik(string powod)
        {
            if (Wylaczona != null) return;
            if (Environment.TickCount64 - startT > 3600000) razy = 0;
            int min = razy < 3 ? 2 << razy : razy == 3 ? 15 : 30; razy++;
            wracaO = Environment.TickCount64 + min * 60000L; Wylaczona = powod; Zatrzymaj();
            powrot?.Dispose(); powrot = new Timer(_ => { Wylaczona = null; if (chce) Start(); }, null, min * 60000, Timeout.Infinite);
        }
        public void Odblokuj() { powrot?.Dispose(); powrot = null; Wylaczona = null; razy = 0; }   // ponowne włączenie przełącznikiem przez użytkownika
        long spozOd; int spozN;
        // filtr spóźnia się czasem także bez SI (start, przełączanie, chwilowe obciążenie) - wyłącz dopiero, gdy z SI spóźnia się często: >5 razy w minucie
        public void Spoznienie(int n)
        {
            if (!dziala) return; long t = Environment.TickCount64; if (t - startT < 60000) return;   // pierwsza minuta po starcie (start Windows, wczytywanie filmu) - spóźnienia nie od SI
            if (t - spozOd > 60000) { spozOd = t; spozN = 0; }
            if ((spozN += n) > 5) Bezpiecznik(L.T("filtr Velivo Sonic spóźnił się ") + spozN + L.T(" razy w minucie"));
        }

        void Petla()
        {
            while (dziala && th == Thread.CurrentThread)   // szybkie wyłączenie i włączenie: pracuje tylko nowy wątek
            {
                Thread.Sleep(Oszczednie ? 250 : 100);   // Velivo Sonic ma pierwszeństwo: przy spóźnieniach filtra SI liczy rzadziej
                long z = Volatile.Read(ref zap); if (z < Okno) continue;
                double cpu0 = CzasCpuMs();
                for (int i = 0; i < Okno; i++) okno[i] = pier[(z - Okno + i) & (R - 1)];
                Rodzaj r; int p; bool ok = Cechy(okno, rms, zcr, F, out var db, out _);
                if (ok) poziom = poziom < -90 ? db : poziom + (db - poziom) * (db > poziom ? 0.05 : 0.002);   // poziom tego filmu: rośnie w ok. 2 s, opada powoli (przerwy go nie zaniżają)
                if (!ok || db < poziom - 25) { r = Rodzaj.Cisza; p = 100; }   // cisza = dużo ciszej niż ten film (nie stały próg - bardzo cicho nagrany film to nie cisza)
                else (r, p) = Decyzja(ModelLepszy ? MowaModel(F) : MowaRegula(F), F, rms, zcr, okno.Length / Ramka);
                {   // 🎓 odpowiedź z napisów: większość ostatnich 1,5 s (okno cech) z napisem = mowa; bez napisu przez całe okno = nie mowa; reszta – bez nauki
                    int na = Napis(); napisH[napisI++ % napisH.Length] = (sbyte)na; int z1 = 0, z0 = 0; foreach (var h in napisH) if (h == 1) z1++; else if (h == 0) z0++;
                    if (z1 + z0 == napisH.Length && ok && (z1 >= 11 || z0 == napisH.Length)) { Naucz(F, z1 >= 11); if (Probki % 600 == 0) ZapiszModel(); }
                }
                glos[gi++ % glos.Length] = r; int n = 0; foreach (var g in glos) if (g == r) n++;
                if (n >= 3 || Teraz == Rodzaj.Brak) { Teraz = r; Pewnosc = p; }   // większość z 0,5 s – bez migania
                Ucz(Teraz); Steruj(); Hist[HistPos] = (byte)Teraz; HistPos = (HistPos + 1) % Hist.Length;
                czasMs += CzasCpuMs() - cpu0; if (++czasN == 50)
                {   // bezpiecznik co 5 s: >2 % rdzenia (2 ms na 100 ms)
                    if (czasMs / czasN > 2) Bezpiecznik(L.T("SI liczyła za długo (") + (czasMs / czasN).ToString("0.0") + L.T(" ms na 100 ms)"));
                    czasMs = 0; czasN = 0;
                }
            }
            if (th != Thread.CurrentThread) return; Teraz = Rodzaj.Brak; var q = Proc; if (q != null) { q.SiAktywna = false; q.SiRodzaj = 0; }   // po zatrzymaniu SI zawsze dawne działanie (bez wyścigu z ostatnim przebiegiem)
        }

        // cechy okna 1,5 s (mono 16 kHz): F[0] = 1 (stała), F[1] udział cichych ramek (pauzy mowy), F[2] zmienność ZCR (głoski dźwięczne/bezdźwięczne),
        // F[3] średni ZCR, F[4] zmienność głośności ramek (modulacja sylab), F[5] skok energii, a z widma (Widmo): F[6] zmienność barwy,
        // F[7] zmienność środka widma, F[8] tony – jaka część energii 150–5000 Hz leży w wąskich szczytach (nuty); db – poziom okna, skok – szczyt ponad średnią (dB)
        public const int NC = 9;
        public static bool Cechy(float[] x, double[] rms, double[] zcr, double[] F, out double db, out double skok)
        {
            int nr = x.Length / Ramka; double sr = 0, mx = 0;
            for (int f = 0; f < nr; f++)
            {
                double e = 0; int zc = 0; int o = f * Ramka;
                for (int i = 0; i < Ramka; i++) { double v = x[o + i]; e += v * v; if (i > 0 && (x[o + i - 1] >= 0) != (v >= 0)) zc++; }
                rms[f] = Math.Sqrt(e / Ramka); zcr[f] = zc / (double)Ramka; sr += rms[f]; if (rms[f] > mx) mx = rms[f];
            }
            double sred = sr / nr; db = 20 * Math.Log10(sred + 1e-9); skok = 20 * Math.Log10(mx / (sred + 1e-9) + 1e-9);
            if (!(db >= -75)) return false;   // cyfrowa cisza; cichy fragment względem filmu ocenia pętla SI (próg względny)
            int cich = 0; double zs = 0, zq = 0, zn = 0, ls = 0, lq = 0;
            for (int f = 0; f < nr; f++)
            {
                if (rms[f] < 0.5 * sred) cich++;
                if (rms[f] > 0.1 * sred) { zs += zcr[f]; zq += zcr[f] * zcr[f]; zn++; }   // ZCR tylko z ramek z dźwiękiem
                double l = 20 * Math.Log10(rms[f] + 1e-9) - db; ls += l; lq += l * l;
            }
            double zm = zn > 0 ? zs / zn : 0;
            F[0] = 1; F[1] = cich / (double)nr; F[2] = zn > 1 ? Math.Sqrt(Math.Max(0, zq / zn - zm * zm)) * 10 : 0; F[3] = zm * 5;
            F[4] = Math.Min(2, Math.Sqrt(Math.Max(0, lq / nr - (ls / nr) * (ls / nr))) / 15); F[5] = Math.Min(2, skok / 15);
            Widmo(x, F);
            return true;
        }
        // 🎼 widmo (własna FFT 512, ramka co 40 ms, ok. 0,2 ms na okno): muzyka to nuty – wąskie szczyty w widmie; silnik, wiatr, deszcz, tłum to szum bez szczytów
        //    (dawna autokorelacja 70–400 Hz brała buczenie silnika i helikopter za ton = „muzyka”; zgłoszenie właściciela 2026-12-22); mowa zmienia barwę co głoskę
        const int Nf = 512, Kr = 640;
        static readonly double[] okn = new double[Nf], ck = new double[Nf / 2], sk = new double[Nf / 2]; static readonly int[] odw = new int[Nf];
        static readonly int[] pasma = { 6, 13, 26, 51, 102, 257 };
        static AbSi()
        {
            for (int i = 0; i < Nf; i++) { okn[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Nf - 1)); int o = 0; for (int b = 0; b < 9; b++) if ((i >> b & 1) != 0) o |= 1 << (8 - b); odw[i] = o; }
            for (int i = 0; i < Nf / 2; i++) { ck[i] = Math.Cos(2 * Math.PI * i / Nf); sk[i] = -Math.Sin(2 * Math.PI * i / Nf); }
        }
        static void Widmo(float[] x, double[] F)
        {
            Span<double> re = stackalloc double[Nf], im = stackalloc double[Nf], lg = stackalloc double[Nf / 2 + 1], sB = stackalloc double[5], qB = stackalloc double[5], op = stackalloc double[5];
            int nr = (x.Length - Nf) / Kr + 1, n = 0; double tony = 0, sc = 0, qc = 0, cala = 0;
            for (int i = 0; i < x.Length; i++) cala += (double)x[i] * x[i]; cala *= Nf * 0.375 / x.Length;   // średnia energia ramki (z oknem)
            for (int f = 0; f < nr; f++)
            {
                int o = f * Kr; double e = 0; for (int i = 0; i < Nf; i++) { double v = x[o + i] * okn[i]; e += v * v; re[odw[i]] = v; im[i] = 0; }
                if (e < 0.05 * cala || e <= 0) continue;   // pauza – bez barwy
                for (int d = 1; d < Nf; d <<= 1)
                    for (int k = 0, st = Nf / (2 * d); k < d; k++)
                    { double c = ck[k * st], s = sk[k * st]; for (int a = k; a < Nf; a += 2 * d) { int b = a + d; double tr = re[b] * c - im[b] * s, ti = re[b] * s + im[b] * c; re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti; } }
                double sum = 0, cen = 0; for (int i = 0; i <= Nf / 2; i++) { double p = re[i] * re[i] + im[i] * im[i] + 1e-12; re[i] = p; sum += p; cen += p * i; }
                for (int i = 0; i < 166; i++) lg[i] = Math.Log(re[i]);
                // szczyt: prążek o ok. 8 dB ponad średnią 13 sąsiednich prążków (150–5000 Hz)
                double w = 0, bB = 0, bP = 0; for (int i = 0; i < 12; i++) w += lg[i];
                for (int i = 6; i < 160; i++) { w += lg[i + 6]; bB += re[i]; if (lg[i] - w / 13 > 1.8) bP += re[i]; w -= lg[i - 6]; }
                tony += bP / bB; cen = cen / sum * 31.25 / 1000; sc += cen; qc += cen * cen;
                double sr = 0; for (int b = 0; b < 5; b++) { double p = 0; for (int i = pasma[b]; i < pasma[b + 1]; i++) p += re[i]; sr += op[b] = Math.Log(p); }
                for (int b = 0; b < 5; b++) { double v = op[b] - sr / 5; sB[b] += v; qB[b] += v * v; }
                n++;
            }
            F[6] = F[7] = F[8] = 0; if (n < 3) return;
            for (int b = 0; b < 5; b++) F[6] += Math.Sqrt(Math.Max(0, qB[b] / n - sB[b] / n * (sB[b] / n))) / 5;
            F[7] = Math.Sqrt(Math.Max(0, qc / n - sc / n * (sc / n))); F[8] = tony / n;
        }
        // reguły (start, zanim model się nauczy): prawdopodobieństwo mowy 0–1 – barwa zmienia się co głoskę, głośność co sylabę, środek widma skacze między samogłoską a „s”
        public static double MowaRegula(double[] F) => (Math.Clamp((F[6] - 0.75) / 0.5, 0, 1) + Math.Clamp((F[4] - 0.25) / 0.4, 0, 1) + Math.Clamp((F[7] - 0.3) / 0.6, 0, 1)) / 3;
        // 💥 wybuch, strzał: szczyt ponad medianą okna z szumem (także na tle muzyki i na brzegu okna); poza tym: tony = muzyka, szum bez tonów = efekt
        static (Rodzaj, int) Decyzja(double mowa, double[] F, double[] rms, double[] zcr, int nr)
        {
            var srt = new double[nr]; Array.Copy(rms, srt, nr); Array.Sort(srt); double med = srt[nr / 2]; int fm = 0; for (int f = 1; f < nr; f++) if (rms[f] > rms[fm]) fm = f;
            double szczyt = 20 * Math.Log10((rms[fm] + 1e-9) / (med + 1e-9));
            if (mowa < 0.5 && szczyt > 8 && zcr[fm] > 0.15) return (Rodzaj.Efekty, (int)Math.Clamp(50 + (szczyt - 8) * 6, 50, 99));
            if (mowa >= 0.5) return (Rodzaj.Mowa, (int)Math.Min(99, 50 + (mowa - 0.5) * 98));
            return F[8] < ProgTonow ? (Rodzaj.Efekty, (int)Math.Clamp(50 + (ProgTonow - F[8]) * 250, 50, 95)) : (Rodzaj.Muzyka, (int)Math.Clamp(50 + (F[8] - ProgTonow) * 250, 50, 95));
        }
        const double ProgTonow = 0.28;
        // czysta funkcja (testy, stanowisko): same reguły
        public static (Rodzaj, int) Klasyfikuj(float[] x, double[] rms, double[] zcr)
        {
            var F = new double[NC]; if (!Cechy(x, rms, zcr, F, out _, out _)) return (Rodzaj.Cisza, 100);
            return Decyzja(MowaRegula(F), F, rms, zcr, x.Length / Ramka);
        }

        // 🎓 nauka rozpoznawania (krok 1): napis na ekranie Odtwarzacza Velivo = ktoś mówi – prawdziwa odpowiedź; model (regresja logistyczna) uczy się na bieżąco,
        //    a trafność modelu i reguł liczona na tych samych odpowiedziach, ZANIM model się na nich uczy (uczciwy pomiar); model zastępuje reguły dopiero, gdy jest lepszy
        public readonly double[] W = new double[NC]; public long Probki; public double TrafModel = double.NaN, TrafReguly = double.NaN;
        // 🎯 próg pewności z pomiaru (krok 3): trafność decyzji z napisami w przedziałach pewności 50–54 … 95–99 %; próg = najniższa pewność, od której SI myli się najwyżej w 5 % (≥ 300 próbek), inaczej 70
        public readonly double[] Ok = new double[10], Ile = new double[10]; public volatile int Prog = 70;
        void ProgLicz()
        {
            double ok = 0, il = 0; int p = 70;
            for (int b = 9; b >= 0; b--) { ok += Ok[b]; il += Ile[b]; if (il >= 300 && ok / il >= 0.95) p = 50 + 5 * b; else if (il >= 300) break; }
            Prog = Math.Clamp(p, 55, 90);
        }
        public bool ModelLepszy => Probki >= 3000 && TrafModel > TrafReguly + 0.02;
        static string PlikModelu => System.IO.Path.Combine(App.DataDir, "si-model2.json");
        public double MowaModel(double[] F) { double z = 0; for (int k = 0; k < NC; k++) z += W[k] * F[k]; return 1 / (1 + Math.Exp(-z)); }
        public void Naucz(double[] F, bool mowa)
        {
            double pm = MowaModel(F), pr = MowaRegula(F), y = mowa ? 1 : 0;
            double tm = (pm >= 0.5) == mowa ? 1 : 0, tr = (pr >= 0.5) == mowa ? 1 : 0;
            TrafModel = double.IsNaN(TrafModel) ? tm : TrafModel + (tm - TrafModel) / 2000; TrafReguly = double.IsNaN(TrafReguly) ? tr : TrafReguly + (tr - TrafReguly) / 2000;   // ostatnie ok. 200 s z napisami
            double pu = ModelLepszy ? pm : pr; int bin = Math.Min(9, (int)((Math.Abs(pu - 0.5) * 2 * 49) / 5)); Ile[bin]++; if ((pu >= 0.5) == mowa) Ok[bin]++; if (Probki % 100 == 0) ProgLicz();   // trafność decyzji, której SI naprawdę używa
            for (int k = 0; k < NC; k++) W[k] += 0.05 * ((y - pm) * F[k] - 0.0005 * W[k]);
            Probki++;
        }
        public void ZapiszModel() { try { var d = new double[NC + 23]; Array.Copy(W, d, NC); Array.Copy(Ok, 0, d, NC + 3, 10); Array.Copy(Ile, 0, d, NC + 13, 10); d[NC] = Probki; d[NC + 1] = double.IsNaN(TrafModel) ? -1 : TrafModel; d[NC + 2] = double.IsNaN(TrafReguly) ? -1 : TrafReguly; System.IO.Directory.CreateDirectory(App.DataDir); System.IO.File.WriteAllText(PlikModelu, System.Text.Json.JsonSerializer.Serialize(d)); } catch (Exception) { } }
        public void WczytajModel()
        {
            try { var d = System.Text.Json.JsonSerializer.Deserialize<double[]>(System.IO.File.ReadAllText(PlikModelu)); if (d != null && d.Length >= NC + 3) { Array.Copy(d, W, NC); if (d.Length == NC + 23) { Array.Copy(d, NC + 3, Ok, 0, 10); Array.Copy(d, NC + 13, Ile, 0, 10); ProgLicz(); } Probki = (long)d[NC]; TrafModel = d[NC + 1] < 0 ? double.NaN : d[NC + 1]; TrafReguly = d[NC + 2] < 0 ? double.NaN : d[NC + 2]; } }
            catch (Exception) { }
        }
        // napis z Odtwarzacza Velivo (pamięć współdzielona): 1 napis na ekranie, 0 brak napisu, -1 brak danych; ważny 1 s
        System.IO.MemoryMappedFiles.MemoryMappedViewAccessor napisV; System.IO.MemoryMappedFiles.MemoryMappedFile napisF;   // uchwyt trzymany: bez niego Windows kasuje nazwę po sprzątaniu pamięci .NET i Odtwarzacz pisze do innej kopii
        void NapisOtworz() { if (napisV != null) return; napisF = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(@"Local\Velivo.Odtwarzacz.Napis", 512); napisV = napisF.CreateViewAccessor(); } readonly sbyte[] napisH = new sbyte[15]; int napisI;
        int Napis()
        {
            try { NapisOtworz(); return Environment.TickCount64 - napisV.ReadInt64(8) > 1000 ? -1 : napisV.ReadInt32(0); }
            catch (Exception) { return -1; }
        }
        // 🎓 co gra w Odtwarzaczu Velivo (film / kanał) – nauka osobno dla każdego; null, gdy brak świeżej wiadomości
        readonly char[] tytC = new char[200];
        public string Tytul()
        {
            try
            {
                NapisOtworz();
                if (Environment.TickCount64 - napisV.ReadInt64(8) > 2000) return null;
                int n = Math.Clamp(napisV.ReadInt32(16), 0, 200); if (n == 0) return null; napisV.ReadArray(20, tytC, 0, n); return new string(tytC, 0, n);
            }
            catch (Exception) { return null; }
        }
    }
}
