using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Velivo.SupertonicTts;

namespace Velivo
{
    // 🗣 Supertonic 3 - trzeci silnik czytania (obok Pipera i głosów Windows): lokalnie, bez chmury i kont.
    // Model (~400 MB) pobiera się raz, przy pierwszym wyborze głosu, do Dane\Supertonic; synteza w tle (nie blokuje okna),
    // karta graficzna przez DirectML, zapasowo procesor. Wynik - plik WAV jak u Pipera (to samo odtwarzanie i lektor).
    public partial class MainWindow
    {
        // archiwum modelu (Supertone zakończyło działalność - wersja przypięta do zatwierdzenia, nie zmieni się)
        static string SupertonicBase => "https://huggingface.co/supertone-oss-archive/supertonic-3/resolve/" + VoiceRev("supertonic", "aafc6e32416a594460b32413efc49d7fe4ce6d46") + "/";
        static readonly string[] SupertonicModelFiles = { "onnx/duration_predictor.onnx", "onnx/text_encoder.onnx", "onnx/vector_estimator.onnx", "onnx/vocoder.onnx", "onnx/tts.json", "onnx/unicode_indexer.json" };

        static string SupertonicRoot => Path.Combine(VelivoData.Root, "Supertonic");
        static string SupertonicPath(string rel) => Path.Combine(SupertonicRoot, rel.Replace('/', Path.DirectorySeparatorChar));

        static bool SupertonicInstalled(PiperVoice v) =>
            SupertonicModelFiles.All(f => File.Exists(SupertonicPath(f))) && File.Exists(SupertonicPath("voice_styles/" + v.St + ".json"));

        bool _stDownloading;

        async Task<bool> EnsureSupertonicAsync(PiperVoice v)
        {
            if (SupertonicInstalled(v)) return true;
            if (_stDownloading) { ShowToast(L.T("🔊 Trwa pobieranie głosu – chwilę…"), null); return false; }
            _stDownloading = true;
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Velivo");
                    DateTime lastToast = DateTime.MinValue;
                    foreach (var rel in SupertonicModelFiles.Concat(new[] { "voice_styles/" + v.St + ".json" }))
                    {
                        var target = SupertonicPath(rel);
                        if (File.Exists(target)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        await DownloadFile(http, SupertonicBase + rel + "?download=true", target, (d, t) =>
                        {
                            if (DateTime.UtcNow - lastToast < TimeSpan.FromSeconds(2)) return;
                            lastToast = DateTime.UtcNow;
                            string pct = t > 0 ? (d * 100 / t) + "%" : (d / 1048576) + " MB";
                            Dispatcher.BeginInvoke(new Action(() => ShowToast("⬇ " + L.T("Pobieram głos Supertonic: ") + Path.GetFileName(rel) + " " + pct, null)));
                        });
                    }
                }
                ShowToast(L.T("✅ Głos ") + "Supertonic " + v.St + L.T(" gotowy – działa bez internetu."), null);
                return true;
            }
            catch (Exception ex)
            {
                App.LogError(ex);
                ShowToast(L.T("❌ Nie udało się pobrać głosu Supertonic: ") + ex.Message + L.T("\nCzytam głosem systemowym."), null);
                return false;
            }
            finally { _stDownloading = false; }
        }

        TextToSpeech _stTts; DateTime _stUzyty;   // ostatnie użycie modelu lektora (wczytanie albo kwestia)
        bool _stGpu;
        readonly Dictionary<string, Style> _stStyles = new Dictionary<string, Style>();
        readonly SemaphoreSlim _stLock = new SemaphoreSlim(1, 1);

        // 🧩 program Velivo bez odtwarzania i czytania (okna mogą być otwarte): zwalnia model lektora i oddaje Windows nieużywaną pamięć
        // (zostaje lekki dla Pilota i nagrań TV; przy filmie lektor wczytuje się znowu w tle - SupertonicWarm)
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
        System.Windows.Threading.DispatcherTimer _odtLekko; int _odtPusto, _odtMin;
        void StartOdtwarzaczLekko()
        {
            if (_odtLekko != null) return;   // każdy program Velivo (Przeglądarka po czytaniu strony trzymała model ~400 MB na stałe)
            _odtLekko = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _odtLekko.Tick += (s, e) =>
            {
                if (Wariant.Odtwarzacz && (++_odtMin == 2 || _odtMin % 30 == 0)) PamiecLog();
                if (Wariant.Odtwarzacz && _odtMin == 1 && _libVlc == null && VlcInstalled && !PlayerBusy) EnsureLibVlc();   // 🔥 odtwarzacz rozgrzany w tle (raz, minutę po starcie): pierwszy film / kanał startuje od razu   // 🔬 co zajmuje pamięć (po 2 min i co 30 min)
                bool pauza = false; try { pauza = _playerMp != null && _playerMp.State == LibVLCSharp.Shared.VLCState.Paused; } catch (Exception) { }
                // 📺 gra coś, ale lektor nic nie mówi od 5 min (TV, film bez napisów) - model (~400 MB poza stertą .NET) zwalniany; wraca sam przy pierwszej kwestii
                if ((PlayerBusy || pauza) && _stTts != null && _piperDriven.Count == 0 && DateTime.UtcNow - _stUzyty > TimeSpan.FromMinutes(5)) { _odtPusto = 0; LektorZwolnij(); return; }
                if (PlayerBusy || pauza || _piperDriven.Count > 0) { _odtPusto = 0; return; }   // gra film / TV albo czyta lektor stron   // gra film / TV - lektor potrzebny
                if (++_odtPusto != 2) return;   // 2 minuty bez odtwarzania (także z otwartym oknem odtwarzacza, biblioteką, Kanapą) - raz, do następnego filmu; model lektora (~400 MB) wraca w tle przy włączeniu filmu
                LektorZwolnij();
            };
            _odtLekko.Start();
        }
        void LektorZwolnij() => _ = Task.Run(async () =>
        {
            if (!await _stLock.WaitAsync(0)) return;   // lektor właśnie mówi - nie teraz
            try { var t = _stTts; _stTts = null; _stStyles.Clear(); t?.Dispose(); }
            finally { _stLock.Release(); }
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1)); } catch (Exception) { }
        });

        // 🧹 sprzątanie po dużym wczytaniu (program TV): pełne GC z ułożeniem dużych obiektów i oddanie nieużywanej pamięci Windows
        void PamiecOddaj()
        {
            try
            {
                System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(2, GCCollectionMode.Forced, true, true); GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch (Exception) { }
        }
        // 🔬 pamięć Odtwarzacza w dzienniku: proces, sterta .NET i najwięksi podejrzani (lista kanałów, program TV, biblioteka, lektor)
        void PamiecLog()
        {
            try
            {
                using (var me = System.Diagnostics.Process.GetCurrentProcess())
                {
                    int epgCh = _iptvEpg?.Count ?? 0; long epgIt = _iptvEpg?.Values.Sum(l => (long)l.Count) ?? 0;
                    App.LogInfo("Pamięć Odtwarzacza: proces " + me.PrivateMemorySize64 / 1048576 + " MB, sterta .NET " + GC.GetTotalMemory(false) / 1048576 + " MB; kanały na liście " + (_iptvPl?.Channels.Count ?? 0) + (_knownPl != null && _knownPl != _iptvPl ? " + kopia " + _knownPl.Channels.Count : "") +
                        ", program TV " + epgCh + " kanałów / " + epgIt + " audycji, biblioteka " + (_libWin != null ? "okno otwarte" : "-") + ", lektor " + (_stTts != null ? "wczytany" : "nie") + ", okna: " + string.Join(" ", new[] { ("Kanapa", (System.Windows.Window)_kanapa), ("odtwarzacz", _vlcWin), ("biblioteka", _libWin), ("TV", _tvWin) }.Where(w => w.Item2 != null).Select(w => w.Item1)));
                }
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        // 🗣 model wczytywany w tle już przy otwarciu filmu z lektorem - pierwsza kwestia bez czekania (dawniej kilkanaście sekund: wczytanie na kartę przy pierwszym zdaniu)
        void SupertonicWarm()
        {
            if (_stTts != null || !File.Exists(SupertonicPath("onnx/tts.json"))) return;
            _ = Task.Run(async () =>
            {
                await _stLock.WaitAsync();
                try
                {
                    if (_stTts != null) return;
                    try { _stUzyty = DateTime.UtcNow; _stTts = Helper.LoadTextToSpeech(SupertonicPath("onnx"), true); _stGpu = true; }
                    catch (Exception ex) { App.LogError(ex); _stTts = Helper.LoadTextToSpeech(SupertonicPath("onnx"), false); _stGpu = false; }
                }
                catch (Exception ex) { App.LogError(ex); }
                finally { _stLock.Release(); }
            });
        }

        // synteza w tle; jedna naraz (model trzymany w pamięci po pierwszym użyciu)
        async Task<string> SupertonicSynthesizeAsync(PiperVoice v, string text, double rate, int steps)
        {
            var line = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (line.Length == 0 || !SupertonicInstalled(v)) return null;
            if (char.IsLetterOrDigit(line[line.Length - 1])) line += ".";   // bez kropki na koncu model ucinal ostatnie slowo (napisy czesto bez kropki)
            await EngineWait(_stLock);
            try
            {
                return await Task.Run(() =>
                {
                    if (_stTts == null)
                    {
                        try { _stUzyty = DateTime.UtcNow; _stTts = Helper.LoadTextToSpeech(SupertonicPath("onnx"), true); _stGpu = true; }
                        catch (Exception ex) { App.LogError(ex); _stTts = Helper.LoadTextToSpeech(SupertonicPath("onnx"), false); _stGpu = false; }   // brak DirectML - procesor
                    }
                    if (!_stStyles.TryGetValue(v.St, out var style))
                        _stStyles[v.St] = style = Helper.LoadVoiceStyle(new List<string> { SupertonicPath("voice_styles/" + v.St + ".json") });
                    float speed = (float)Math.Max(0.7, Math.Min(1.6, 1.05 * rate));
                    _stUzyty = DateTime.UtcNow; var (wav, _) = _stTts.Call(line, v.Lang, style, steps > 0 ? steps : _stGpu ? 8 : 5, speed, 0.2f);   // kroki (Jakość w panelu lektora); samo: karta graficzna 8, procesor 5
                    Directory.CreateDirectory(PiperOutDir);
                    var path = Path.Combine(PiperOutDir, "st-" + Guid.NewGuid().ToString("N") + ".wav");
                    int a = 0, b = wav.Length; while (a < b && Math.Abs(wav[a]) < 0.003f) a++; while (b > a && Math.Abs(wav[b - 1]) < 0.003f) b--;   // cisza na poczatku (~0,3 s) i na koncu - lektor startuje razem z napisem
                    a = Math.Max(0, a - _stTts.SampleRate / 50); b = Math.Min(wav.Length, b + _stTts.SampleRate / 20);
                    var cut = new float[Math.Max(0, b - a)]; Array.Copy(wav, a, cut, 0, cut.Length);
                    Helper.WriteWavFile(path, cut, _stTts.SampleRate);
                    return path;
                });
            }
            catch (Exception ex) { App.LogError(ex); _stTts = null; return null; }
            finally { _stLock.Release(); }
        }
    }
}
