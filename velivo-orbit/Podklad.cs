using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoOrbit
{
    // 🎧 spokojny podkład w pętli (właściciel 2026-12-23, trzy kolejne 2026-12-24): dwanaście własnych ambientów, dwa z fortepianem, albo plik użytkownika. Sam cichnie, gdy gra inny program, i wraca po chwili ciszy.
    // Jeden wątek, tylko gdy podkład jest włączony; w ciszy nie trzyma urządzenia
    static class Podklad
    {
        internal const int Bez = 0, Synth = 6, Wlasny = 7, NaStart = 9; internal static readonly string[] Nazwy = { "Bez muzyki w tle", "Dryf", "Głębia", "Gwiezdny pył", "Samotne dźwięki", "Miękkie akordy", "Płynący synth", "Muzyka pokładowa", "Nieważkość", "Daleki chór", "Światło gwiazd", "Zaćmienie słońca", "Lot komety", "Wschód planety" };
        internal static readonly int[] Nasze = { 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13 };   // numery są zapisane w ustawieniach, więc 7 zostaje własnym plikiem
        internal static readonly string[] Rozszerzenia = { ".wav", ".mp3", ".m4a", ".aac", ".wma", ".flac" };
        static readonly string[] _zasoby = { null, "dryf", "glebia", "pyl", "samotne", "akordy", "synth", null, "niewazkosc", "chor", "swiatlo", "zacmienie", "kometa", "wschod" };
        // nasze dźwięki kręgów grają nutami D E F# A H: pasują do utworów w D, A, H i G, a przy utworach w C, a i F schodzą o cały ton (właściciel 2026-12-24: mają współpracować niezależnie od tego, co się ustawi). Sprawdza to dokumentacja/podklad-orbit/zgodnosc.py
        static readonly int[] _tony = { 0, 0, 0, 0, 0, -2, -2, 0, 0, -2, 0, 0, -2, 0 };
        static readonly object _kl = new object(); static Thread watek; static readonly AutoResetEvent _budz = new AutoResetEvent(false); static volatile int ktory; static volatile string plik; static volatile int zmiana; static double glosno = 0.35; static volatile bool zablokowany, zatrzymany; static Action<string> blad; static volatile bool losowo; static readonly Random los = new Random();
        // co właśnie gra i od kiedy; wagi losowania podaje własna nauka Orbita (Nauka.WagiMuzyki), null = po równo
        internal static volatile int Teraz, Od; internal static volatile double[] Wagi; internal static volatile Action<int> Zmieniono;
        // co już zagrało w tej kolejce: każdy utwór wraca dopiero, gdy zagrają wszystkie (właściciel 2026-12-27), a nauka decyduje tylko, które prędzej. Cztery ostatnie nie zaczynają nowej kolejki, więc nic nie wraca zaraz. Kolejka przechodzi przez ponowne uruchomienie (Uklad.PodkladGrane)
        static volatile int[] grane = new int[0], ostatnie = new int[0]; internal static int[] Grane { get => grane; set { grane = (value ?? new int[0]).Where(i => Pula.Contains(i)).Distinct().ToArray(); ostatnie = Koncowka(grane); } }
        static int[] Koncowka(int[] g) => g.Skip(Math.Max(0, g.Length - 4)).ToArray();
        internal static int Losuj(int bez)
        {
            var pula = Pula; var g = grane.Contains(bez) ? grane : grane.Concat(new[] { bez }).ToArray(); var o = ostatnie.Contains(bez) ? ostatnie : Koncowka(ostatnie.Concat(new[] { bez }).ToArray()); if (pula.All(g.Contains)) g = new int[0];
            var l = pula.Where(i => !g.Contains(i) && !o.Contains(i)).ToList(); if (l.Count == 0) l = pula.Where(i => !g.Contains(i) && i != bez).ToList(); if (l.Count == 0) { g = new int[0]; l = pula.Where(i => i != bez).ToList(); }
            var w = Wagi; double W(int i) => w == null || i >= w.Length ? 1 : w[i]; double s = l.Sum(W) * los.NextDouble(); int n = l[l.Count - 1]; foreach (int i in l) if ((s -= W(i)) <= 0) { n = i; break; } grane = g.Concat(new[] { n }).ToArray(); ostatnie = Koncowka(o.Concat(new[] { n }).ToArray()); return n;
        }
        // własne utwory użytkownika (właściciel 2026-12-27: „uwzględniane jako w losowych również”): numer bierze się z nazwy pliku, więc dokładanie i usuwanie innych go nie zmienia
        const int OdMoich = 100; static volatile string[] moje = new string[0]; internal static string[] Moje { get => moje; set => moje = value; }
        internal static bool Moj(int k) => k == Wlasny || k >= OdMoich;
        internal static int Numer(string p) { uint h = 2166136261; foreach (char c in Path.GetFileName(p).ToLowerInvariant()) h = (h ^ c) * 16777619; return OdMoich + (int)(h & 0x3FFFFFFF); }
        internal static string Sciezka(int nr) => nr == Wlasny || plik != null && Numer(plik) == nr ? plik : moje.FirstOrDefault(p => Numer(p) == nr);
        static int[] Pula => Nasze.Concat(moje.Select(Numer)).ToArray();
        internal static double MinutOd = 8, MinutDo = 16;   // losowo: tyle gra jeden, zanim powoli ustąpi następnemu
        internal static volatile int Zmian; internal static volatile int Buforow;   // ile oddano do karty - do sprawdzenia, że naprawdę gra

        // 🌿 ton do relaksu grający cicho pod utworem, na życzenie (właściciel 2026-12-24: „coś jak w Opera Air”). Częstotliwość jest dokładna: to utwór i nasze odgłosy przestrajają się do niej o najwyżej półtora półtonu, żeby ton był jedną z ich nut.
        // Dwa ostatnie są binauralne: ucho lewe i prawe dostają tony różniące się o 7,5 albo 10 Hz, więc działają tylko w słuchawkach
        internal static readonly string[] Tony = { "", "174 Hz, głęboki spokój", "285 Hz, relaks", "396 Hz, wyciszenie", "432 Hz, łagodny relaks", "528 Hz, medytacja", "639 Hz, spokojna medytacja", "Theta 7,5 Hz, słuchawki", "Alfa 10 Hz, słuchawki" };
        internal const int Binauralne = 7; static readonly double[] _tonHz = { 0, 174, 285, 396, 432, 528, 639, 216, 216 }, _tonRoznica = { 0, 0, 0, 0, 0, 0, 0, 7.5, 10 }; static volatile int ton, tonGlos = 2;
        internal static void UstawTon(int nr, int glos) { tonGlos = glos; if (ton != nr) { ton = nr; Dzwiek.Ton = Przesuniecie(ktory); zmiana++; } }
        // o ile przesunąć: utwory w C, a, F mają nuty C D E G A, pozostałe i nasze odgłosy D E F# A H (strój A = 432 Hz)
        static double DoTonu(int k)
        {
            if (ton == 0) return 0; if (Moj(k)) k = Wlasny; double t = 69 + 12 * Math.Log(_tonHz[ton] / 432, 2), naj = 99; foreach (int n in _tony[k] == -2 ? new[] { 0, 2, 4, 7, 9 } : new[] { 2, 4, 6, 9, 11 }) { double s = (t - n) % 12; if (s > 6) s -= 12; if (Math.Abs(s) < Math.Abs(naj)) naj = s; } return Math.Abs(naj) < 0.02 ? 0 : naj;
        }
        internal static double Przesuniecie(int k, bool zTonem = true) => _tony[Moj(k) ? Wlasny : k] + (zTonem ? DoTonu(k) : 0);
        // utwór gotowy do grania w podanej częstotliwości; użytkownika - w pętli albo raz, w głośności naszych
        static (IZrodlo z, Zakladka moj) Utwor(int k, string p, int hz)
        {
            if (!Moj(k)) { IZrodlo n = new Nasz(_zasoby[k]); double s = DoTonu(k); return (s == 0 && n.Hz == hz ? n : new Przestrojony(n, s, hz), null); }
            var o = Otworz(p); try { var m = new Zakladka(o); IZrodlo z = new Glosnik(m, Wyrownaj(m)); m.Raz = () => losowo; return (z.Hz == hz ? z : new Przestrojony(z, 0, hz), m); } catch { o.Dispose(); throw; }
        }
        // nasze utwory mają 24 kHz; gdy w kolejce są też pliki użytkownika, wszystko gra w 48 kHz, żeby niczego im nie obciąć
        static int Czestotliwosc(int k) => Moj(k) || losowo && k != Bez && moje.Length > 0 ? 48000 : 24000;

        internal static void Ustaw(int k, string p, int glos, bool losuj, Action<string> naBlad)
        {
            Volatile.Write(ref glosno, glos == 1 ? 0.18 : glos == 2 ? 0.35 : 0.7); blad = naBlad; losowo = losuj; if (ktory != k || k == Wlasny && plik != p) { plik = p; ktory = k; Dzwiek.Ton = Przesuniecie(k); Teraz = k == Wlasny ? Numer(p) : k; Od = Environment.TickCount; zmiana++; }
            if (k != Bez || ton != 0) lock (_kl) if (watek == null) (watek = new Thread(Praca) { IsBackground = true, Name = "Velivo-podklad", Priority = ThreadPriority.AboveNormal }).Start(); _budz.Set();
        }
        internal static void Zablokowany(bool tak) { zablokowany = tak; _budz.Set(); }
        internal static void OdNowa() { zmiana++; Teraz = ktory; _budz.Set(); }   // to, co gra, zniknęło z listy
        internal static void Zatrzymany(bool tak) { zatrzymany = tak; _budz.Set(); }

        // ---------- odtwarzanie ----------
        static void Praca()
        {
            while (true)
            {
                int k = ktory, z = zmiana; if (k == Bez && ton == 0) { _budz.WaitOne(); continue; } string p = plik;
                try { var (s, moj) = k == Bez ? (new Cisza(), null) : Utwor(k, p, Czestotliwosc(k)); Graj(s, moj, z, k == Wlasny ? Numer(p) : k); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is COMException || ex is InvalidCastException || ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "podkład"); if (zmiana == z) { ktory = Bez; blad?.Invoke(p); } }
            }
        }
        // głośny plik użytkownika schodzi do poziomu naszych; ciszy nie podgłaśnia
        static double Wyrownaj(IZrodlo s) { var b = new short[s.Hz * 2]; double e = 0; long n = 0; for (int i = 0; i < 20; i++) { int r = s.Czytaj(b); if (r == 0) break; for (int j = 0; j < r; j++) e += (double)b[j] * b[j]; n += r; } s.Poczatek(); if (n == 0) throw new InvalidDataException("pusty dźwięk"); double rms = Math.Sqrt(e / n) / 32768; return rms < 1e-5 ? 1 : Math.Min(1, 0.07 / rms); }
        // ile słychać starego i nowego utworu: w zgodnych tonacjach przenikają się, w obcych stary najpierw wybrzmiewa, a nowy wchodzi po oddechu, żeby akordy się nie gryzły (właściciel 2026-12-24: „przejścia i tonacja jest ważna”)
        internal static (double, double) Udzialy(double x, bool obcy) { double a = obcy ? Math.Min(1, x / 0.52) : x, b = obcy ? Math.Max(0, (x - 0.46) / 0.54) : x; return (Math.Cos(a * Math.PI / 2), Math.Sin(b * Math.PI / 2)); }
        static void Graj(IZrodlo s, Zakladka moj, int z, int nr)
        {
            Task<(IZrodlo z, Zakladka moj, int n)> szykuje = null; IZrodlo nast = null; Zakladka nastMoj = null; try { Graj(); } finally { s.Dispose(); nast?.Dispose(); szykuje?.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result.z.Dispose(); else Dziennik.Blad(t.Exception, "podkład"); }); }
            void Graj()
            {
                int ramek = s.Hz / 8; var b = new short[ramek * 2]; double g = 0; int cicho = 4, glosni = 0; DateTime spr = DateTime.MinValue; short[] b2 = null; bool tonNast = false, obcy = false; var tn = ton == 0 ? null : new TonRelaksu(s.Hz, _tonHz[ton], _tonRoznica[ton]); double zakl = 0, doZmiany = Ile(); double Ile() => (MinutOd + (MinutDo - MinutOd) * los.NextDouble()) * 60;
                while (zmiana == z)
                {
                    if (Sprawdz(ref spr, ref cicho, ref glosni) || zablokowany || zatrzymany) { _budz.WaitOne(1000); continue; }
                    using (var w = new Wyjscie(s.Hz, ramek)) while (true)
                        {
                            bool koniec = zmiana != z || zablokowany || zatrzymany || Sprawdz(ref spr, ref cicho, ref glosni); double cel = koniec ? 0 : Volatile.Read(ref glosno); if (koniec && g < 0.0005) break;
                            Pelny(s, b);
                            // losowo: następny narasta, gdy poprzedni cichnie; razem mają stałą głośność
                            if (nr != Bez && nast == null && szykuje == null && (moj?.Koniec == true || losowo && (doZmiany -= 0.125) <= 0)) { int bylo = nr, hz = s.Hz; szykuje = Task.Run(() => Nastepny(bylo, hz)); }
                            if (nast == null && szykuje?.IsCompleted == true) { int byl = nr; (nast, nastMoj, nr) = szykuje.GetAwaiter().GetResult(); szykuje = null; Zmieniono?.Invoke(byl); obcy = Moj(byl) || Moj(nr) || Przesuniecie(nr) != Przesuniecie(byl); tonNast = true; zakl = 0; b2 = b2 ?? new short[b.Length]; Zmian++; }
                            if (nast != null)
                            {
                                Pelny(nast, b2); double kr = 1 / (s.Hz * 10.0); for (int i = 0; i < b.Length; i += 2) { zakl = Math.Min(1, zakl + kr); var (c, d) = Udzialy(zakl, obcy); if (tonNast && zakl >= 0.5) { tonNast = false; if (zmiana == z) { Dzwiek.Ton = Przesuniecie(nr); Teraz = nr; Od = Environment.TickCount; } } b[i] = Sc(b[i] * c + b2[i] * d); b[i + 1] = Sc(b[i + 1] * c + b2[i + 1] * d); } if (zakl >= 1) { s.Dispose(); s = nast; moj = nastMoj; nast = null; nastMoj = null; doZmiany = Ile(); }
                            }
                            tn?.Dodaj(b, tonGlos, 1);
                            double tempo = 1 / (s.Hz * (koniec ? 0.35 : 1.6)); for (int i = 0; i < b.Length; i += 2) { g += (cel - g) * tempo; b[i] = (short)Math.Round(b[i] * g); b[i + 1] = (short)Math.Round(b[i + 1] * g); } if (!w.Oddaj(b)) { _budz.WaitOne(2000); break; } Buforow++;
                        }
                }
            }
        }
        // plik użytkownika, którego nie da się odczytać, wypada z kolejki i gra następny
        static (IZrodlo, Zakladka, int) Nastepny(int bylo, int hz)
        {
            while (true)
            {
                int n = Losuj(bylo); string p = Sciezka(n);
                try { var (z, m) = Utwor(n, p, hz); return (z, m, n); }
                catch (Exception ex) when (Moj(n) && (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is COMException || ex is InvalidCastException || ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is ArgumentException || ex is NotSupportedException)) { Dziennik.Blad(ex, "podkład"); moje = moje.Where(x => x != p).ToArray(); }
            }
        }
        // alarm: zaczyna cicho, przez pół minuty dochodzi do pełnej głośności
        internal static void Dzwonek(string nazwa, Func<bool> gra)
        {
            using (var s = new Nasz(nazwa)) { int ramek = s.Hz / 8; var b = new short[ramek * 2]; double g = 0.12; using (var w = new Wyjscie(s.Hz, ramek)) while (gra()) { Pelny(s, b); g = Math.Min(0.95, g + 0.83 / 240); for (int i = 0; i < b.Length; i++) b[i] = Sc(b[i] * g); if (!w.Oddaj(b)) { Thread.Sleep(1500); return; } } }
        }
        static short Sc(double x) => (short)Math.Max(-32768, Math.Min(32767, Math.Round(x)));
        static void Pelny(IZrodlo s, short[] b) { int r = 0, puste = 0; while (r < b.Length) { int x = s.Czytaj(b, r); if (x == 0) { if (++puste > 2) throw new InvalidDataException("dźwięk się urwał"); s.Poczatek(); } else { puste = 0; r += x; } } }
        // co sekundę: czy słychać inny program. Dwa razy z rzędu = cichnie (krótki sygnał powiadomienia nie wystarczy), cztery sekundy ciszy = wraca
        static bool Sprawdz(ref DateTime spr, ref int cicho, ref int glosni)
        {
            var t = DateTime.UtcNow; if ((t - spr).TotalMilliseconds >= 1000 || t < spr)
            {
                spr = t; bool slychac; try { slychac = OknoAlarmu.Dzwoni || Inni(); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException) { slychac = false; }   // bez karty dźwiękowej Windows nie ma czego podać
                if (PelnyEkran()) { glosni = 2; cicho = 0; } else if (slychac) { glosni++; if (glosni >= 2) cicho = 0; } else { glosni = 0; if (cicho < 4) cicho++; }
            }
            return cicho < 4;
        }
        internal static Func<bool> PelnyEkran = Przestrzen.CudzyPelnyEkran;   // gra na całym ekranie wycisza od razu, także gdy sama akurat milczy
        internal static Func<bool> Inni = () => GlosProgramu.SlychacInnych();

        // ---------- karta dźwiękowa ----------
        sealed class Wyjscie : IDisposable
        {
            const int Ile = 6; readonly IntPtr h; readonly IntPtr[] n = new IntPtr[Ile], d = new IntPtr[Ile]; readonly int cb = Marshal.SizeOf(typeof(Dzwiek.Naglowek)), fl = Marshal.OffsetOf(typeof(Dzwiek.Naglowek), "Flagi").ToInt32(); int nast; readonly bool otwarte;
            internal Wyjscie(int hz, int ramek)
            {
                var f = new Dzwiek.Format { Typ = 1, Kanaly = 2, Hz = hz, Bity = 16, Blok = 4, Bajty = hz * 4 }; otwarte = Dzwiek.waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) == 0; if (!otwarte) return;
                for (int i = 0; i < Ile; i++) { d[i] = Marshal.AllocHGlobal(ramek * 4); n[i] = Marshal.AllocHGlobal(cb); Marshal.StructureToPtr(new Dzwiek.Naglowek { Dane = d[i], Dlugosc = ramek * 4 }, n[i], false); Dzwiek.waveOutPrepareHeader(h, n[i], cb); }
            }
            // czeka na wolny bufor; false = karta przestała odbierać (odłączone słuchawki) - trzeba otworzyć od nowa
            internal bool Oddaj(short[] b)
            {
                if (!otwarte) return false; int i = nast; for (int k = 0; (Marshal.ReadInt32(n[i], fl) & 0x10) != 0; k++) { if (k > 120) return false; Thread.Sleep(25); }
                Marshal.Copy(b, 0, d[i], b.Length); nast = (i + 1) % Ile; return Dzwiek.waveOutWrite(h, n[i], cb) == 0;
            }
            public void Dispose()
            {
                if (!otwarte) return; for (int k = 0; k < 60 && n.Any(x => (Marshal.ReadInt32(x, fl) & 0x10) != 0); k++) Thread.Sleep(25);
                Dzwiek.waveOutReset(h); for (int i = 0; i < Ile; i++) { Dzwiek.waveOutUnprepareHeader(h, n[i], cb); Marshal.FreeHGlobal(n[i]); Marshal.FreeHGlobal(d[i]); } Dzwiek.waveOutClose(h);
            }
        }

        // ---------- źródła: zawsze stereo 16 bit; 0 = koniec ----------
        internal interface IZrodlo : IDisposable { int Hz { get; } int Czytaj(short[] b, int od = 0); void Poczatek(); }
        internal static IZrodlo Otworz(string p) { if (!File.Exists(p)) throw new FileNotFoundException("nie ma pliku podkładu", p); p = PlikiRobocze.Szybki(p); if (p.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return new PlikWav(p); return new PlikWindows(p); }

        // nasz ambient: 24 kHz, środek i bok, 4 bity na próbkę (IMA ADPCM); stan na wejściu pętli jest zapisany, więc koniec łączy się z początkiem bez trzasku
        internal sealed class Nasz : IZrodlo
        {
            static readonly int[] _krok = Kroki(), _ruch = { -1, -1, -1, -1, 2, 4, 6, 8 }; readonly byte[] a; readonly int n; int poz; readonly int[] p = new int[2], x = new int[2];
            static int[] Kroki() { return new[] { 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 }; }
            public int Hz => 24000;
            internal Nasz(string nazwa) { using (var s = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/VelivoOrbit;component/podklad/" + nazwa + ".adp")).Stream) using (var m = new MemoryStream()) { s.CopyTo(m); a = m.ToArray(); } n = a.Length - 8; Poczatek(); }
            public void Poczatek() { poz = 0; for (int k = 0; k < 2; k++) { p[k] = BitConverter.ToInt16(a, k * 4); x[k] = BitConverter.ToInt16(a, k * 4 + 2); } }
            int Dalej(int k, int bajt)
            {
                int c = (poz & 1) == 0 ? a[bajt] & 15 : a[bajt] >> 4, s = _krok[x[k]], v = s >> 3; if ((c & 4) != 0) v += s; if ((c & 2) != 0) v += s >> 1; if ((c & 1) != 0) v += s >> 2;
                p[k] = Math.Max(-32768, Math.Min(32767, (c & 8) != 0 ? p[k] - v : p[k] + v)); x[k] = Math.Max(0, Math.Min(88, x[k] + _ruch[c & 7])); return p[k];
            }
            public int Czytaj(short[] b, int od = 0)
            {
                int i = od; for (; i + 1 < b.Length && poz < n; i += 2, poz++) { int s = Dalej(0, 8 + (poz >> 1)), r = Dalej(1, 8 + n / 2 + (poz >> 1)); b[i] = (short)Math.Max(-32768, Math.Min(32767, s + r)); b[i + 1] = (short)Math.Max(-32768, Math.Min(32767, s - r)); }
                return i - od;
            }
            public void Dispose() { }
        }
        internal sealed class Glosnik : IZrodlo { readonly IZrodlo z; readonly double g; internal Glosnik(IZrodlo s, double ile) { z = s; g = ile; } public int Hz => z.Hz; public int Czytaj(short[] b, int od = 0) { int r = z.Czytaj(b, od); for (int i = od; i < od + r; i++) b[i] = Sc(b[i] * g); return r; } public void Poczatek() => z.Poczatek(); public void Dispose() => z.Dispose(); }
        internal sealed class Cisza : IZrodlo { public int Hz => 24000; public int Czytaj(short[] b, int od = 0) { Array.Clear(b, od, b.Length - od); return b.Length - od; } public void Poczatek() { } public void Dispose() { } }
        // utwór w pętli grany odrobinę wyżej albo niżej albo w innej częstotliwości: krzywa przez cztery sąsiednie próbki. Nigdy się nie kończy
        internal sealed class Przestrojony : IZrodlo
        {
            readonly IZrodlo z; readonly double kr; readonly short[] t = new short[8192]; double p = 1; public Przestrojony(IZrodlo s, double poltony, int hz) { z = s; Hz = hz; kr = Math.Pow(2, poltony / 12) * s.Hz / hz; Dolej(0); }
            public int Hz { get; }
            void Dolej(int od) { while (od < t.Length) { int r = z.Czytaj(t, od); if (r == 0) z.Poczatek(); else od += r; } }
            public void Poczatek() { z.Poczatek(); p = 1; Dolej(0); }
            public int Czytaj(short[] b, int od = 0)
            {
                for (int i = od; i + 1 < b.Length; i += 2, p += kr)
                {
                    int c = (int)p; if (c + 2 >= t.Length / 2) { int zost = t.Length - (c - 1) * 2; Array.Copy(t, (c - 1) * 2, t, 0, zost); Dolej(zost); p -= c - 1; c = 1; }
                    double q = p - c; for (int k = 0; k < 2; k++) { double x0 = t[2 * c - 2 + k], x1 = t[2 * c + k], x2 = t[2 * c + 2 + k], x3 = t[2 * c + 4 + k]; b[i + k] = Sc(x1 + 0.5 * q * (x2 - x0 + q * (2 * x0 - 5 * x1 + 4 * x2 - x3 + q * (3 * (x1 - x2) + x3 - x0)))); }
                }
                return b.Length - od;
            }
            public void Dispose() => z.Dispose();
        }
        // sam ton: sinus z cichą oktawą niżej (binauralny: z oktawą wyżej, żeby różnica między uszami została czysta), powoli oddycha. Sinus z tablicy, więc prawie nic nie kosztuje
        internal sealed class TonRelaksu
        {
            static readonly float[] _sin = Enumerable.Range(0, 4097).Select(i => (float)Math.Sin(2 * Math.PI * i / 4096)).ToArray(); readonly double[] f = new double[4], krok = new double[4]; readonly double a2, sila, kr; double oddech, slad = 1;
            internal TonRelaksu(int hz, double ton, double roznica) { bool bin = roznica > 0; double l = ton - roznica / 2, r = ton + roznica / 2, o = bin ? 2 : 0.5; krok = new[] { l / hz, r / hz, l * o / hz, r * o / hz }; a2 = bin ? 0.35 : 0.4; sila = ton > 350 ? 0.7 : 1; kr = 1.0 / (hz * 12.0); }
            static double S(double x) { x *= 4096; int i = (int)x; return _sin[i] + (_sin[i + 1] - _sin[i]) * (x - i); }
            // głośność względem utworu: ok. 14, 9 i 4 dB pod nim. Idzie za nim (właściciel 2026-12-24: „niech się do podkładów dopasowuje”): w cichym miejscu schodzi, w pełniejszym odrobinę rośnie, zawsze powoli; w ciszy gra równo
            internal void Dodaj(short[] b, int glos, double poziom)
            {
                double g = 32768 * 0.06 * Math.Sqrt(2) * (glos == 1 ? 0.2 : glos == 2 ? 0.36 : 0.63) * sila / Math.Max(0.05, poziom);
                double en = 0; for (int i = 0; i < b.Length; i += 2) en += (double)b[i] * b[i]; double rms = Math.Sqrt(en / Math.Max(1, b.Length / 2)) / 32768 * poziom, cel = rms < 1e-5 ? 1 : Math.Max(0.55, Math.Min(1.35, Math.Sqrt(rms / 0.06))), wolno = kr * 6;   // ok. 2 s
                for (int i = 0; i + 1 < b.Length; i += 2)
                {
                    slad += (cel - slad) * wolno; double e = g * slad * (0.85 + 0.15 * S(oddech)); oddech += kr; if (oddech >= 1) oddech -= 1; b[i] = Sc(b[i] + e * (S(f[0]) + a2 * S(f[2]))); b[i + 1] = Sc(b[i + 1] + e * (S(f[1]) + a2 * S(f[3])));
                    for (int k = 0; k < 4; k++) { f[k] += krok[k]; if (f[k] >= 1) f[k] -= 1; }
                }
            }
        }
        // plik użytkownika zapętlony na zakładkę: ostatnie 4 sekundy cichną, gdy początek już narasta - bez przerwy i bez trzasku. Przy losowaniu utwór dłuższy niż minuta gra raz: na 4 sekundy przed jego końcem Koniec woła następny, a po nim jest cisza
        internal sealed class Zakladka : IZrodlo
        {
            internal Func<bool> Raz = () => false; internal bool Koniec { get; private set; }
            readonly IZrodlo z; readonly List<short> k = new List<short>(); long razem, cale; readonly short[] t = new short[8192]; public Zakladka(IZrodlo s) { z = s; }
            public int Hz => z.Hz; int Zapas => z.Hz * 8;
            public void Poczatek() { z.Poczatek(); k.Clear(); razem = cale = 0; Koniec = false; }
            public int Czytaj(short[] b, int od = 0)
            {
                int ile = b.Length - od; while (k.Count < Zapas + ile)
                {
                    int r = z.Czytaj(t); if (r > 0) { for (int i = 0; i < r; i++) k.Add(t[i]); razem += r; cale += r; continue; } if (razem == 0) return 0; if (Koniec || cale >= z.Hz * 120L && Raz()) { Koniec = true; k.AddRange(new short[t.Length]); continue; }
                    int n = (int)Math.Min(Math.Min(k.Count, Zapas), razem / 3) / 2 * 2, p = k.Count - n; razem = 0; z.Poczatek(); int j = 0; while (j < n && (r = z.Czytaj(t)) > 0) for (int i = 0; i < r; i++, j++) { if (j >= n) { k.Add(t[i]); continue; } double x = (j / 2 + 0.5) / (n / 2) * Math.PI / 2; k[p + j] = Sc(k[p + j] * Math.Cos(x) + t[i] * Math.Sin(x)); } razem = j;
                }
                k.CopyTo(0, b, od, ile); k.RemoveRange(0, ile); return ile;
            }
            public void Dispose() => z.Dispose();
        }
        // WAV czytany prosto z dysku, bez kodeków i bez wczytywania całości
        sealed class PlikWav : IZrodlo
        {
            readonly FileStream f; readonly int typ, kan, bity; readonly long od, dl; long poz; byte[] t = new byte[0]; public int Hz { get; }
            internal PlikWav(string p)
            {
                f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16); try
                {
                    var r = new BinaryReader(f); if (f.Length < 44 || r.ReadInt32() != 0x46464952) throw new InvalidDataException("to nie jest WAV"); r.ReadInt32(); if (r.ReadInt32() != 0x45564157) throw new InvalidDataException("to nie jest WAV");
                    while (od == 0 && f.Position + 8 <= f.Length) { int id = r.ReadInt32(); long n = r.ReadUInt32(), q = f.Position; if (id == 0x20746D66 && n >= 16) { typ = r.ReadUInt16(); kan = r.ReadUInt16(); Hz = r.ReadInt32(); r.ReadInt32(); r.ReadUInt16(); bity = r.ReadUInt16(); if (typ == 0xFFFE && n >= 26) { r.ReadInt64(); typ = r.ReadUInt16(); } } else if (id == 0x61746164 && kan > 0) { od = q; dl = Math.Min(n, f.Length - q); break; } f.Position = Math.Min(f.Length, q + n + (n & 1)); }
                    if (od == 0 || !(typ == 1 && (bity == 8 || bity == 16 || bity == 24 || bity == 32) || typ == 3 && bity == 32) || kan > 8 || Hz < 8000 || Hz > 192000) throw new InvalidDataException("WAV typ " + typ + ", kanały " + kan + ", Hz " + Hz + ", bity " + bity); Poczatek();
                }
                catch { f.Dispose(); throw; }
            }
            public void Poczatek() { f.Position = od; poz = 0; }
            public int Czytaj(short[] b, int z = 0)
            {
                int bl = kan * bity / 8, chce = (int)Math.Min((b.Length - z) / 2, (dl - poz) / bl); if (chce <= 0) return 0; if (t.Length < chce * bl) t = new byte[chce * bl]; int m = 0, r; while (m < chce * bl && (r = f.Read(t, m, chce * bl - m)) > 0) m += r; chce = m / bl; poz += chce * bl;
                short P(int q) => bity == 8 ? (short)((t[q] - 128) << 8) : bity == 16 ? BitConverter.ToInt16(t, q) : bity == 24 ? (short)(t[q + 1] | t[q + 2] << 8) : typ == 1 ? BitConverter.ToInt16(t, q + 2) : (short)Math.Max(-32768, Math.Min(32767, BitConverter.ToSingle(t, q) * 32767));
                for (int i = 0; i < chce; i++) { b[z + 2 * i] = P(i * bl); b[z + 2 * i + 1] = kan == 1 ? b[z + 2 * i] : P(i * bl + bity / 8); } return chce * 2;
            }
            public void Dispose() => f.Dispose();
        }
        // MP3 i reszta: rozpakowuje je sam Windows (Media Foundation), po kawałku
        sealed class PlikWindows : IZrodlo
        {
            [DllImport("mfplat.dll")] static extern int MFStartup(uint w, uint f);
            [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out ITyp t);
            [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string u, IntPtr a, out ICzytnik r);
            [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface ITyp { void A1(); void A2(); void A3(); void A4(); [PreserveSig] int GetUINT32(ref Guid k, out int v); void A6(); void A7(); void A8(); void A9(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9(); void C1(); void C2(); void C3(); [PreserveSig] int SetGUID(ref Guid k, ref Guid v); }
            [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IProbka { void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9(); void C1(); void C2(); void C3(); void C4(); void C5(); void C6(); void C7(); void C8(); void C9(); void D1(); void D2(); void D3(); void E1(); void E2(); void E3(); void E4(); void E5(); void E6(); void E7(); void E8(); [PreserveSig] int ConvertToContiguousBuffer(out IBufor b); }
            [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IBufor { [PreserveSig] int Lock(out IntPtr p, out int naj, out int ile); [PreserveSig] int Unlock(); }
            [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface ICzytnik { void A1(); [PreserveSig] int SetStreamSelection(uint s, [MarshalAs(UnmanagedType.Bool)] bool t); void A3(); [PreserveSig] int GetCurrentMediaType(uint s, out ITyp t); [PreserveSig] int SetCurrentMediaType(uint s, IntPtr r, ITyp t); [PreserveSig] int SetCurrentPosition(ref Guid f, ref Miejsce p); [PreserveSig] int ReadSample(uint s, uint f, out uint akt, out uint fl, out long czas, out IProbka p); }
            [StructLayout(LayoutKind.Sequential)] struct Miejsce { internal short Vt, R1, R2, R3; internal long V; internal IntPtr Rez; }
            const uint Dzw = 0xFFFFFFFD; static bool start; ICzytnik r; readonly int kan; short[] zapas = new short[0]; int zp, zn; public int Hz { get; }
            static void Musi(int hr, string co) { if (hr < 0) throw new COMException(co, hr); }
            internal PlikWindows(string p)
            {
                if (!start) { Musi(MFStartup(0x20070, 0), "Media Foundation"); start = true; } Musi(MFCreateSourceReaderFromURL(p, IntPtr.Zero, out r), "otwarcie dźwięku");
                try
                {
                    Musi(r.SetStreamSelection(0xFFFFFFFE, false), "strumienie"); Musi(r.SetStreamSelection(Dzw, true), "brak dźwięku w pliku"); Musi(MFCreateMediaType(out var t), "typ"); Guid g(string s) => new Guid(s); Guid k1 = g("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), v1 = g("73647561-0000-0010-8000-00AA00389B71"), k2 = g("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), v2 = g("00000001-0000-0010-8000-00AA00389B71"), kk = g("37e48bf5-645e-4c5b-89de-ada9e29b696a"), kh = g("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), kb = g("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
                    t.SetGUID(ref k1, ref v1); t.SetGUID(ref k2, ref v2); Musi(r.SetCurrentMediaType(Dzw, IntPtr.Zero, t), "rozpakowanie dźwięku"); Musi(r.GetCurrentMediaType(Dzw, out var w), "typ dźwięku"); w.GetUINT32(ref kk, out kan); w.GetUINT32(ref kh, out int hz); w.GetUINT32(ref kb, out int bi); Hz = hz; if (bi != 16 || kan < 1 || hz < 8000) throw new InvalidDataException("dźwięk " + kan + " kan., " + hz + " Hz, " + bi + " bit");
                }
                catch { Dispose(); throw; }
            }
            public void Poczatek() { var g = Guid.Empty; var m = new Miejsce { Vt = 20 }; Musi(r.SetCurrentPosition(ref g, ref m), "przewinięcie"); zp = zn = 0; }
            public int Czytaj(short[] b, int od = 0)
            {
                int i = od; while (i + 1 < b.Length)
                {
                    if (zp >= zn) { if (!Nastepny()) break; continue; } int k = Math.Min((b.Length - i) / 2, (zn - zp) / kan); if (k == 0) { zp = zn; continue; } for (int j = 0; j < k; j++, i += 2, zp += kan) { b[i] = zapas[zp]; b[i + 1] = zapas[zp + (kan > 1 ? 1 : 0)]; }
                }
                return i - od;
            }
            bool Nastepny()
            {
                for (int proby = 0; proby < 200; proby++)
                {
                    Musi(r.ReadSample(Dzw, 0, out _, out uint fl, out _, out var p), "czytanie dźwięku"); if (p == null) { if ((fl & 2) != 0) return false; continue; }
                    try { Musi(p.ConvertToContiguousBuffer(out var b), "bufor"); try { Musi(b.Lock(out var a, out _, out int ile), "bufor"); try { zn = ile / 2; zp = 0; if (zapas.Length < zn) zapas = new short[zn]; Marshal.Copy(a, zapas, 0, zn); } finally { b.Unlock(); } } finally { Marshal.ReleaseComObject(b); } } finally { Marshal.ReleaseComObject(p); } if (zn > 0) return true;
                }
                return false;
            }
            public void Dispose() { if (r != null) { Marshal.ReleaseComObject(r); r = null; } }
        }
    }
}
