using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Whisper.net;

namespace VelivoAsystent
{
    // 🎙 Whisper na komputerze (whisper.cpp przez Whisper.net, MIT): całe zdania, dowolne słowa, lepiej przy niewyraźnej wymowie (właściciel 2026-12-22: „jak Alexa”).
    // Bez chmury - nic nie wysyła. Model (small, 8-bit, ok. 260 MB) pobierany raz, tylko gdy właściciel zgodził się przy instalacji (HKCU\Software\Velivo\Asystent\whisper=1).
    // Do czasu pobrania - model mowy Vosk jak dotąd.
    static class Rozumienie
    {
        const string Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q8_0.bin";
        static string Plik => Path.Combine(Mowa.Folder, "whisper-small-q8.bin");
        static WhisperFactory fabryka; static bool laduje;
        static readonly object blok = new object();
        internal static bool Gotowy => fabryka != null;

        internal static bool Chce
        {
            get { try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) return (r?.GetValue("whisper") as string) == "1"; } catch (Exception) { return false; } }
        }

        internal static async Task Laduj(Action<string> info)
        {
            if (laduje || fabryka != null || !Chce) return; laduje = true;
            try
            {
                await Pobierz(Url, Plik, Jezyk.T("Pobieram lepsze rozumienie mowy (Whisper): "), info).ConfigureAwait(false);
                var fb = WhisperFactory.FromPath(Plik);
                lock (blok) fabryka = fb;
                info?.Invoke(null);
                Mowa.Dziennik("whisper: gotowy");
            }
            catch (Exception ex) { Mowa.Dziennik("whisper: " + ex.Message); info?.Invoke(Jezyk.T("Lepsze rozumienie mowy niedostępne: ") + ex.Message); }
            finally { laduje = false; }
        }

        // pobranie raz do folderu Asystenta (.part, sprawdzenie długości, potem podmiana) - wspólne dla Whispera i rozumienia zdań
        internal static async Task Pobierz(string url, string plik, string napis, Action<string> info)
        {
            if (File.Exists(plik)) return;
            Directory.CreateDirectory(Mowa.Folder);
            var part = plik + ".part";
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            using (var h = new HttpClient { Timeout = TimeSpan.FromMinutes(90) })
            using (var odp = await h.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                odp.EnsureSuccessStatusCode();
                long cal = odp.Content.Headers.ContentLength ?? 0, ile = 0; int ostP = -1;
                using (var z = await odp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var f = File.Create(part))
                {
                    var buf = new byte[81920]; int n;
                    while ((n = await z.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                    {
                        f.Write(buf, 0, n); ile += n;
                        int p = cal > 0 ? (int)(ile * 100 / cal) : -1;
                        if (p != ostP && p >= 0 && p % 10 == 0) { ostP = p; info?.Invoke(napis + p + " %"); }
                    }
                }
                if (cal > 0 && new FileInfo(part).Length != cal) throw new IOException(Jezyk.T("pobieranie przerwane"));
            }
            if (File.Exists(plik)) File.Delete(plik);
            File.Move(part, plik);
        }

        // tekst z nagrania polecenia (16 kHz, mono); podpowiedź słów poleceń i stron - Whisper częściej trafia w nie przy niewyraźnej wymowie
        internal static async Task<string> Tekst(short[] pcm)
        {
            WhisperFactory fb; lock (blok) fb = fabryka; if (fb == null || pcm == null) return null;
            var f = new float[pcm.Length]; for (int i = 0; i < pcm.Length; i++) f[i] = pcm[i] / 32768f;
            var sb = new StringBuilder();
            // krótkie polecenie: Whisper liczy tylko długość nagrania zamiast zawsze 30 s - w próbie 5,4 s → 0,9 s przy tym samym tekście
            using (var pr = fb.CreateBuilder().WithThreads(Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2))).WithAudioContextSize(Math.Min(1500, pcm.Length / 320 + 128)).WithNoContext().WithSingleSegment().WithLanguage(Jezyk.En ? "en" : "pl").WithPrompt(Jezyk.En ? "Velivo. Sugar, film, channel, mail, website, call, read, magnifier, help." : "Velivo. Cukier, film, kanał, poczta, strona onet.pl, wp.pl, zadzwoń, przeczytaj, lupa, pomoc.").Build())
                await foreach (var s in pr.ProcessAsync(f)) sb.Append(s.Text);
            return sb.ToString().Trim().TrimEnd('.', '!', '?').Trim();
        }
    }
}
