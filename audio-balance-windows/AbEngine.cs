using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Velivo
{
    // 🔊 tor dźwięku: Velivo Sonic (APO) w głośnikach i słuchawkach Windows → wspólna pamięć → Audio Balance → z powrotem do filtra (opóźnienie 10 / 20 / 30 / 50 ms, domyślnie 20)
    sealed class AbEngine : IDisposable
    {
        public readonly AbProcessor Proc = MkProc();
        public readonly AbSi Si = new AbSi();   // 🧠 SI - tylko kopia próbek, liczy obok toru dźwięku
        static AbProcessor MkProc() { var p = new AbProcessor(); p.Pre.KeepLevel = true; return p; }
        public volatile AbRecorder Rec;   // ⏺ nagrywanie wyjścia (WAV)
        // ⏱ ile dźwięk spóźnia się przez ten program (filtr, wtyczki VST3) - Velivo przesuwa o tyle dźwięk filmu, żeby obraz był równo z głosem
        // 📏 jedna prawda dla okna, widżetu i Velivo Monitor: wynik (LUFS z 10 s, jak kafelek WYNIK) i cała zmiana dźwięku (wyrównanie + podbicie i ściszanie kompresora)
        public static double Wynik(AbProcessor p) => p.Out.Gated10 > -70 ? p.Out.Gated10 : p.Out.ShortTerm;
        public static double Zrodlo(AbProcessor p) => p.Raw.Gated10 > -70 ? p.Raw.Gated10 : p.Raw.ShortTerm;
        public static double Korekta(AbProcessor p) => p.GainDb + (p.Pre.Teraz.IsEnabled ? p.Pre.MakeupNowDb + Math.Min(0, p.Pre.CurrentGainReductionDb) : 0);
        public int DelayMs => !Running || TylkoOdtw ? 0 : OpozMost * 1000 / AbProcessor.Fs + 5 + Vst3.Latency * 1000 / AbProcessor.Fs;
        public volatile bool Running; public string OutputName, Error;
        public volatile bool Gra;   // dźwięk teraz płynie przez filtr (gdy Windows nic nie gra, pomiary stoją na ostatniej wartości - wskaźniki pokazują wtedy ciszę)
        volatile float plVol = 1; public volatile float SesVol = 1;   // SesVol - mikser Windows dla grającego programu (ścisza PRZED filtrem); odtwarzacz Velivo (VLC) ustawia swój suwak właśnie tam - min(), żeby nie odwracać dwa razy
         System.Threading.Timer lekTm;   // plVol - suwak głośności odtwarzacza Velivo (film przychodzi w pełnej głośności)
        // 🗣 łącze z lektorem Velivo: (1) znak „lektor czyta” (zdarzenie Windows ustawiane przez Velivo) → zamrożenie pomiaru programu, przytrzymane 0,8 s po kwestii;
        // (2) dla Velivo: ile ten program teraz podgłaśnia i jaki ma cel - lektor gra o tyle ciszej / głośniej, żeby po przetwarzaniu każdy głos (jest ich wiele)
        // wychodził tak samo głośno względem celu, niezależnie od filmu
        System.Threading.EventWaitHandle lekEv; long lekAt, lekSince; System.IO.MemoryMappedFiles.MemoryMappedFile lacze; System.IO.MemoryMappedFiles.MemoryMappedViewAccessor laczeV, glosV;
        void LekPoll()
        {
            try
            {
                lekEv ??= new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.ManualReset, @"Local\Velivo.Lektor.Czyta");
                // znak ustawiony bez przerwy ponad 40 s = Velivo zamknięte w trakcie kwestii (żadna kwestia tyle nie trwa) - kasujemy go, pomiar wraca
                if (lekEv.WaitOne(0)) { if (lekSince == 0) lekSince = Environment.TickCount64; if (Environment.TickCount64 - lekSince > 40000) { lekEv.Reset(); lekSince = 0; } else lekAt = Environment.TickCount64; } else lekSince = 0;
                Proc.Pre.Hold = Proc.LekHold = Environment.TickCount64 - lekAt < 800;   // lektor czyta (+0,8 s): kompresor, pomiar poziomu i wyrównanie stoją - głos lektora nie jest liczony jako dźwięk filmu
                try { glosV ??= System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(@"Local\Velivo.Odtwarzacz.Glosnosc", 16).CreateViewAccessor(); float gv = glosV.ReadSingle(0); long ga = glosV.ReadInt64(8); plVol = ga != 0 && Environment.TickCount64 - ga < 3000 && gv >= 0 && gv <= 1.25f ? gv : 1; } catch (Exception) { plVol = 1; }   // 🔊 suwak odtwarzacza Velivo - po wyrównaniu (świeży do 3 s, potem 1)
                if (laczeV == null) { lacze = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(@"Local\Velivo.AudioBalance.Lacze", 16); laczeV = lacze.CreateViewAccessor(); }
                laczeV.Write(0, Proc.Bypass ? 0f : Proc.Pre.MakeupNowDb * (Proc.Pre.Teraz.IsEnabled ? 1 : 0) + (float)Proc.GainDb); laczeV.Write(4, (float)Proc.EffTarget); laczeV.Write(8, Environment.TickCount64);
            }
            catch (Exception) { }
        }
        void LekTick()
        {
            if (lekTm == null || !System.Threading.Monitor.TryEnter(this)) return;
            try { LekPoll(); Auto.Tick(Proc, (AbSi.Rodzaj)Proc.SiRodzaj, Proc.SiAktywna && Proc.SiRodzaj != 0, Gra); } catch (Exception ex) { App.LogError(ex); } finally { System.Threading.Monitor.Exit(this); }
        }

        public static (string id, string name) DefaultOutput()
        {
            try { using var en = new MMDeviceEnumerator(); using var d = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); return (d.ID, d.FriendlyName); } catch (Exception) { return (null, null); }
        }
        // 🎮 która aplikacja gra teraz (najgłośniejsza sesja dźwięku na domyślnych głośnikach / słuchawkach) - do osobnych ustawień kompresora dla programu
        static readonly string[] NotApps = { "VelivoAudioBalance", "SnippingTool", "ScreenClippingHost", "ScreenSketch", "GameBar", "obs64", "ShareX", "audiodg", "SystemSounds" };
        public static string PlayingApp(string devId, out float glosnosc)
        {
            glosnosc = 1;
            try
            {
                using var en = new MMDeviceEnumerator(); using var dev = en.GetDevice(devId); var ss = dev.AudioSessionManager.Sessions; string best = null; float bp = 0.003f;   // co 2 s - obiekty COM zwalniane od razu, nie czekają na sprzątanie pamięci
                for (int i = 0; i < ss.Count; i++)
                {
                    using var x = ss[i]; float pk = x.AudioMeterInformation.MasterPeakValue; if (pk <= bp) continue;
                    string n = null; try { n = System.Diagnostics.Process.GetProcessById((int)x.GetProcessID).ProcessName; } catch (Exception) { }
                    if (string.IsNullOrEmpty(n) || Array.Exists(NotApps, x => x.Equals(n, StringComparison.OrdinalIgnoreCase))) continue;   // nagrywanie ekranu i dźwięki systemu to nie „program, który gra”
                    best = n; bp = pk; try { var sv = x.SimpleAudioVolume; glosnosc = sv.Mute ? 0 : sv.Volume; } catch (Exception) { glosnosc = 1; }   // 🔊 suwak tego programu w mikserze Windows (działa PRZED filtrem)
                }
                return best;
            }
            catch (Exception) { return null; }
        }
        // 🎚 Velivo Sonic (APO) wpięty w prawdziwe głośniki: cały dźwięk Windows przychodzi przez wspólną pamięć - bez przekierowania urządzeń
        // 🎚 filtr naprawdę wpięty w jakiekolwiek aktywne wyjście dźwięku (rejestracja filtra bywa, a urządzenia mogą być już bez niego – np. po zmianie sterownika)
        public static bool FiltrWpiety()
        {
            try
            {
                using var r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render"); if (r == null) return false;
                foreach (var k in r.GetSubKeyNames())
                {
                    using var d = r.OpenSubKey(k); if (!(d?.GetValue("DeviceState") is int st) || st != 1) continue;
                    using var fx = d.OpenSubKey("FxProperties"); if (fx == null) continue;
                    foreach (var n in fx.GetValueNames()) if (string.Equals(fx.GetValue(n) as string, "{373FF687-DF27-456F-8B4A-D4CB287AD4D1}", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch (Exception) { }
            return false;
        }
        public static bool FiltrZainstalowany() { try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\{373FF687-DF27-456F-8B4A-D4CB287AD4D1}")) return k != null; } catch (Exception) { return false; } }
        public volatile bool Filtr; public volatile string FiltrStan = "";
        System.Threading.Thread mostTh; const int Pier = 65536; bool mostLog; volatile int mostGen;   // mostGen - numer bieżącego wątku mostu: stary wątek po ponownym starcie kończy się, zamiast przetwarzać razem z nowym
        public volatile int OpozMost = 960;   // ⏱ opóźnienie dźwięku w ramkach (10 / 20 / 30 / 50 ms - wybór w oknie); filtr przenika się płynnie przy zmianie
        bool StartFiltr()
        {
            Filtr = true; Running = true; OutputName = L.T("Velivo Sonic (głośniki Windows)"); FiltrStan = L.T("czekam na dźwięk z Velivo Sonic…"); Proc.NewMedia();
            int gen = ++mostGen; mostTh = new System.Threading.Thread(() => Most(gen)) { IsBackground = true, Name = "Audio Balance – Velivo Sonic" }; mostTh.Start();
            odtwTh = new System.Threading.Thread(() => Odtw(gen)) { IsBackground = true, Name = "Audio Balance – odtwarzacz Velivo" }; odtwTh.Start();
            lekTm = new System.Threading.Timer(_ => LekTick(), null, 0, 100);   // 🗣 łącze z lektorem i suwakiem głośności odtwarzacza Velivo
            App.LogInfo("Audio Balance: Velivo Sonic (APO)");
            return true;
        }
        void Most(int gen)
        {
            RtThread();
            System.IO.MemoryMappedFiles.MemoryMappedFile mm = null; System.IO.MemoryMappedFiles.MemoryMappedViewAccessor v = null; System.Threading.EventWaitHandle ev = null;
            var tmp = new float[2 * 4096]; long wyj = -1; long ostatni = 0, spozLog = 0; int spozBylo = -1, spozSuma = 0; float pre = 1, post = 1;
            try
            {
                while (Running && Filtr && gen == mostGen)
                {
                    if (v == null)
                    {   // pamięć tworzy filtr, gdy Windows otworzy urządzenie (coś gra) - do tego czasu czekamy
                        try { mm = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(@"Global\VelivoApo.Most", System.IO.MemoryMappedFiles.MemoryMappedFileRights.ReadWrite); v = mm.CreateViewAccessor(); ev = System.Threading.EventWaitHandle.OpenExisting(@"Global\VelivoApo.Dane"); wyj = -1; }
                        catch (Exception ex)
                        {   // słowami, co jest nie tak: filtr nie wczytany przez Windows (brak pamięci) czy brak dostępu do niej
                            try { v?.Dispose(); mm?.Dispose(); } catch (Exception) { } v = null; mm = null;
                            FiltrStan = ex is UnauthorizedAccessException ? L.T("Velivo Sonic działa, ale Audio Balance nie ma dostępu do jego pamięci (uprawnienia)") : L.T("Windows nie przekazuje dźwięku do Velivo Sonic – włącz coś, co gra; jeśli gra, a ten napis zostaje, filtr nie jest wczytany");
                            try { var dz = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "APO", "filtr.log"); var ost = System.IO.File.Exists(dz) ? System.IO.File.ReadLines(dz).LastOrDefault(x => x.Trim().Length > 0) : null; FiltrStan += ost != null ? L.T(" · filtr: ") + ost : L.T(" · filtr jeszcze nic nie zapisał (Windows go nie wczytał)"); } catch (Exception) { }   // 🔬 co zapisał filtr
                            if (!mostLog) { mostLog = true; App.LogInfo("Filtr Velivo: brak mostu – " + ex.GetType().Name + ": " + ex.Message); }
                            System.Threading.Thread.Sleep(1000); continue;
                        }
                    }
                    ev.WaitOne(20);
                    int czest = v.ReadInt32(8), kan = v.ReadInt32(12); long wej = v.ReadInt64(16), tik = v.ReadInt64(32);
                    bool zgodny = kan == 2 && czest == AbProcessor.Fs && !Proc.Bypass && !TylkoOdtw;
                    v.Write(52, OpozMost); v.Write(40, Environment.TickCount64); v.Write(48, zgodny ? 1 : 0);
                    if (TylkoOdtw) { FiltrStan = L.T("🎬 tylko odtwarzacz Velivo – inne programy bez zmian"); wyj = -1; continue; }
                    if (Environment.TickCount64 - tik > 1000) { Gra = false; FiltrStan = L.T("Velivo Sonic gotowy – nic teraz nie gra"); wyj = -1; continue; }
                    if (!zgodny) { FiltrStan = Proc.Bypass ? L.T("wyłączone – dźwięk bez zmian") : kan != 2 ? L.T("głośniki mają ") + kan + L.T(" kanały – na razie tylko stereo (dźwięk bez zmian)") : L.T("częstotliwość ") + czest + L.T(" Hz – ustaw 48000 Hz w Windows: Dźwięk → Właściwości → Zaawansowane (dźwięk bez zmian)"); wyj = -1; continue; }
                    if (wyj < 0 || wej - wyj > Pier / 2 || wyj > wej) { wyj = Math.Max(0, wej - OpozMost); v.Write(24, wyj); }   // start albo przerwa: od miejsca, które filtr zagra jako następne (wej - opóźnienie) - nigdy „gotowe” dla miejsc, których ten program nie przetworzył (stare dane w pierścieniu = trzask)
                    while (wyj < wej && gen == mostGen)
                    {
                        int n = (int)Math.Min(4096, wej - wyj), k = (int)(wyj & (Pier - 1)), a = Math.Min(n, Pier - k);
                        v.ReadArray(128 + (long)k * 8, tmp, 0, a * 2); if (a < n) v.ReadArray(128, tmp, a * 2, (n - a) * 2);
                        // 🔊 suwak odtwarzacza Velivo: przed pomiarem odwrócony (pełny poziom filmu), po wyrównaniu zastosowany (płynnie, bez trzasku)
                        float pv = Math.Min(plVol, SesVol), pT = 1 / Math.Max(0.05f, pv);   // prawdziwe źródło: przed pomiarem cofnięte ściszenie (odtwarzacz Velivo i mikser Windows), Twoja głośność wraca po wyrównaniu
                       
                        for (int i = 0; i < n * 2; i += 2) { pre += (pT - pre) * 0.001f; tmp[i] *= pre; tmp[i + 1] *= pre; }
                        Si.Wrzuc(tmp, n); lock (procLock) Proc.Process(tmp, n); Gra = true; Rec?.Add(tmp, 0, n * 2);
                        for (int i = 0; i < n * 2; i += 2) { post += (pv - post) * 0.001f; tmp[i] *= post; tmp[i + 1] *= post; }
                        AbWidok.Write(Proc, Proc.Profile != null ? 1 : 0, DelayMs);   // 🔗 wskaźniki dla Velivo (pamięć współdzielona)
                        long o = 128 + (long)Pier * 8; v.WriteArray(o + (long)k * 8, tmp, 0, a * 2); if (a < n) v.WriteArray(o, tmp, a * 2, (n - a) * 2);
                        wyj += n; v.Write(24, wyj);
                    }
                    if (Environment.TickCount64 - ostatni > 500)
                    {   // 🔬 spóźnienia: filtr liczy kawałki, których Audio Balance nie zdążył przetworzyć (zastępczy oryginał) - do dziennika najwyżej raz na minutę
                        int sp = v.ReadInt32(64); if (spozBylo >= 0 && sp > spozBylo) { spozSuma += sp - spozBylo; Si.Spoznienie(sp - spozBylo); } spozBylo = sp;
                        if (spozSuma > 0 && Environment.TickCount64 - spozLog > 60000) { spozLog = Environment.TickCount64; var t = "Velivo Sonic: Audio Balance nie zdążył przetworzyć dźwięku " + spozSuma + " raz(y) w ostatniej minucie – wstawiony oryginał w tej samej głośności"; System.Threading.Tasks.Task.Run(() => App.LogInfo(t)); spozSuma = 0; }
                    }
                    if (Environment.TickCount64 - ostatni > 500) { ostatni = Environment.TickCount64; FiltrStan = L.T("✅ cały dźwięk Windows przez Audio Balance (Velivo Sonic, ") + czest / 1000 + L.T(" kHz)"); }
                }
            }
            catch (Exception ex) { App.LogError(ex); FiltrStan = L.T("błąd filtra: ") + ex.Message; }
            finally { try { if (gen == mostGen || !Running) v?.Write(48, 0); } catch (Exception) { } try { v?.Dispose(); mm?.Dispose(); ev?.Dispose(); } catch (Exception) { } }   // stary wątek (po ponownym starcie) nie wyłącza przetwarzania nowemu
        }

        // 🎬 TRYB A „Tylko odtwarzacz”: odtwarzacz Velivo oddaje swój dźwięk (pełny poziom, przed głośnością) przez pamięć współdzieloną, ten sam silnik
        //    (Proc: LUFS, kompresor, korektor, VST3, Velivo Sonic SI) go przetwarza i oddaje od razu; filtr Velivo Sonic przepuszcza wtedy cały dźwięk Windows bez zmian.
        //    TRYB B „Cały dźwięk Windows”: ten wątek tylko odpowiada „nie przetwarzam” (odtwarzacz gra bez zmian, całość przetwarza filtr) - zawsze jeden tor, nigdy dwa naraz.
        //    Pamięć: [0] liczba ramek (Velivo), [4] tryb A gotowy (1), [8] znak życia, [16] wynik (1 = przetworzone), od 32 próbki float stereo.
        public readonly AbAuto Auto = new AbAuto();   // 🤖 FULL AUTO - jeden kontroler nad silnikiem (ten sam dla trybu A i B)
        public volatile bool TylkoOdtw; readonly object procLock = new object(); System.Threading.Thread odtwTh;
        public const int OdtwMax = 48000;
        void Odtw(int gen)
        {
            RtThread();
            System.IO.MemoryMappedFiles.MemoryMappedFile mm = null; System.IO.MemoryMappedFiles.MemoryMappedViewAccessor v = null; System.Threading.EventWaitHandle zad = null, got = null;
            var buf = new float[2 * OdtwMax]; long ostatni = 0;
            try
            {
                mm = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(@"Local\Velivo.AudioBalance.Odtw", 32 + OdtwMax * 8); v = mm.CreateViewAccessor();
                zad = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\Velivo.AudioBalance.OdtwZadanie");
                got = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\Velivo.AudioBalance.OdtwGotowe");
                while (Running && gen == mostGen)
                {
                    v.Write(4, TylkoOdtw ? 1 : 0); v.Write(8, Environment.TickCount64);
                    if (!zad.WaitOne(100)) { if (TylkoOdtw && Environment.TickCount64 - ostatni > 1000) Gra = false; continue; }   // film nie gra (pauza, koniec) - wskaźniki wracają do ciszy
                    int n = Math.Clamp(v.ReadInt32(0), 0, OdtwMax); bool rob = TylkoOdtw && !Proc.Bypass && n > 0;
                    if (rob)
                    {
                        v.ReadArray(32, buf, 0, n * 2);
                        Si.Wrzuc(buf, n); lock (procLock) Proc.Process(buf, n); Gra = true; ostatni = Environment.TickCount64; Rec?.Add(buf, 0, n * 2);
                        AbWidok.Write(Proc, Proc.Profile != null ? 1 : 0, 0);
                        v.WriteArray(32, buf, 0, n * 2);
                    }
                    v.Write(16, rob ? 1 : 0); got.Set();
                }
            }
            catch (Exception ex) { App.LogError(ex); }
            finally { try { v?.Write(4, 0); } catch (Exception) { } try { v?.Dispose(); mm?.Dispose(); zad?.Dispose(); got?.Dispose(); } catch (Exception) { } }
        }
        // 📊 jedno źródło dla widżetu, kafelków, wykresu i ikony: wybrany tor naprawdę przetwarza i teraz słychać dźwięk (ostatnie 0,4 s ponad ciszą)
        public bool Aktywny => Running && Gra && !Proc.Bypass && Proc.Raw.Momentary > -60;

        public bool Start()
        {
            Stop(); Error = null;
            if (FiltrZainstalowany()) return StartFiltr();
            Error = "filtr"; return false;   // Velivo Sonic nie jest wpięty - okno proponuje „Włącz Velivo Sonic”
        }

        public void Stop()
        {
            Running = false; Filtr = false; Gra = false; mostGen++; var mt = mostTh; mostTh = null; try { mt?.Join(500); } catch (Exception) { } var ot = odtwTh; odtwTh = null; try { ot?.Join(500); } catch (Exception) { }
            var lt = lekTm; lekTm = null; try { lt?.Dispose(); } catch (Exception) { } plVol = 1;
        }
        public void Dispose() => Stop();

        // wątki dźwięku jak w programach audio: harmonogram „Pro Audio” Windows (MMCSS) i najwyższy priorytet - obciążenie okna / komputera nie przerywa dźwięku (trzaski)
        [ThreadStatic] static bool rtDone;
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
        internal static void RtThread()
        {
            if (rtDone) return; rtDone = true;
            try { System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Highest; int i = 0; AvSetMmThreadCharacteristics("Pro Audio", ref i); } catch (Exception) { }
        }

        // 5.1 / 7.1 → stereo (centrum i tylne -3 dB, LFE pominięty)
        internal sealed class Downmix : ISampleProvider
        {
            readonly ISampleProvider src; readonly int ch; float[] b = new float[0];
            public Downmix(ISampleProvider s) { src = s; ch = s.WaveFormat.Channels; WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(s.WaveFormat.SampleRate, 2); }
            public WaveFormat WaveFormat { get; }
            public int Read(float[] buffer, int offset, int count)
            {
                int frames = count / 2, need = frames * ch; if (b.Length < need) b = new float[need];
                int got = src.Read(b, 0, need) / ch;
                for (int f = 0; f < got; f++)
                {
                    int i = f * ch; float l = b[i], r = b[i + 1], c = ch > 2 ? b[i + 2] * 0.707f : 0, sl = ch > 4 ? b[i + 4] * 0.707f : 0, sr = ch > 5 ? b[i + 5] * 0.707f : 0;
                    buffer[offset + 2 * f] = (l + c + sl) * 0.6f; buffer[offset + 2 * f + 1] = (r + c + sr) * 0.6f;
                }
                return got * 2;
            }
        }
    }
}
