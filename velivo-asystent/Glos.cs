using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Velivo.SupertonicTts;

namespace VelivoAsystent
{
    // 🔊 głos Velivo (Supertonic F1–F5 / M1–M5, te same co czytnik Velivo; domyślnie F1) - model we wspólnym folderze danych Velivo (Velivo, Odtwarzacz i Asystent pobierają go raz);
    // gdy go jeszcze nie ma: pobiera się sam w tle, a do tego czasu odpowiada głos Windows
    static class Glos
    {
        const string Baza = "https://huggingface.co/supertone-oss-archive/supertonic-3/resolve/aafc6e32416a594460b32413efc49d7fe4ce6d46/";   // wersja przypięta jak w Velivo
        static readonly string[] Model = { "onnx/duration_predictor.onnx", "onnx/text_encoder.onnx", "onnx/vector_estimator.onnx", "onnx/vocoder.onnx", "onnx/tts.json", "onnx/unicode_indexer.json" };
        internal static readonly string[] Glosy = { "F1", "F2", "F3", "F4", "F5", "M1", "M2", "M3", "M4", "M5" };   // te same głosy co w Velivo
        static TextToSpeech tts; static readonly Dictionary<string, Style> style = new Dictionary<string, Style>(); static WaveOutEvent wyj; static bool pobiera;
        static readonly SemaphoreSlim jeden = new SemaphoreSlim(1, 1);
        internal static volatile bool Mowi;
        internal static event Action Zmiana;

        // folder wspólnych danych Velivo jak VelivoData.Root: dawny folder, potem zapisany w spisie Velivo, potem obecny
        internal static string FolderDanych()
        {
            var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var stary = Path.Combine(lad, "Przegladarka"); if (Directory.Exists(stary)) return stary;
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo")) if (k?.GetValue("Dane") is string d && Directory.Exists(d)) return d; } catch (Exception) { }
            return Path.Combine(lad, "Velivo", "Dane");
        }
        static string Sciezka(string rel) => Path.Combine(FolderDanych(), "Supertonic", rel.Replace('/', Path.DirectorySeparatorChar));
        static string[] Pliki(string st) => Model.Concat(new[] { "voice_styles/" + st + ".json" }).ToArray();
        internal static bool Jest(string st) => Pliki(st).All(f => File.Exists(Sciezka(f)));

        // model raz (~400 MB) i styl wybranego głosu (mały plik) - pobiera tylko to, czego brakuje
        internal static void Pobierz(string st)
        {
            if (Jest(st) || pobiera) return; pobiera = true;
            Task.Run(async () =>
            {
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                    using (var h = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
                    {
                        h.DefaultRequestHeaders.UserAgent.ParseAdd("Velivo");
                        foreach (var rel in Pliki(st))
                        {
                            var cel = Sciezka(rel); if (File.Exists(cel)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(cel));
                            var tmp = cel + ".part";
                            using (var odp = await h.GetAsync(Baza + rel + "?download=true", HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                            {
                                odp.EnsureSuccessStatusCode();
                                using (var z = await odp.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var f = File.Create(tmp)) await z.CopyToAsync(f).ConfigureAwait(false);
                            }
                            File.Move(tmp, cel);
                        }
                    }
                    Mowa.Dziennik("głos Velivo " + st + " pobrany");
                }
                catch (Exception ex) { Mowa.Dziennik("głos Velivo: pobieranie nieudane – " + ex.Message + " (do tego czasu głos Windows)"); }
                finally { pobiera = false; }
            });
        }

        // true = mówi głosem Velivo; false = głosu Velivo jeszcze nie ma (wołający mówi głosem Windows)
        static int wersja;   // każde nowe mówienie i Stop() unieważnia poprzednie czytanie (długi tekst przerywa się od razu)

        // długi tekst zdanie po zdaniu: następne zdanie liczy się, gdy poprzednie gra - bez przerw i bez czekania na cały tekst
        internal static bool Powiedz(string tekst, bool en, string st, float tempo)
        {
            if (!Jest(st)) { Pobierz(st); return false; }
            var zdania = Zdania(tekst); if (zdania.Count == 0) return true;
            Stop(); int moja = ++wersja;
            Task.Run(async () =>
            {
                await jeden.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (tts == null) tts = Helper.LoadTextToSpeech(Sciezka("onnx"), false);
                    if (!style.TryGetValue(st, out var styl)) style[st] = styl = Helper.LoadVoiceStyle(new List<string> { Sciezka("voice_styles/" + st + ".json") });
                    float[] Licz(string z) => tts.Call(z, en ? "en" : "pl", styl, 5, tempo, 0.2f).wav;   // 5 kroków - procesor, jak Velivo bez karty
                    var nast = Task.Run(() => Licz(zdania[0]));
                    for (int k = 0; k < zdania.Count && moja == wersja; k++)
                    {
                        var wav = await nast.ConfigureAwait(false);
                        if (k + 1 < zdania.Count) { var z = zdania[k + 1]; nast = Task.Run(() => Licz(z)); }
                        if (moja != wersja) break;
                        var bajty = new byte[wav.Length * 4]; Buffer.BlockCopy(wav, 0, bajty, 0, bajty.Length);
                        var koniec = new SemaphoreSlim(0, 1);
                        using (var w = new WaveOutEvent())
                        {
                            w.Init(new RawSourceWaveStream(new MemoryStream(bajty), WaveFormat.CreateIeeeFloatWaveFormat(tts.SampleRate, 1)));
                            w.PlaybackStopped += (s, e) => koniec.Release();
                            wyj = w; Mowi = true; Zmiana?.Invoke(); w.Play();
                            await koniec.WaitAsync().ConfigureAwait(false);
                        }
                    }
                }
                catch (Exception ex) { tts = null; Mowa.Dziennik("głos Velivo: " + ex.Message); }
                finally { Mowi = false; Zmiana?.Invoke(); jeden.Release(); }
            });
            return true;
        }

        // zdania do ~250 znaków (dłuższe dzielone na przecinkach / odstępach); bez kropki na końcu model ucina ostatnie słowo (jak w Velivo)
        static List<string> Zdania(string tekst)
        {
            var l = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches((tekst ?? "").Replace('\r', ' ').Replace('\n', ' '), @"[^.!?…]+[.!?…]*"))
            {
                var z = m.Value.Trim();
                while (z.Length > 250) { int c = z.LastIndexOfAny(new[] { ',', ';', ' ' }, 250); if (c < 80) c = 250; l.Add(z.Substring(0, c).Trim()); z = z.Substring(c).TrimStart(',', ';', ' '); }
                if (z.Length > 0) l.Add(z);
            }
            for (int i = 0; i < l.Count; i++) if (char.IsLetterOrDigit(l[i][l[i].Length - 1])) l[i] += ".";
            return l;
        }

        internal static void Stop() { wersja++; try { wyj?.Stop(); } catch (Exception) { } }
    }
}
