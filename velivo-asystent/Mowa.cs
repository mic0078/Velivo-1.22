using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NAudio.Wave;

namespace VelivoAsystent
{
    // 🎤 mikrofon i słuch Velivo Vox (własny, bez internetu i obcych silników). Stany: czeka (w tle tylko słowo „Velivo”),
    // słucha (polecenie po Spacji / kliknięciu / słowie „Velivo”), uczy (nagranie zdania do wzoru). Dźwięk nie jest nigdzie zapisywany - tylko jego cechy.
    static class Mowa
    {
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Asystent");
        internal enum Stan { Czeka, Slucha, Uczy }
        internal static Stan Teraz { get; private set; } = Stan.Czeka;
        internal static bool WTle;   // nasłuch słowa „Velivo” w tle (ustawienie)
        internal static event Action<string> Uslyszal;   // rozpoznane zdanie; puste = cisza
        internal static event Action<float[][]> NieZnam;   // głos był, ale tego zdania jeszcze nie zna
        internal static event Action Obudzony;   // wykryto „Velivo”
        internal static event Action<float[][]> Nagranie;   // nauka: jedno nagranie słowa (null = za krótkie / za długie)
        internal static event Action<string> Info;   // stan modelu i mikrofonu słowami
        internal static event Action Zmiana;

        static WaveInEvent mik; static readonly List<short> sluch = new List<short>();   // dźwięk polecenia (tylko w pamięci)
        static DateTime koniecSluchania, ostatniGlos, ciszaPoBudzeniu; static bool mowil;
        static readonly object blok = new object();

        internal static void Start()
        {
            Slowo.Wczytaj(); Sluch.Wczytaj(Jezyk.En);
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) WTle = (r?.GetValue("wtle") as string ?? "1") == "1"; } catch (Exception) { WTle = true; }
            Mikrofon(); Task.Run(new Action(UsunStareModele));
        }

        internal static void UstawWTle(bool on)
        {
            WTle = on;
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Asystent")) r.SetValue("wtle", on ? "1" : "0"); } catch (Exception) { }
            Mikrofon();
        }

        // modele z wersji 22.12 (Qwen, Whisper, Vosk) nie są używane - zwolnione miejsce na dysku
        static void UsunStareModele()
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var n in Directory.GetFiles(Folder, "polecenie-*.bin").Concat(Directory.GetFiles(Folder, "moje-*.bin")).Select(Path.GetFileName).Concat(new[] { "mysl-qwen2.5-3b-q4.gguf", "mysl-qwen2.5-3b-q4.gguf.part", "whisper-small-q8.bin", "whisper-small-q8.bin.part" }))
                try { var p = Path.Combine(Folder, n); if (File.Exists(p)) { File.Delete(p); Dziennik("usunięty stary model: " + n); } } catch (Exception ex) { Dziennik("stary model: " + ex.Message); }
            foreach (var n in new[] { "model-pl", "model-en", "model-pl.tmp", "model-en.tmp" })
                try { var p = Path.Combine(Folder, n); if (Directory.Exists(p)) { Directory.Delete(p, true); Dziennik("usunięty stary model: " + n); } } catch (Exception ex) { Dziennik("stary model: " + ex.Message); }
        }

        // mikrofon otwarty tylko, gdy potrzebny: nasłuch w tle (gdy są wzory słowa), słuchanie polecenia albo nauka
        // mikrofon nigdy nie jest zamykany z wątku, który odbiera z niego dźwięk, ani pod blokadą, której ten wątek potrzebuje
        // (tak nauka stawała po 2 nagraniach - zamknięcie czekało na wątek mikrofonu, a ten na blokadę); stary mikrofon zamyka wątek z puli
        static void Mikrofon()
        {
            WaveInEvent stary = null;
            lock (blok)
            {
                bool trzeba = Teraz != Stan.Czeka || mowi && WTle || (WTle && Slowo.Gotowe);
                if (trzeba && mik == null)
                {
                    WaveInEvent w = null;
                    try
                    {
                        w = new WaveInEvent { WaveFormat = new WaveFormat(Slowo.Hz, 16, 1), BufferMilliseconds = 50 };
                        w.DataAvailable += (s, e) => { if (ReferenceEquals(w, mik)) Dane(e.Buffer, e.BytesRecorded); };   // dane z zamykanego mikrofonu pomijane
                        w.RecordingStopped += (s, e) => { if (e.Exception != null) Info?.Invoke(Tr("Mikrofon przestał działać: ") + e.Exception.Message); };
                        mik = w; w.StartRecording(); Glosniki(true);
                    }
                    catch (Exception ex) { mik = null; stary = w; Info?.Invoke(Tr("Brak mikrofonu: ") + ex.Message + Tr(" – podłącz mikrofon i zezwól na niego w Ustawieniach Windows (Prywatność → Mikrofon).")); }
                }
                else if (!trzeba && mik != null) { stary = mik; mik = null; Glosniki(false); }
            }
            if (stary != null) Task.Run(() => { try { stary.StopRecording(); } catch (Exception) { } try { stary.Dispose(); } catch (Exception) { } });
        }

        internal static void Sluchaj()
        {
            lock (blok) { sluch.Clear(); koniecSluchania = DateTime.UtcNow.AddSeconds(7); mowil = false; ostatniGlos = DateTime.UtcNow; Teraz = Stan.Slucha; }
            Mikrofon(); Zmiana?.Invoke();
        }

        internal static void NowyJezyk() { Stop(); Sluch.Wczytaj(Jezyk.En); }

        internal static void Ucz() { lock (blok) { Teraz = Stan.Uczy; Seg.Clear(); wSeg = false; } Mikrofon(); Zmiana?.Invoke(); }

        internal static void Stop()
        {
            lock (blok) { Teraz = Stan.Czeka; sluch.Clear(); }
            Mikrofon(); Zmiana?.Invoke();
        }

        // 🔊 co komputer gra (głos Asystenta, film, telewizja) - sama głośność co 10 ms, do porównania z mikrofonem (Echo.cs)
        static readonly Echo echo = new Echo(); static WasapiLoopbackCapture petla; static DateTime petlaPo; static readonly System.Diagnostics.Stopwatch zegar = System.Diagnostics.Stopwatch.StartNew();
        static readonly Queue<(long t, double e, bool glosno)> czeka = new Queue<(long, double, bool)>(); static readonly bool[] czlowiek = new bool[512]; static bool mowi;
        internal static event Action Wtracono;   // odezwałeś się, gdy Asystent mówił
        internal static void Mowiacy(bool m) { if (m == mowi) return; mowi = m; echo.Od(); Mikrofon(); }

        static void Glosniki(bool wl)
        {
            try
            {
                if (!wl) { var p = petla; petla = null; if (p != null) Task.Run(() => { try { p.StopRecording(); p.Dispose(); } catch (Exception) { } }); return; }
                if (petla != null || DateTime.UtcNow < petlaPo) return; petlaPo = DateTime.UtcNow.AddSeconds(5);
                var w = new WasapiLoopbackCapture(); int kan = w.WaveFormat.Channels, ramka = w.WaveFormat.SampleRate / 100;
                w.DataAvailable += (s, e) =>
                {
                    int n = e.BytesRecorded / 4 / kan / ramka; long t = zegar.ElapsedMilliseconds / 10;
                    for (int r = 0; r < n; r++) { double en = 0; for (int k = 0; k < ramka; k++) { float x = BitConverter.ToSingle(e.Buffer, (r * ramka + k) * kan * 4); en += x * x; } echo.Gra(t - n + 1 + r, en / ramka); }
                };
                w.RecordingStopped += (s, e) => { if (ReferenceEquals(petla, w)) petla = null; };   // zmiana głośników - otwierane od nowa za chwilę
                if (w.WaveFormat.BitsPerSample != 32) { w.Dispose(); return; }
                petla = w; w.StartRecording();
            }
            catch (Exception ex) { petla = null; Dziennik("głośniki: " + ex.Message); }   // brak wyjścia dźwięku - nic nie gra, nie ma czego odejmować
        }

        // ramki mikrofonu porównane z głośnikami z opóźnieniem 0,15 s (Windows podaje to, co gra, w paczkach po 0,1 s)
        static void CzyjDzwiek(long teraz)
        {
            while (czeka.Count > 0 && czeka.Peek().t <= teraz - 15)
            {
                var r = czeka.Dequeue(); bool c = echo.Czlowiek(r.t, r.e); czlowiek[r.t % czlowiek.Length] = c;
                if (mowi && Teraz == Stan.Czeka && echo.Wtracil(c && r.glosno)) { Dziennik("wtrącenie: słyszę Cię - przestaję mówić"); Wtracono?.Invoke(); }
            }
        }

        // 🔊 odcinki z głosem: poziom ramki 10 ms względem szumu tła (śledzonego powoli); głos = 10 dB nad tłem
        static double tlo = -60; static long segT; static bool wSeg, segPoCiszy; static int cisza, ciszaPrzed;
        static readonly List<short> Seg = new List<short>(), Przed = new List<short>();

        static void Dane(byte[] b, int n)
        {
            var p = new short[n / 2]; Buffer.BlockCopy(b, 0, p, 0, p.Length * 2);
            Stan st; lock (blok) st = Teraz;
            if (petla == null) Glosniki(true);
            long t1 = zegar.ElapsedMilliseconds / 10 - p.Length / 160;
            if (st == Stan.Slucha) { czeka.Clear(); Polecenie(p); return; }
            for (int i = 0; i + 160 <= p.Length; i += 160)
            {
                double s = 0; for (int k = 0; k < 160; k++) s += p[i + k] * (double)p[i + k];
                double db = 10 * Math.Log10(s / 160 / (32768.0 * 32768) + 1e-12);
                bool glos = db > tlo + 10 && db > -55;
                czeka.Enqueue((t1 + i / 160 + 1, s / 160 / (32768.0 * 32768), glos)); segT = t1 + i / 160 + 1;
                tlo = db < tlo ? db : tlo + 0.01;   // tło: w dół od razu, w górę powoli (mowa go nie podnosi)
                var ramka = new short[160]; Array.Copy(p, i, ramka, 0, 160);
                if (glos)
                {
                    if (!wSeg) { wSeg = true; segPoCiszy = ciszaPrzed >= 50; Seg.Clear(); Seg.AddRange(Przed); }   // słowo po co najmniej 0,5 s ciszy - nie wycięte z ciągłej mowy (telewizor)
                    Seg.AddRange(ramka); cisza = 0; ciszaPrzed = 0;
                }
                else if (++ciszaPrzed > 0 && wSeg)
                {
                    Seg.AddRange(ramka);
                    if (++cisza >= (st == Stan.Uczy ? 60 : 30)) { wSeg = false; Odcinek(Seg.ToArray(), st); }   // 0,3 s ciszy = koniec słowa; w nauce 0,6 s - zdanie z krótką przerwą
                }
                Przed.AddRange(ramka); if (Przed.Count > 1600) Przed.RemoveRange(0, Przed.Count - 1600);   // 0,1 s przed głosem
                CzyjDzwiek(segT);
                if (wSeg && Seg.Count > Slowo.Hz * (st == Stan.Uczy ? 5 : 2)) { wSeg = false; if (st == Stan.Uczy) { Dziennik("nauka: dłużej niż 5 s – szum"); Nagranie?.Invoke(null); } }   // > 2 s to nie jedno słowo
            }
        }

        // wzór słowa uczy się dopiero, gdy po przebudzeniu padło zrozumiałe polecenie - przypadkowe obudzenie nie psuje wzoru
        static (float[][] c, double d)? doNauki;
        internal static bool SlowoBliskie => doNauki != null && doNauki.Value.d <= Slowo.Prog * 0.8;   // wyraźne „Velivo”, nie na granicy progu
        // obudzony i nic zrozumiałego po słowie = najpewniej pomyłka: zapamiętana, chyba że „Velivo” było wyraźne
        internal static void SlowoPomylka() { var x = doNauki; doNauki = null; if (x != null && x.Value.d > Slowo.Prog * 0.7) { Slowo.NieVelivo.Dodaj(x.Value.c); Dziennik("słowo: zapamiętane jako pomyłka"); } }
        internal static void SlowoPewne() { var x = doNauki; doNauki = null; if (x != null) Slowo.Velivo.Douczy(x.Value.c, x.Value.d); }

        static void Odcinek(short[] seg, Stan st)
        {
            double dl = seg.Length / (double)Slowo.Hz;
            if (st == Stan.Uczy)
            {
                lock (blok) { if (Teraz != Stan.Uczy) return; Teraz = Stan.Czeka; }   // jedno nagranie na jedno „Nagraj”
                Mikrofon();
                Dziennik("nauka: nagranie " + dl.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s" + (dl < 0.35 ? " – za krótkie" : ""));
                var czyste = Glos(seg); Nagranie?.Invoke(dl < 0.35 || czyste == null || Slowo.Ton(czyste) < 0.25 ? null : Slowo.Cechy(czyste));   // tak samo przycięte jak przy słuchaniu
                return;
            }
            if (dl < 0.35 || !Slowo.Gotowe || !segPoCiszy || mowi) return;
            int moje = 0, wsz = Math.Max(1, seg.Length / 160 - 30); for (long t = segT - 30 - wsz; t < segT - 30; t++) if (t >= 0 && czlowiek[t % czlowiek.Length]) moje++;
            bool zGlosnikow = moje < wsz * 0.4;
            Task.Run(() =>   // porównanie poza wątkiem mikrofonu
            {
                var c = Slowo.Cechy(seg); if (c == null) return;
                double d = Slowo.Odleglosc(c); bool budzi = d <= Slowo.Prog && DateTime.UtcNow > ciszaPoBudzeniu; double ton = budzi ? Slowo.Ton(seg) : 1; bool szum = ton < 0.4; budzi &= !szum;
                string nie = !budzi ? null : zGlosnikow ? "dźwięk z głośników" : Slowo.Velivo.InnyGlos(c) ?? (Slowo.NieVelivo.Najblizszy(c) < d * 0.95 ? "podobne do wcześniejszej pomyłki" : null); if (nie != null) budzi = false;
                if (budzi) { ciszaPoBudzeniu = DateTime.UtcNow.AddSeconds(10); doNauki = (c, d); }   // po przebudzeniu 10 s bez kolejnego (echo, powtórzone słowo); pewne trafienie douczy wzór
                Dziennik("słowo: " + dl.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s, odległość " + (d > 1e6 ? "–" : d.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)) + " / próg " + Slowo.Prog.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + (budzi ? " → BUDZI" : ""));
                if (nie != null) Dziennik("słowo: pominięte – " + nie);
                if (szum) Dziennik("słowo: pominięte – szmer, nie głos (ton " + ton.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
                if (budzi) Obudzony?.Invoke();
            });
        }

        // polecenie kończy 1 s ciszy po mowie albo 7 s; potem Vox porównuje je z Twoimi zdaniami (kilka milisekund, bez internetu)
        static void Polecenie(short[] p)
        {
            short[] gl;
            lock (blok)
            {
                if (Teraz != Stan.Slucha) return;
                if (sluch.Count < Slowo.Hz * 8) sluch.AddRange(p);
                double s = 0; foreach (var v in p) s += v * (double)v;
                if (10 * Math.Log10(s / Math.Max(1, p.Length) / (32768.0 * 32768) + 1e-12) > tlo + 10) { mowil = true; ostatniGlos = DateTime.UtcNow; }
                if (DateTime.UtcNow <= koniecSluchania && !(mowil && (DateTime.UtcNow - ostatniGlos).TotalSeconds > 1)) return;
                Teraz = Stan.Czeka; gl = Glos(sluch.ToArray()); sluch.Clear();
            }
            Mikrofon(); Zmiana?.Invoke();
            Task.Run(() =>
            {
                try
                {
                    var c = gl == null || Slowo.Ton(gl) < 0.25 ? null : Slowo.Cechy(gl); if (c == null) { Dziennik("słucham: cisza"); Uslyszal?.Invoke(""); return; }
                    var sw = System.Diagnostics.Stopwatch.StartNew(); var z = Sluch.Rozpoznaj(c, out double d, out var drugi); var inv = System.Globalization.CultureInfo.InvariantCulture;
                    Dziennik("słucham: " + (z != null ? "„" + z.Tekst + "”" : "nie znam") + ", " + (gl.Length / (double)Slowo.Hz).ToString("0.0", inv) + " s, odległość " + (d > 1e6 ? "–" : d.ToString("0.00", inv)) + " / " + Sluch.Prog.ToString("0.00", inv) + (drugi != null ? ", drugie: „" + drugi.Tekst + "”" : "") + ", " + sw.ElapsedMilliseconds + " ms");
                    if (z == null) { Nauka.Nieznane(d); NieZnam?.Invoke(c); return; }
                    if (z.Tekst != "źle" && z.Tekst != "wrong") Nauka.Uslyszane(z, c, d); Uslyszal?.Invoke(z.Tekst);
                }
                catch (Exception ex) { Dziennik("słucham: " + ex.Message); }
            });
        }

        // sam głos z nagrania polecenia: od pierwszej do ostatniej ramki 10 ms ponad tłem (z zapasem 0,1 s / 0,2 s); null = cisza
        static short[] Glos(short[] p)
        {
            int pierwsza = -1, ostatnia = -1;
            for (int i = 0; i + 160 <= p.Length; i += 160)
            {
                double s = 0; for (int k = 0; k < 160; k++) s += p[i + k] * (double)p[i + k];
                if (10 * Math.Log10(s / 160 / (32768.0 * 32768) + 1e-12) > tlo + 10) { if (pierwsza < 0) pierwsza = i; ostatnia = i + 160; }
            }
            if (pierwsza < 0 || ostatnia - pierwsza < Slowo.Hz * 0.25) return null;
            int a = Math.Max(0, pierwsza - 1600), z = Math.Min(p.Length, ostatnia + 3200);
            var w = new short[z - a]; Array.Copy(p, a, w, 0, w.Length); return w;
        }

        static string Tr(string s) => Jezyk.T(s);

        // 📓 dziennik.log w folderze Asystenta (do 200 KB): odległości słowa od wzoru - żeby przy „nie reaguje” wiedzieć, czy słyszy i jak blisko jest
        internal static void Dziennik(string t)
        {
            try
            {
                var f = Path.Combine(Folder, "dziennik.log"); Directory.CreateDirectory(Folder);
                if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }
}
