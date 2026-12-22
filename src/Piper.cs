using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace Velivo
{
    // Naturalne glosy offline - Piper (https://github.com/rhasspy/piper, licencja MIT).
    // Program i glos pobieraja sie raz, przy pierwszym uzyciu, do %LOCALAPPDATA%\Programs\Velivo\Dane\Piper.
    // Strona (ReaderScript) dzieli tekst na zdania i podswietla je; tutaj powstaje i gra dzwiek.
    public partial class MainWindow
    {
        sealed class PiperVoice
        {
            public string Id, Label, Lang, Path;
            public string St;   // Supertonic 3: styl głosu (F1, M1…); null = Piper
            public string Xt;   // XTTS-v2: wbudowany mówca (np. Ana Florence); null = inny silnik
        }

        // Tag w ustawieniach: "piper:<Id>"
        // 🛍 wersja z Microsoft Store: tylko Supertonic (model = dane, działa w procesie); Piper (piper.exe) i XTTS (Python) to pobierane programy - sklep tego nie dopuszcza
        static PiperVoice[] _pvSklep;
        static PiperVoice[] PiperVoices => StartZWindows.Spakowany ? (_pvSklep ??= PiperVoicesWszystkie.Where(v => v.St != null).ToArray()) : PiperVoicesWszystkie;
        static readonly PiperVoice[] PiperVoicesWszystkie =
        {
            new PiperVoice { Id = "pl_PL-gosia-medium",     Label = "Gosia (polski, naturalny offline)",      Lang = "pl", Path = "pl/pl_PL/gosia/medium/" },
            new PiperVoice { Id = "pl_PL-darkman-medium",   Label = "Darkman (polski, naturalny offline)",    Lang = "pl", Path = "pl/pl_PL/darkman/medium/" },
            new PiperVoice { Id = "pl_PL-mc_speech-medium", Label = "MC Speech (polski, naturalny offline)",  Lang = "pl", Path = "pl/pl_PL/mc_speech/medium/" },
            new PiperVoice { Id = "en_US-lessac-medium",    Label = "Lessac (angielski US, naturalny offline)", Lang = "en", Path = "en/en_US/lessac/medium/" },
            new PiperVoice { Id = "en_US-ryan-medium",      Label = "Ryan (angielski US, naturalny offline)",   Lang = "en", Path = "en/en_US/ryan/medium/" },
            new PiperVoice { Id = "en_GB-alba-medium",      Label = "Alba (angielski UK, naturalny offline)",   Lang = "en", Path = "en/en_GB/alba/medium/" },
            // Supertonic 3 - trzeci silnik (obok Pipera i głosów Windows): jeden model, wiele języków i głosów
            new PiperVoice { Id = "st3-F1-pl", Label = "Supertonic F1 (polski, kobiecy, naturalny offline)",    Lang = "pl", St = "F1" },
            new PiperVoice { Id = "st3-M1-pl", Label = "Supertonic M1 (polski, męski, naturalny offline)",      Lang = "pl", St = "M1" },
            new PiperVoice { Id = "st3-M2-pl", Label = "Supertonic M2 (polski, męski, naturalny offline)", Lang = "pl", St = "M2" },
            new PiperVoice { Id = "st3-M3-pl", Label = "Supertonic M3 (polski, męski, naturalny offline)", Lang = "pl", St = "M3" },
            new PiperVoice { Id = "st3-M4-pl", Label = "Supertonic M4 (polski, męski, naturalny offline)", Lang = "pl", St = "M4" },
            new PiperVoice { Id = "st3-M5-pl", Label = "Supertonic M5 (polski, męski, naturalny offline)", Lang = "pl", St = "M5" },
            new PiperVoice { Id = "st3-F2-pl", Label = "Supertonic F2 (polski, kobiecy, naturalny offline)", Lang = "pl", St = "F2" },
            new PiperVoice { Id = "st3-F3-pl", Label = "Supertonic F3 (polski, kobiecy, naturalny offline)", Lang = "pl", St = "F3" },
            new PiperVoice { Id = "st3-F4-pl", Label = "Supertonic F4 (polski, kobiecy, naturalny offline)", Lang = "pl", St = "F4" },
            new PiperVoice { Id = "st3-F5-pl", Label = "Supertonic F5 (polski, kobiecy, naturalny offline)", Lang = "pl", St = "F5" },
            new PiperVoice { Id = "st3-F1-en", Label = "Supertonic F1 (angielski, kobiecy, naturalny offline)", Lang = "en", St = "F1" },
            new PiperVoice { Id = "st3-M1-en", Label = "Supertonic M1 (angielski, męski, naturalny offline)",   Lang = "en", St = "M1" },
            // XTTS-v2 - czwarty silnik, pobierany tylko na życzenie (kilka GB), wielojęzyczny
            new PiperVoice { Id = "xtts-F-pl", Label = "XTTS-v2 Ana (polski, kobiecy, najbardziej ludzki)", Lang = "pl", Xt = "Ana Florence" },
            new PiperVoice { Id = "xtts-M-pl", Label = "XTTS-v2 Damien (polski, męski, najbardziej ludzki)", Lang = "pl", Xt = "Damien Black" },
            new PiperVoice { Id = "xtts-F-en", Label = "XTTS-v2 Ana (angielski, kobiecy, najbardziej ludzki)", Lang = "en", Xt = "Ana Florence" },
            new PiperVoice { Id = "xtts-M-en", Label = "XTTS-v2 Damien (angielski, męski, najbardziej ludzki)", Lang = "en", Xt = "Damien Black" },
            new PiperVoice { Id = "xtts-own-pl", Label = "XTTS-v2 mój głos (polski, z nagrania – Ustawienia)", Lang = "pl", Xt = "@" },
            new PiperVoice { Id = "xtts-own-en", Label = "XTTS-v2 mój głos (angielski, z nagrania – Ustawienia)", Lang = "en", Xt = "@" },
        };

        const string PiperZipUrl = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";
        static string PiperVoicesBase => "https://huggingface.co/rhasspy/piper-voices/resolve/" + VoiceRev("piper", "v1.0.0") + "/";   // wersja z aktualizacji glosow (GlosyAktualizacje.cs)

        static string PiperRoot { get { return Path.Combine(VelivoData.Root, "Piper"); } }
        static string PiperExe { get { return Path.Combine(PiperRoot, "piper", "piper.exe"); } }

        static PiperVoice SelectedPiperVoice(string tag)
        {
            if (string.IsNullOrEmpty(tag) || !tag.StartsWith("piper:", StringComparison.Ordinal)) return null;
            var id = tag.Substring(6);
            return PiperVoices.FirstOrDefault(v => v.Id == id);
        }

        // głos czytnika: wybrany ręcznie, a „automatycznie” (pusty) = Supertonic F1 polski, gdy pobrany; inaczej pobrany polski Piper; inaczej głos Windows
        string ReadVoiceTag()
        {
            var t = _settings.ReadVoice ?? "";
            if (t.Length > 0) return t;
            var f1 = SelectedPiperVoice("piper:st3-F1-pl");
            if (f1 != null && PiperVoiceInstalled(f1)) return "piper:" + f1.Id;
            var pp = PiperVoices.FirstOrDefault(v => v.St == null && v.Xt == null && v.Lang == "pl" && PiperVoiceInstalled(v));
            return pp != null ? "piper:" + pp.Id : "";
        }

        static bool PiperVoiceInstalled(PiperVoice v)
        {
            if (v.St != null) return SupertonicInstalled(v);
            if (v.Xt != null) return XttsInstalled();
            return File.Exists(PiperExe) && File.Exists(Path.Combine(PiperRoot, "voices", v.Id + ".onnx")) && File.Exists(Path.Combine(PiperRoot, "voices", v.Id + ".onnx.json"));
        }

        static async Task DownloadFile(HttpClient http, string url, string target, Action<long, long> progress)
        {
            var tmp = target + ".part";
            using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1, done = 0;
                using (var src = await resp.Content.ReadAsStreamAsync())
                using (var dst = File.Create(tmp))
                {
                    var buf = new byte[81920];
                    int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n);
                        done += n;
                        progress?.Invoke(done, total);
                    }
                }
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);
        }

        bool _piperDownloading;

        // Pobiera program Piper i wybrany glos, jesli ich nie ma. Zwraca false przy bledzie.
        async Task<bool> EnsurePiperAsync(PiperVoice v)
        {
            if (v.St != null) return await EnsureSupertonicAsync(v);
            if (v.Xt != null) return await EnsureXttsAsync();
            if (PiperVoiceInstalled(v)) return true;
            if (StartZWindows.Spakowany) return false;   // 🛍 sklep: bez pobierania programu Piper
            if (_piperDownloading) { ShowToast(L.T("🔊 Trwa pobieranie głosu – chwilę…"), null); return false; }
            _piperDownloading = true;
            try
            {
                Directory.CreateDirectory(Path.Combine(PiperRoot, "voices"));
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Velivo");
                    DateTime lastToast = DateTime.MinValue;
                    Action<string, long, long> report = (what, d, t) =>
                    {
                        if (DateTime.UtcNow - lastToast < TimeSpan.FromSeconds(2)) return;
                        lastToast = DateTime.UtcNow;
                        string pct = t > 0 ? (d * 100 / t) + "%" : (d / 1048576) + " MB";
                        Dispatcher.BeginInvoke(new Action(() => ShowToast("⬇ Pobieram " + what + ": " + pct, null)));
                    };
                    if (!File.Exists(PiperExe))
                    {
                        var zip = Path.Combine(PiperRoot, "piper.zip");
                        await DownloadFile(http, PiperZipUrl, zip, (d, t) => report("program Piper", d, t));
                        if (!Integrity.Matches(zip, Integrity.PiperZipSha256)) { File.Delete(zip); throw new InvalidDataException("Suma kontrolna programu Piper się nie zgadza – plik odrzucony."); }
                        var dir = Path.Combine(PiperRoot, "piper");
                        if (Directory.Exists(dir)) Directory.Delete(dir, true);
                        ZipFile.ExtractToDirectory(zip, PiperRoot);   // paczka zawiera folder "piper"
                        File.Delete(zip);
                        if (!File.Exists(PiperExe)) throw new FileNotFoundException("W paczce Piper brak piper.exe.");
                    }
                    var model = Path.Combine(PiperRoot, "voices", v.Id + ".onnx");
                    if (!File.Exists(model + ".json"))
                        await DownloadFile(http, PiperVoicesBase + v.Path + v.Id + ".onnx.json?download=true", model + ".json", null);
                    if (!File.Exists(model))
                        await DownloadFile(http, PiperVoicesBase + v.Path + v.Id + ".onnx?download=true", model, (d, t) => report(L.T("głos ") + v.Label.Split(' ')[0], d, t));
                }
                ShowToast(L.T("✅ Głos ") + v.Label.Split(' ')[0] + L.T(" gotowy – działa bez internetu."), null);
                return true;
            }
            catch (Exception ex)
            {
                App.LogError(ex);
                ShowToast(L.T("❌ Nie udało się pobrać głosu Piper: ") + ex.Message + L.T("\nCzytam głosem systemowym."), null);
                return false;
            }
            finally { _piperDownloading = false; }
        }

        // ---------- procesy Piper trzymane w tle: [0] lektor i reszta, [1] czytanie stron - lekki silnik, więc dwa naraz (lektor i czytnik równolegle) ----------
        readonly Process[] _piperProcs = new Process[2];
        readonly string[] _piperKeys = new string[2];
        readonly SemaphoreSlim[] _piperLocks = { new SemaphoreSlim(1, 1), new SemaphoreSlim(1, 1) };
        // 🎬 pierwszeństwo: bieżąca kwestia lektora (film gra) przed czytaniem stron - wspólny silnik robi jedno nagranie naraz,
        //    a kwestia, która czeka za czytnikiem, znika z ekranu i lektor milknie; czytnik czeka na wolny silnik między zdaniami
        static readonly AsyncLocal<bool> _synthLive = new AsyncLocal<bool>();
        static int _synthLiveWaiting;
        static async Task EngineWait(SemaphoreSlim l)
        {
            if (_synthLive.Value) { Interlocked.Increment(ref _synthLiveWaiting); try { await l.WaitAsync(); } finally { Interlocked.Decrement(ref _synthLiveWaiting); } return; }
            for (int i = 0; i < 1000 && Volatile.Read(ref _synthLiveWaiting) > 0; i++) await Task.Delay(15);   // ustąp lektorowi (najwyżej 15 s)
            await l.WaitAsync();
            if (Volatile.Read(ref _synthLiveWaiting) > 0) { l.Release(); await EngineWait(l); }   // lektor przyszedł w tej chwili - jeszcze raz za nim
        }
        internal static string PiperOutOverride;   // folder lektora wybrany przez wlasciciela (np. ramdysk) - tam tez pliki robocze glosu
        static string PiperOutDir { get { return Path.Combine(string.IsNullOrEmpty(PiperOutOverride) ? Path.GetTempPath() : PiperOutOverride, "velivo-piper"); } }

        void StopPiperProcess()
        {
            for (int i = 0; i < 2; i++) StopPiperProcess(i);
        }

        void StopPiperProcess(int i)
        {
            try { if (_piperProcs[i] != null && !_piperProcs[i].HasExited) _piperProcs[i].Kill(); } catch (Exception) { }
            _piperProcs[i] = null; _piperKeys[i] = null;
        }

        async Task<string> PiperSynthesizeAsync(PiperVoice v, string text, double rate, int steps = -1)
        {
            if (v.St != null) return await SupertonicSynthesizeAsync(v, text, rate, steps < 0 ? _settings.SupertonicSteps : steps);   // -1 = czytanie stron
            if (v.Xt != null) return await XttsSynthesizeAsync(v, text);
            int slot = steps < 0 ? 1 : 0;   // -1 = czytanie stron - własny proces, nie czeka na lektora
            var plock = _piperLocks[slot];
            if (slot == 0) await EngineWait(plock); else await plock.WaitAsync();
            try
            {
                double lengthScale = Math.Max(0.4, Math.Min(2.0, 1.0 / Math.Max(0.5, rate)));
                string key = v.Id + "|" + lengthScale.ToString("0.00", CultureInfo.InvariantCulture);
                if (_piperProcs[slot] == null || _piperProcs[slot].HasExited || _piperKeys[slot] != key)
                {
                    StopPiperProcess(slot);
                    var outDir = slot == 1 ? Path.Combine(PiperOutDir, "czytnik") : PiperOutDir; Directory.CreateDirectory(outDir);   // osobny folder - dwa procesy nie nadpiszą sobie plików
                    var psi = new ProcessStartInfo(PiperExe)
                    {
                        UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
                        WorkingDirectory = Path.GetDirectoryName(PiperExe)
                    };
                    psi.ArgumentList.Add("--model"); psi.ArgumentList.Add(Path.Combine(PiperRoot, "voices", v.Id + ".onnx"));
                    psi.ArgumentList.Add("--output_dir"); psi.ArgumentList.Add(outDir);
                    psi.ArgumentList.Add("--length_scale"); psi.ArgumentList.Add(lengthScale.ToString("0.00", CultureInfo.InvariantCulture));
                    psi.ArgumentList.Add("--sentence_silence"); psi.ArgumentList.Add("0.15");
                    _piperProcs[slot] = Process.Start(psi);
                    _piperProcs[slot].ErrorDataReceived += (s, e) => { };
                    _piperProcs[slot].BeginErrorReadLine();
                    _piperKeys[slot] = key;
                }
                // jedna linia = jeden plik WAV; Piper wypisuje jego sciezke
                var line = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
                if (line.Length == 0) return null;
                await _piperProcs[slot].StandardInput.WriteLineAsync(line);
                await _piperProcs[slot].StandardInput.FlushAsync();
                var readTask = _piperProcs[slot].StandardOutput.ReadLineAsync();
                if (await Task.WhenAny(readTask, Task.Delay(30000)) != readTask) { StopPiperProcess(slot); return null; }
                var path = (readTask.Result ?? "").Trim();
                return File.Exists(path) ? path : null;
            }
            catch (System.ComponentModel.Win32Exception) when (!File.Exists(PiperExe)) { StopPiperProcess(slot); return null; }   // Piper właśnie odinstalowany - bez wpisu błędu
            catch (Exception ex) { App.LogError(ex); StopPiperProcess(slot); return null; }
            finally { plock.Release(); }
        }

        // ---------- odtwarzanie sterowane przez strone ----------
        MediaPlayer _piperPlayer;
        readonly HashSet<CoreWebView2> _piperDriven = new HashSet<CoreWebView2>();

        void SetPiperVolume(double v)
        {
            if (_piperPlayer != null) _piperPlayer.Volume = WpfVol(v);   // od razu, w trakcie zdania
        }

        // zmiana głosu w trakcie czytania: od razu, od bieżącego zdania - także przejście Windows ↔ Piper/Supertonic (tryb zewnętrzny na stronie)
        async Task ReadVoiceApply(CoreWebView2 core)
        {
            if (core == null) return;
            try
            {
                await PreparePiperReading(core);
                var vt = JsonSerializer.Serialize(ReadVoiceTag());
                await core.ExecuteScriptAsync("window.__velivoVoice=" + vt + ";window.__velivoRead && window.__velivoRead.config(" + Num(_settings.ReadRate) + "," + vt + "," + Num(_settings.ReadVolume) + ")");
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        // Wlacza tryb Piper na stronie (gdy wybrany glos Piper) i uruchamia petle odtwarzania. Zwraca false = czytaj systemowo.
        async Task<bool> PreparePiperReading(CoreWebView2 core)
        {
            var v = SelectedPiperVoice(ReadVoiceTag());
            if (v == null || core == null) { try { if (core != null) await core.ExecuteScriptAsync("window.__velivoRead && window.__velivoRead.setExternal(false)"); } catch (Exception) { } return false; }
            bool ok = await EnsurePiperAsync(v);   // pobieranie glosu (XTTS - wiele minut): karta mogla zostac zamknieta lub uspiona
            try { await core.ExecuteScriptAsync("window.__velivoRead && window.__velivoRead.setExternal(" + (ok ? "true" : "false") + ")"); }
            catch (Exception) { return false; }
            if (!ok) return false;
            if (!_piperDriven.Contains(core)) { _piperDriven.Add(core); _ = PiperDriveLoop(core); }
            return true;
        }

        sealed class PiperPending { public int seq { get; set; } public int i { get; set; } public string text { get; set; } public string next { get; set; } }

        async Task<JsonElement?> PiperState(CoreWebView2 core)
        {
            var raw = await core.ExecuteScriptAsync("window.__velivoRead ? window.__velivoRead.state() : ''");
            var str = JsonSerializer.Deserialize<string>(raw);
            if (string.IsNullOrEmpty(str)) return null;
            return JsonDocument.Parse(str).RootElement.Clone();
        }

        async Task PiperDriveLoop(CoreWebView2 core)
        {
            string cachedText = null; Task<string> cachedWav = null; PiperVoice cachedVoice = null;
            int idle = 0;
            try
            {
                while (true)
                {
                    await Task.Delay(80);
                    string raw;
                    try { raw = await core.ExecuteScriptAsync("window.__velivoRead ? window.__velivoRead.take() : 'X'"); }
                    catch (Exception) { break; }   // strona/okno zamkniete
                    var str = JsonSerializer.Deserialize<string>(raw);
                    if (str == "X") break;
                    if (string.IsNullOrEmpty(str)) { if (++idle == 25) LektorZnak(false); if (idle > 750) break; continue; }   // ~1 min bez czytania - konczymy; po 2 s ciszy Audio Balance znów wyrównuje
                    idle = 0; LektorZnak(true);   // 🗣 czyta lektor stron - Audio Balance nie wyrównuje głosu zdanie po zdaniu (falowanie), jak przy lektorze filmów
                    var p = JsonSerializer.Deserialize<PiperPending>(str);
                    var v = SelectedPiperVoice(ReadVoiceTag());
                    if (v == null) break;   // wybrano głos Windows - czyta strona (ReadVoiceApply wyłączył tryb zewnętrzny)

                    var wavTask = (cachedText == p.text && cachedWav != null && cachedVoice == v) ? cachedWav : PiperSynthesizeAsync(v, p.text, _settings.ReadRate);
                    var wav = await wavTask;
                    // nastepne zdanie liczymy w tle, gdy gra biezace
                    cachedText = p.next; cachedVoice = v; cachedWav = string.IsNullOrEmpty(p.next) ? null : PiperSynthesizeAsync(v, p.next, _settings.ReadRate);

                    JsonElement? st;
                    try { st = await PiperState(core); } catch (Exception) { break; }   // karta zamknieta w trakcie syntezy
                    if (st == null || !st.Value.GetProperty("active").GetBoolean() || st.Value.GetProperty("paused").GetBoolean() || st.Value.GetProperty("seq").GetInt32() != p.seq) continue;
                    if (wav == null) { await core.ExecuteScriptAsync("window.__velivoRead.done(" + p.seq + ")"); continue; }

                    var ended = new TaskCompletionSource<bool>();
                    var player = new MediaPlayer { Volume = WpfVol(_settings.ReadVolume) };
                    _piperPlayer = player;
                    player.MediaEnded += (s, e) => ended.TrySetResult(true);
                    player.MediaFailed += (s, e) => ended.TrySetResult(false);
                    player.Open(new Uri(wav));
                    player.Play();
                    bool interrupted = false;
                    while (!ended.Task.IsCompleted)
                    {
                        await Task.WhenAny(ended.Task, Task.Delay(150)); LektorZnak(true);   // znak odświeżany (Audio Balance kasuje go po 40 s bez przerwy)
                        if (ended.Task.IsCompleted) break;
                        JsonElement? s2;
                        try { s2 = await PiperState(core); } catch (Exception) { s2 = null; }
                        if (s2 == null || !s2.Value.GetProperty("active").GetBoolean() || s2.Value.GetProperty("paused").GetBoolean() || s2.Value.GetProperty("seq").GetInt32() != p.seq)
                        { interrupted = true; break; }
                    }
                    player.Stop(); player.Close();
                    if (_piperPlayer == player) _piperPlayer = null;
                    try { File.Delete(wav); } catch (Exception) { }
                    if (!interrupted) await core.ExecuteScriptAsync("window.__velivoRead && window.__velivoRead.done(" + p.seq + ")");
                }
            }
            catch (Exception ex) { App.LogError(ex); }
            finally
            {
                _piperDriven.Remove(core);
                LektorZnak(false);
                if (_piperPlayer != null) { try { _piperPlayer.Stop(); _piperPlayer.Close(); } catch (Exception) { } _piperPlayer = null; }
            }
        }
    }
}
