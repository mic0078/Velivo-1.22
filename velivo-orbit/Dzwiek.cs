using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // 🛸 dźwięki kręgów: nasze (science fiction, w programie) albo plik użytkownika (Orbit\dzwieki\<zdarzenie>.wav, już przeliczony na 44,1 kHz / 16 bit / stereo).
    // Nakładają się i wybrzmiewają do końca; brak karty dźwiękowej niczego nie zatrzymuje. Wołane tylko z wątku okna, granie w tle.
    static class Dzwiek
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)] internal struct Format { internal short Typ, Kanaly; internal int Hz, Bajty; internal short Blok, Bity, Cb; }
        [StructLayout(LayoutKind.Sequential)] internal struct Naglowek { internal IntPtr Dane; internal int Dlugosc, Nagrane; internal IntPtr Uz; internal int Flagi, Petle; internal IntPtr Nast, Rez; }
        [DllImport("winmm.dll")] internal static extern int waveOutOpen(out IntPtr h, int nr, ref Format f, IntPtr cb, IntPtr inst, int fl);
        [DllImport("winmm.dll")] internal static extern int waveOutPrepareHeader(IntPtr h, IntPtr n, int cb);
        [DllImport("winmm.dll")] internal static extern int waveOutWrite(IntPtr h, IntPtr n, int cb);
        [DllImport("winmm.dll")] internal static extern int waveOutUnprepareHeader(IntPtr h, IntPtr n, int cb);
        [DllImport("winmm.dll")] internal static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] internal static extern int waveOutClose(IntPtr h);

        // zdarzenie, nazwa dla użytkownika, ile odmian ma nasz dźwięk (miejsca i przewijanie mają różne wysokości)
        internal static readonly (string Id, string Nazwa, int Odmian)[] Zdarzenia = { ("start", "Start Orbita", 1), ("miejsce", "Wejście na planetę", 9), ("powrot", "Powrót", 1), ("program", "Otwieranie", 1), ("zamkniecie", "Zamykanie", 1), ("menu", "Wybór", 1), ("odlozenie", "Przekładanie", 1), ("wiecej", "Pokaż więcej", 5) };
        internal const int NajdluzejS = 10; const int Hz = 44100;
        internal static int Glosnosc = 2;   // 0 wyłączone, 1 cicho, 2 średnio, 3 głośno
        internal static string Folder = Path.Combine(Dziennik.Folder, "dzwieki");
        // przesunięcie naszych dźwięków w półtonach, żeby zgadzały się z podkładem, który właśnie gra; własne dźwięki użytkownika zostają, jakie są
        static double _przes; internal static double Ton { get => Volatile.Read(ref _przes); set => Volatile.Write(ref _przes, value); }
        static readonly Dictionary<(short[], int), short[]> _ton = new Dictionary<(short[], int), short[]>();
        internal static short[] WTonie(short[] d, double ton)
        {
            int kl = (int)Math.Round(ton * 100); if (kl == 0) return d; lock (_ton) { if (_ton.TryGetValue((d, kl), out var g)) return g; if (_ton.Count >= 48) _ton.Clear(); }
            // krzywa przez cztery sąsiednie próbki: przy tak małej zmianie i miękkich dźwiękach wystarcza, a pierwsze kliknięcie nie czeka
            double kr = Math.Pow(2, ton / 12.0); int n = d.Length / 2, m = (int)((n - 1) / kr); var w = new short[m * 2];
            for (int i = 0; i < m; i++)
            {
                double s = i * kr; int p = (int)s; double t = s - p; int a = Math.Max(0, p - 1) * 2, b = p * 2, c = Math.Min(n - 1, p + 1) * 2, e = Math.Min(n - 1, p + 2) * 2;
                for (int k = 0; k < 2; k++) { double x0 = d[a + k], x1 = d[b + k], x2 = d[c + k], x3 = d[e + k], v = x1 + 0.5 * t * (x2 - x0 + t * (2 * x0 - 5 * x1 + 4 * x2 - x3 + t * (3 * (x1 - x2) + x3 - x0))); w[2 * i + k] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(v))); }
            }
            lock (_ton) return _ton[(d, kl)] = w;
        }
        static int graja; static readonly Dictionary<string, short[]> _p = new Dictionary<string, short[]>();

        static string Plik(string z) => Path.Combine(Folder, z + ".wav");
        internal static bool Wlasny(string z) => File.Exists(Plik(z));

        static short[] Dane(string z, int odmiana)
        {
            bool wl = Wlasny(z); int ile = Array.Find(Zdarzenia, x => x.Id == z).Odmian; string k = wl ? "*" + z : z + (ile > 1 ? (odmiana % ile).ToString() : "");
            if (!_p.TryGetValue(k, out var d)) _p[k] = d = wl ? Wczytaj(File.ReadAllBytes(Plik(z))) : Nasz(k); return d;
        }
        // widmo do powitania: 30 klatek na sekundę, pasma co stały stosunek 45 Hz - 9 kHz, wartości 0-1 (Goertzel - tylko te pasma, bez pełnej transformaty)
        internal static double[][] Widmo(string z, int pasm, int klatek)
        {
            var w = new double[klatek][]; for (int i = 0; i < klatek; i++) w[i] = new double[pasm]; short[] d; try { d = Dane(z, 0); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { Dziennik.Blad(ex, "widmo " + z); return w; }
            const int N = 1024; int n = d.Length / 4; double naj = 1e-9; var x = new double[N]; var ok = new double[N]; for (int i = 0; i < N; i++) ok[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N);
            for (int k = 0; k < klatek; k++)
            {
                int s = k * Hz / 60 - N / 2; for (int i = 0; i < N; i++) { int j = s + i; x[i] = j < 0 || j >= n ? 0 : (d[4 * j] + d[4 * j + 1] + d[4 * j + 2] + d[4 * j + 3]) / 131072.0 * ok[i]; }   // co druga próbka (22 kHz) wystarcza do 9 kHz
                for (int p = 0; p < pasm; p++) { double f = 45 * Math.Pow(200, (p + 0.5) / pasm), q = 2 * Math.Cos(2 * Math.PI * f / (Hz / 2.0)), a = 0, b = 0; for (int i = 0; i < N; i++) { double c = x[i] + q * a - b; b = a; a = c; } w[k][p] = Math.Log(1 + 6 * Math.Sqrt(Math.Max(0, a * a + b * b - q * a * b))); naj = Math.Max(naj, w[k][p]); }
            }
            foreach (var k in w) for (int p = 0; p < pasm; p++) k[p] /= naj; return w;
        }
        // odmiana - wysokość naszego dźwięku; posluchaj = zagraj także przy wyłączonych
        internal static void Graj(string z, int odmiana = 0, bool posluchaj = false) { Nr++; Zagraj(z, () => Dane(z, odmiana), Wlasny(z) ? 0 : Ton, posluchaj); }

        // 🖱 kliknięcie (właściciel 2026-12-28: „delikatne, nowoczesne, ale miękkie i subtelne”, „dodaj wszystkie”): osiem do wyboru, prawe trochę niższe od lewego. Gra tylko w oknach Orbita i tylko wtedy, gdy kliknięcie nie wywołało innego dźwięku
        internal static readonly string[] Kliki = { "Bez dźwięku", "Aksamit", "Kropla", "Szkło", "Drewno", "Bańka", "Pył", "Orbita", "Przełącznik" }; internal const string KlikLewy = "klik-lewy", KlikPrawy = "klik-prawy";
        internal static int Nr { get; private set; }   // ile razy coś zagrało
        // nasz = w testerze zawsze dźwięk z Orbita, także gdy użytkownik ma wgrany swój
        internal static void Klik(bool prawy, int ktory, bool posluchaj = false, bool nasz = false) { var z = prawy ? KlikPrawy : KlikLewy; bool wl = !nasz && Wlasny(z); if (!wl && (ktory < 1 || ktory >= Kliki.Length)) return; Nr++; Zagraj(z, () => { var k = wl ? "*" + z : "klik" + ktory + (prawy ? "p" : "l"); if (!_p.TryGetValue(k, out var d)) _p[k] = d = wl ? Wczytaj(File.ReadAllBytes(Plik(z))) : Nasz(k); return d; }, 0, posluchaj); }
        static void Zagraj(string z, Func<short[]> dane, double ton, bool posluchaj)
        {
            int g = Glosnosc == 0 && posluchaj ? 2 : Glosnosc; if (g == 0) return; short[] d;
            try { d = dane(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { Dziennik.Blad(ex, "dźwięk " + z); return; }
            if (Interlocked.Increment(ref graja) > 8) { Interlocked.Decrement(ref graja); return; }
            double w = g == 1 ? 0.5 : g == 2 ? 1 : 2;
            new Thread(() => { try { Odtworz(WTonie(d, ton), w); } catch (Exception ex) { Dziennik.Blad(ex, "dźwięk"); } finally { Interlocked.Decrement(ref graja); } }) { IsBackground = true, Name = "Velivo-dzwiek" }.Start();
        }
        static short[] Nasz(string k) { using (var s = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/VelivoOrbit;component/dzwieki/" + k + ".wav")).Stream) using (var m = new MemoryStream()) { s.CopyTo(m); return Wczytaj(m.ToArray()); } }

        static void Odtworz(short[] w, double glosno)
        {
            var g = new short[w.Length]; for (int i = 0; i < w.Length; i++) g[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(w[i] * glosno)));
            var f = new Format { Typ = 1, Kanaly = 2, Hz = Hz, Bity = 16, Blok = 4, Bajty = Hz * 4 }; if (waveOutOpen(out var h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return;
            int ile = g.Length * 2, cb = Marshal.SizeOf(typeof(Naglowek)); var dane = Marshal.AllocHGlobal(ile); var n = Marshal.AllocHGlobal(cb);
            try
            {
                Marshal.Copy(g, 0, dane, g.Length); Marshal.StructureToPtr(new Naglowek { Dane = dane, Dlugosc = ile }, n, false); int co = Marshal.OffsetOf(typeof(Naglowek), "Flagi").ToInt32(), razy = g.Length / 2 * 20 / Hz + 20;
                // 1 = wybrzmiał; najwyżej długość dźwięku i sekunda
                if (waveOutPrepareHeader(h, n, cb) == 0 && waveOutWrite(h, n, cb) == 0) for (int i = 0; i < razy && (Marshal.ReadInt32(n, co) & 1) == 0; i++) Thread.Sleep(50);
            }
            finally { waveOutReset(h); waveOutUnprepareHeader(h, n, cb); waveOutClose(h); Marshal.FreeHGlobal(n); Marshal.FreeHGlobal(dane); }
        }

        // ---------- dźwięk użytkownika ----------
        // przelicza i zapisuje kopię (oryginał nietknięty); zwraca true, gdy plik był dłuższy i został skrócony. InvalidDataException = to nie jest WAV, który umiem przeczytać
        internal static bool Wgraj(string z, string plik)
        {
            using (var s = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (s.Length > 200L << 20) throw new InvalidDataException("plik ponad 200 MB"); var b = new byte[s.Length]; int j = 0, r; while (j < b.Length && (r = s.Read(b, j, b.Length - j)) > 0) j += r;
                var d = Przelicz(b, out bool skrocony); Directory.CreateDirectory(Folder); var t = Plik(z) + ".tmp";
                using (var w = new BinaryWriter(File.Create(t))) { int ile = d.Length * 2; w.Write(0x46464952); w.Write(36 + ile); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Hz); w.Write(Hz * 4); w.Write((short)4); w.Write((short)16); w.Write(0x61746164); w.Write(ile); var o = new byte[ile]; Buffer.BlockCopy(d, 0, o, 0, ile); w.Write(o); }
                File.Copy(t, Plik(z), true); File.Delete(t); return skrocony;
            }
        }
        internal static void Zapomnij(string z) => _p.Remove("*" + z);
        internal static void Przywroc(string z) { File.Delete(Plik(z)); Zapomnij(z); }

        // blok „fmt ” i „data” pliku WAV
        static void Bloki(byte[] b, out int typ, out int kan, out int hz, out int bity, out int od, out int ile)
        {
            typ = kan = hz = bity = od = ile = 0; if (b.Length < 44 || BitConverter.ToInt32(b, 0) != 0x46464952 || BitConverter.ToInt32(b, 8) != 0x45564157) throw new InvalidDataException("to nie jest WAV");
            for (long p = 12; p + 8 <= b.Length;)
            {
                int id = BitConverter.ToInt32(b, (int)p); long n = BitConverter.ToUInt32(b, (int)p + 4); int q = (int)p + 8;
                if (id == 0x20746D66 && n >= 16 && q + 16 <= b.Length) { typ = BitConverter.ToUInt16(b, q); kan = BitConverter.ToUInt16(b, q + 2); hz = BitConverter.ToInt32(b, q + 4); bity = BitConverter.ToUInt16(b, q + 14); if (typ == 0xFFFE && n >= 26 && q + 26 <= b.Length) typ = BitConverter.ToUInt16(b, q + 24); }
                if (id == 0x61746164) { od = q; ile = (int)Math.Min(n, b.Length - q); if (typ != 0) break; }
                p = q + n + (n & 1);
            }
            bool zna = typ == 1 && (bity == 8 || bity == 16 || bity == 24 || bity == 32) || typ == 3 && (bity == 32 || bity == 64);
            if (!zna || kan < 1 || kan > 32 || hz < 4000 || hz > 768000 || ile < kan * bity / 8) throw new InvalidDataException("WAV typ " + typ + ", kanały " + kan + ", Hz " + hz + ", bity " + bity + ", bajty " + ile);
        }
        static short[] Wczytaj(byte[] b) { Bloki(b, out int t, out int k, out int hz, out int bi, out int od, out int ile); if (t != 1 || k != 2 || hz != Hz || bi != 16) throw new InvalidDataException("nieprzeliczony"); var d = new short[ile / 4 * 2]; Buffer.BlockCopy(b, od, d, 0, d.Length * 2); return d; }

        // dowolny WAV -> 44,1 kHz / 16 bit / stereo; szczyt najwyżej -12 dBFS (nigdy nie podgłaśnia), żeby własny dźwięk nie krzyczał przy naszych
        internal static short[] Przelicz(byte[] b, out bool skrocony)
        {
            Bloki(b, out int typ, out int kan, out int hz, out int bity, out int od, out int ile); int B = bity / 8, n = ile / (B * kan), naj = NajdluzejS * hz; skrocony = n > naj; if (skrocony) n = naj;
            var we = new[] { new double[n], new double[n] };
            for (int c = 0; c < 2; c++) for (int i = 0; i < n; i++)
                {
                    int p = od + (i * kan + Math.Min(c, kan - 1)) * B; double v = typ == 3 ? B == 4 ? BitConverter.ToSingle(b, p) : BitConverter.ToDouble(b, p) : B == 1 ? (b[p] - 128) / 128.0 : B == 2 ? BitConverter.ToInt16(b, p) / 32768.0 : B == 3 ? ((b[p] | b[p + 1] << 8 | (sbyte)b[p + 2] << 16) / 8388608.0) : BitConverter.ToInt32(b, p) / 2147483648.0;
                    we[c][i] = double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
                }
            int m = (int)((long)n * Hz / hz); var wy = hz == Hz ? we : new[] { Probkuj(we[0], hz, m), Probkuj(we[1], hz, m) }; double sz = 0; foreach (var k in wy) foreach (var v in k) sz = Math.Max(sz, Math.Abs(v));
            double w = sz > 0.2512 ? 0.2512 / sz : 1; int gas = skrocony ? Math.Min(m, Hz / 4) : 0; var d = new short[m * 2];
            for (int i = 0; i < m; i++) { double g = i >= m - gas ? (m - 1 - i) / (double)gas : 1; d[2 * i] = (short)Math.Round(wy[0][i] * w * g * 32767); d[2 * i + 1] = (short)Math.Round(wy[1][i] * w * g * 32767); }
            return d;
        }
        // zmiana częstotliwości: okienkowany sinc (Blackman), przy zmniejszaniu z odcięciem poniżej nowej granicy
        static double[] Probkuj(double[] x, int hz, int m)
        {
            // jądro policzone raz, gęsto (256 punktów na próbkę), potem tylko odczyt z interpolacją
            const int G = 256; double kr = hz / (double)Hz, fc = Math.Min(1, 1 / kr) * 0.97; int pol = (int)Math.Ceiling(24 / fc); var y = new double[m]; var ja = new double[pol * G + 2];
            for (int i = 0; i < pol * G; i++) { double t = i / (double)G, u = Math.PI * t * fc, o = t / pol; ja[i] = (i == 0 ? 1 : Math.Sin(u) / u) * (0.42 + 0.5 * Math.Cos(Math.PI * o) + 0.08 * Math.Cos(2 * Math.PI * o)) * fc; }
            for (int i = 0; i < m; i++)
            {
                double s = i * kr, a = 0; int c = (int)s, od = Math.Max(0, c - pol + 1), k = Math.Min(x.Length - 1, c + pol);
                for (int j = od; j <= k; j++) { double t = Math.Abs(s - j) * G; int q = (int)t; if (q > pol * G) continue; a += x[j] * (ja[q] + (ja[q + 1] - ja[q]) * (t - q)); }
                y[i] = a;
            }
            return y;
        }
    }
}
