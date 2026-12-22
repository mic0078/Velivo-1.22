using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NAudio.Wave;
using Vosk;

namespace VelivoAsystent
{
    // 🎤 mikrofon i rozpoznawanie mowy na komputerze (Vosk, bez chmury). Stany: czeka (w tle tylko wykrywanie słowa „Velivo”),
    // słucha (polecenie po Spacji / kliknięciu / słowie „Velivo”, do 7 s), uczy (nagranie słowa do wzoru). Model pobierany raz (PL ~50 MB, EN ~40 MB).
    static class Mowa
    {
        internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Asystent");
        internal enum Stan { Czeka, Slucha, Uczy }
        internal static Stan Teraz { get; private set; } = Stan.Czeka;
        internal static bool WTle;   // nasłuch słowa „Velivo” w tle (ustawienie)
        internal static event Action<string, string> Uslyszal;   // polecenie (słowa poleceń) i pełny tekst (tytuł filmu, nazwa kanału); puste = nic nie zrozumiał
        internal static event Action Zaczyna;   // otwarte słuchanie polecenia - pora na dyktowanie Windows
        internal static Func<bool, Task<string>> Dyktowanie;   // tekst z dyktowania Windows (parametr: czy był głos)
        internal static event Action<string> Czesciowo;   // to, co słyszy w trakcie
        internal static event Action Obudzony;   // wykryto „Velivo”
        internal static event Action<float[][]> Nagranie;   // nauka: jedno nagranie słowa (null = za krótkie / za długie)
        internal static event Action<string> Info;   // stan modelu i mikrofonu słowami
        internal static event Action Zmiana;
        internal static float[][] OstatnieCechy;   // nagranie ostatniego polecenia - moje polecenia (nauka i rozpoznanie głosem)

        static WaveInEvent mik; static Model model; static VoskRecognizer rec, recPelny; static bool modelLaduje; static string zebrane = "", zebranePelne = ""; static readonly List<short> sluch = new List<short>();   // dźwięk polecenia - do porównania z Twoimi nagraniami
        static DateTime koniecSluchania, ostatniGlos, ciszaPoBudzeniu; static bool mowil;
        static readonly object blok = new object();

        static string Url => Jezyk.En ? "https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip" : "https://alphacephei.com/vosk/models/vosk-model-small-pl-0.22.zip";
        static string FolderModelu => Path.Combine(Folder, Jezyk.En ? "model-en" : "model-pl");
        internal static bool ModelJest => model != null;

        // słowa poleceń - model szuka tylko ich (lepsza trafność niż pełna mowa); nieznane słowa model pomija
        static readonly string[] SlowaPl = "kanał przeglądarkę przeglądarka przeglądarki pulpit folder dokumenty pobrane zdjęcia panel sterowania aplikację uruchom pliki eksplorator kalkulator notatnik telewizja telewizję tv tvn tvp polsat puść jeden dwa trzy cztery pięć sześć pierwszy drugi trzeci czwarty piąty szósty poczta pocztę maila mail internet strona cukier cukru glukoza glukozy film filmy filmów kino muzyka muzykę rozmowy komunikator czytaj przeczytaj ekran narrator starszy nowszy pokaż ostatni list do wideo pauza pauzę dalej następny poprzedni głośniej ciszej ścisz głos głośność zatrzymaj co leci która godzina jaki dzień data dzisiaj powtórz wolniej szybciej teraz lupa lupę przypomnienia zadzwoń pomoc pomocy ustawienia włącz otwórz wyłącz zamknij komputer stop tak nie jaki jaką mam konto skrzynka inne polski angielski".Split(' ');
        static readonly string[] SlowaEn = "desktop folder documents downloads pictures control panel app launch files explorer older newer show last call video to pause resume continue next previous louder quieter volume mute what's on time date today repeat slower faster narrator channel tv play one two three four five six first second third fourth fifth sixth mail email internet browser sugar glucose movie movies film music chats messenger read screen magnifier reminders call help settings open turn off shut down computer stop yes no what is my account inbox other polish english".Split(' ');

        internal static void Start()
        {
            Slowo.Wczytaj();
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) WTle = (r?.GetValue("wtle") as string ?? "1") == "1"; } catch (Exception) { WTle = true; }
            Task.Run(async () => { UsunStareModele(); await Laduj(); });
        }

        internal static void UstawWTle(bool on)
        {
            WTle = on;
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Asystent")) r.SetValue("wtle", on ? "1" : "0"); } catch (Exception) { }
            Mikrofon();
        }

        // model: z dysku, a gdy go nie ma - raz pobrany (komunikat z postępem w oknie); błąd mówi słowami, co zrobić
        static async Task Laduj()
        {
            if (modelLaduje) return; modelLaduje = true;
            try
            {
                Vosk.Vosk.SetLogLevel(-1);
                var dir = FolderModelu;
                if (!Directory.Exists(Path.Combine(dir, "am")))
                {
                    Info?.Invoke(Tr("Pobieram model mowy (raz, ok. 50 MB)…"));
                    Directory.CreateDirectory(Folder);
                    var zip = Path.Combine(Folder, "model.zip.part");
                    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                    using (var h = new HttpClient { Timeout = TimeSpan.FromMinutes(20) })
                    using (var odp = await h.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        odp.EnsureSuccessStatusCode();
                        long cal = odp.Content.Headers.ContentLength ?? 0, ile = 0; int ostP = -1;
                        using (var z = await odp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var f = File.Create(zip))
                        {
                            var buf = new byte[81920]; int n;
                            while ((n = await z.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                            {
                                f.Write(buf, 0, n); ile += n;
                                int p = cal > 0 ? (int)(ile * 100 / cal) : -1;
                                if (p != ostP && p % 5 == 0) { ostP = p; Info?.Invoke(Tr("Pobieram model mowy: ") + p + " %"); }
                            }
                        }
                    }
                    var tmp = dir + ".tmp";
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    System.IO.Compression.ZipFile.ExtractToDirectory(zip, tmp);
                    File.Delete(zip);
                    var wew = Directory.GetDirectories(tmp);   // w archiwum jeden folder z modelem
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    Directory.Move(wew.Length == 1 ? wew[0] : tmp, dir);
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                }
                Info?.Invoke(Tr("Wczytuję model mowy…"));
                var m = new Model(dir);
                lock (blok) model = m;
                Info?.Invoke(null);
                Mikrofon();
            }
            catch (Exception ex) { Info?.Invoke(Tr("Model mowy niedostępny: ") + ex.Message + Tr(" – sprawdź internet i uruchom Asystenta ponownie.")); }
            finally { modelLaduje = false; }
        }

        // modele z wersji 22.12 (Qwen 2 GB, Whisper 260 MB) nie są używane - zwolnione miejsce na dysku
        static void UsunStareModele()
        {
            foreach (var n in new[] { "mysl-qwen2.5-3b-q4.gguf", "mysl-qwen2.5-3b-q4.gguf.part", "whisper-small-q8.bin", "whisper-small-q8.bin.part" })
                try { var p = Path.Combine(Folder, n); if (File.Exists(p)) { File.Delete(p); Dziennik("usunięty stary model: " + n); } } catch (Exception ex) { Dziennik("stary model: " + ex.Message); }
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
            if (model == null) { Info?.Invoke(modelLaduje ? Tr("Chwila – model mowy jeszcze się wczytuje.") : Tr("Model mowy niedostępny – uruchom Asystenta ponownie.")); return; }
            lock (blok)
            {
                rec?.Dispose(); recPelny?.Dispose(); zebrane = ""; zebranePelne = ""; sluch.Clear();
                recPelny = new VoskRecognizer(model, Slowo.Hz);   // pełny słownik - tytuły i nazwy kanałów spoza słów poleceń
                rec = new VoskRecognizer(model, Slowo.Hz, "[\"" + string.Join("\", \"", Jezyk.En ? SlowaEn : SlowaPl) + "\", \"[unk]\"]");   // każde słowo osobno - dowolna kolejność
                koniecCiszy = 1.2; koniecSluchania = DateTime.UtcNow.AddSeconds(7); mowil = false; ostatniGlos = DateTime.UtcNow;
                Teraz = Stan.Slucha;
            }
            Mikrofon(); Zmiana?.Invoke(); Zaczyna?.Invoke();
        }

        static double koniecCiszy = 1.2;   // tyle ciszy kończy polecenie; przy dyktowaniu dłużej - krótka przerwa w zdaniu go nie urywa
        // Windows dopisał słowo - mowa trwa, nawet gdy głos jest cichy (z kanapy)
        internal static void Slyszy() { lock (blok) { mowil = true; ostatniGlos = DateTime.UtcNow; if (koniecSluchania < DateTime.UtcNow.AddSeconds(3)) koniecSluchania = DateTime.UtcNow.AddSeconds(3); } }

        // Windows potrzebuje sekundy na włączenie dyktowania - czas na polecenie liczony od sygnału, nie od „Velivo”
        internal static void OdNowa() { lock (blok) { if (Teraz != Stan.Slucha) return; koniecCiszy = 1.8; koniecSluchania = DateTime.UtcNow.AddSeconds(8); mowil = false; ostatniGlos = DateTime.UtcNow; } }

        internal static void NowyJezyk()
        {
            Stop();
            lock (blok) { model?.Dispose(); model = null; }
            Task.Run(Laduj);
        }

        internal static void Ucz() { lock (blok) { Teraz = Stan.Uczy; Seg.Clear(); wSeg = false; } Mikrofon(); Zmiana?.Invoke(); }

        internal static void Stop()
        {
            lock (blok) { Teraz = Stan.Czeka; rec?.Dispose(); rec = null; recPelny?.Dispose(); recPelny = null; }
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
            if (st == Stan.Slucha) { czeka.Clear(); Polecenie(b, n, p); return; }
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
                    if (++cisza >= 30) { wSeg = false; Odcinek(Seg.ToArray(), st); }   // 0,3 s ciszy = koniec słowa
                }
                Przed.AddRange(ramka); if (Przed.Count > 1600) Przed.RemoveRange(0, Przed.Count - 1600);   // 0,1 s przed głosem
                CzyjDzwiek(segT);
                if (wSeg && Seg.Count > Slowo.Hz * 2) { wSeg = false; if (st == Stan.Uczy) { Dziennik("nauka: dłużej niż 2 s – szum albo kilka słów"); Nagranie?.Invoke(null); } }   // > 2 s to nie jedno słowo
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
                Nagranie?.Invoke(dl < 0.35 ? null : Slowo.Cechy(seg));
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

        // polecenie kończy dopiero 1,2 s ciszy po mowie albo 7 s - „film” i tytuł po nim to jedno polecenie (wcześniej koniec po pierwszym słowie)
        static void Polecenie(byte[] b, int n, short[] p)
        {
            string tekst = null, pelny = null; bool koniec = false; short[] gl = null;
            lock (blok)
            {
                if (rec == null) return;
                if (sluch.Count < Slowo.Hz * 8) sluch.AddRange(p);
                double s = 0; foreach (var v in p) s += v * (double)v;
                if (10 * Math.Log10(s / Math.Max(1, p.Length) / (32768.0 * 32768) + 1e-12) > tlo + 10) { mowil = true; ostatniGlos = DateTime.UtcNow; }
                if (rec.AcceptWaveform(b, n)) zebrane = (zebrane + " " + Tekst(rec.Result())).Trim();
                if (recPelny.AcceptWaveform(b, n)) zebranePelne = (zebranePelne + " " + Tekst(recPelny.Result())).Trim();
                else { var cz = (zebranePelne + " " + Tekst(recPelny.PartialResult(), "partial")).Trim(); if (cz.Length > 0) Czesciowo?.Invoke(cz); }
                if (DateTime.UtcNow > koniecSluchania || (mowil && (DateTime.UtcNow - ostatniGlos).TotalSeconds > koniecCiszy))
                {
                    tekst = (zebrane + " " + Tekst(rec.FinalResult())).Trim(); pelny = (zebranePelne + " " + Tekst(recPelny.FinalResult())).Trim(); koniec = true;
                    rec.Dispose(); rec = null; recPelny.Dispose(); recPelny = null; Teraz = Stan.Czeka;
                    gl = Glos(sluch.ToArray()); sluch.Clear();
                    OstatnieCechy = null;
                    if (gl == null || pelny.Length == 0 && Slowo.Ton(gl) < 0.2) { Dziennik("polecenie: cisza"); gl = null; tekst = pelny = ""; }   // cisza albo szmer
                    if (gl != null && Slowo.Cechy(gl) is float[][] c)   // 🎙 najpierw Twoje nagrania poleceń (każda wymowa), potem model mowy
                    {
                        OstatnieCechy = c;
                        var k = Slowo.Rozpoznaj(c, out double d);
                        Dziennik("polecenie: " + (k ?? "–") + (k != null ? " (" + d.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " progu)" : "") + ", model mowy: „" + tekst + "”");
                        if (k != null) { var w = Slowo.Polecenia[k]; w.Douczy(c, d * w.Prog); tekst = Array.Find(Slowo.Lista, x => x.Klucz == k).Tekst; }
                    }
                }
            }
            if (!koniec) return;
            Mikrofon(); Zmiana?.Invoke();
            if (Dyktowanie == null) { Uslyszal?.Invoke(tekst, pelny); return; }
            // dyktowanie Windows: całe zdanie - ma pierwszeństwo; puste (bez zgody, bez internetu) = to, co usłyszał model na komputerze
            Task.Run(async () =>
            {
                string w = null; try { w = await Dyktowanie(gl != null).ConfigureAwait(false); } catch (Exception ex) { Dziennik("dyktowanie: " + ex.Message); }
                if (!string.IsNullOrWhiteSpace(w)) tekst = pelny = w;
                Uslyszal?.Invoke(tekst, pelny);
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

        static string Tekst(string json, string klucz = "text")
        {
            var m = Regex.Match(json ?? "", "\"" + klucz + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? Regex.Replace(m.Groups[1].Value.Replace("[unk]", ""), @"\s+", " ").Trim() : "";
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
