using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LLama;
using LLama.Common;
using LLama.Native;

namespace VelivoAsystent
{
    // 🧠 rozumienie zdań (właściciel 2026-12-22: „sztuczna inteligencja, ma się uczyć mnie rozpoznawać”, wybór: na komputerze).
    // Mały model językowy (Qwen2.5 3B, 4-bit, llama.cpp przez LLamaSharp, licencje Apache 2.0 / MIT) zamienia dowolne zdanie na jedno polecenie Asystenta.
    // Bez chmury - nic nie wysyła. Pobierany raz razem z Whisperem (ta sama zgoda przy instalacji). Uczy się: Twoje nauczone polecenia są w każdym pytaniu jako przykłady.
    // Szybkość: długa lista poleceń jest czytana raz po starcie (Rozgrzej) i zostaje w pamięci modelu; przy zdaniu liczone jest tylko to zdanie i odpowiedź.
    // (Pierwsza wersja czytała listę przy każdym zdaniu - 69 s w próbie, u właściciela wyglądało jak „nic nie robi”.)
    static class Mysl
    {
        const string Url = "https://huggingface.co/Qwen/Qwen2.5-3B-Instruct-GGUF/resolve/main/qwen2.5-3b-instruct-q4_k_m.gguf";
        static string Plik => Path.Combine(Mowa.Folder, "mysl-qwen2.5-3b-q4.gguf");
        static readonly SemaphoreSlim blok = new SemaphoreSlim(1, 1);
        static LLamaWeights wagi; static LLamaContext ctx; static bool pobiera;
        static List<LLamaToken> wPamieci = new List<LLamaToken>();   // co model już przeczytał - wspólny początek nie jest liczony drugi raz
        internal static bool Gotowy { get; private set; }

        // po starcie i po pobraniu: model do pamięci i lista poleceń przeczytana z góry; do tego czasu Asystent działa na słowach kluczowych
        internal static async Task Rozgrzej(IEnumerable<(string fraza, string polecenie)> nauczone)
        {
            if (Gotowy || !File.Exists(Plik)) return;
            await blok.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Gotowy) return;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var param = new ModelParams(Plik) { ContextSize = 3072, BatchSize = 512, GpuLayerCount = 0, Threads = Math.Max(2, Environment.ProcessorCount / 2) };
                wagi = LLamaWeights.LoadFromFile(param); ctx = wagi.CreateContext(param);
                Licz(Poczatek(nauczone), 0, DateTime.MaxValue);
                Gotowy = true;
                Mowa.Dziennik("mysl: gotowa po " + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s");
            }
            catch (Exception e) { Mowa.Dziennik("mysl: " + e.Message); }
            finally { blok.Release(); }
        }

        internal static async Task Pobierz(Action<string> info)
        {
            if (pobiera || File.Exists(Plik) || !Rozumienie.Chce) return; pobiera = true;
            try { await Rozumienie.Pobierz(Url, Plik, Jezyk.T("Pobieram rozumienie zdań (sztuczna inteligencja): "), info).ConfigureAwait(false); info?.Invoke(null); Mowa.Dziennik("mysl: pobrany"); }
            catch (Exception ex) { Mowa.Dziennik("mysl: " + ex.Message); info?.Invoke(Jezyk.T("Rozumienie zdań niedostępne: ") + ex.Message); }
            finally { pobiera = false; }
        }

        // polecenia, które Asystent umie wykonać: nazwa dla modelu → zwykłe zdanie dla Polecenia.Wykonaj
        static readonly (string a, string zdanie, string opis)[] Akcje =
        {
            ("tv", "kanał {0}", "włącz kanał telewizji, X = nazwa kanału"),
            ("film", "film {0}", "włącz film, X = tytuł"),
            ("muzyka", "muzyka", "muzyka"),
            ("internet", "internet", "otwórz przeglądarkę / internet bez adresu"),
            ("strona", "strona {0}", "otwórz stronę internetową, X = adres lub nazwa"),
            ("folder", "otwórz folder {0}", "otwórz folder na dysku, X = nazwa"),
            ("aplikacja", "uruchom {0}", "uruchom program lub aplikację, X = nazwa"),
            ("cukier", "cukier", "poziom cukru / glukozy"),
            ("przypomnienia", "przypomnienia", "przypomnienia, leki, terminy"),
            ("poczta", "poczta", "poczta, e-maile"),
            ("ostatni_list", "pokaż ostatni list", "pokaż ostatni e-mail"),
            ("rozmowy", "rozmowy", "komunikator, wiadomości"),
            ("zadzwon", "zadzwoń {0}", "zadzwoń do osoby, X = imię"),
            ("wideo", "zadzwoń wideo {0}", "rozmowa wideo z osobą, X = imię"),
            ("czytaj", "przeczytaj", "przeczytaj tekst z ekranu"),
            ("lupa", "lupa", "włącz lupę"), ("lupa_wieksza", "lupa większa", "powiększ"), ("lupa_mniejsza", "lupa mniejsza", "pomniejsz"), ("lupa_zamknij", "zamknij lupę", "wyłącz lupę"),
            ("pauza", "pauza", "zatrzymaj odtwarzanie na chwilę"), ("dalej", "dalej", "wznów odtwarzanie"),
            ("nastepny", "następny", "następny kanał / utwór"), ("poprzedni", "poprzedni", "poprzedni kanał / utwór"),
            ("glosniej", "głośniej", "głośniej"), ("ciszej", "ciszej", "ciszej"), ("stop", "zatrzymaj", "zatrzymaj odtwarzanie"), ("co_leci", "co leci", "co teraz gra"),
            ("pulpit", "pulpit", "pokaż pulpit"), ("panel", "panel sterowania", "panel sterowania"), ("ustawienia_windows", "ustawienia windows", "ustawienia Windows"),
            ("pliki", "moje pliki", "eksplorator plików, dokumenty"), ("ustawienia", "ustawienia", "ustawienia Asystenta"),
            ("godzina", "która godzina", "która godzina"), ("data", "jaki dzień", "jaki dziś dzień"),
            ("narrator", "narrator", "Narrator Windows"),
            ("powtorz", "powtórz", "powtórz ostatnią odpowiedź"), ("wolniej", "wolniej", "czytaj wolniej"), ("szybciej", "szybciej", "czytaj szybciej"),
            ("wylacz_komputer", "wyłącz komputer", "wyłącz komputer"),
        };

        // zdanie → zwykłe polecenie Asystenta; null = rozmowa z kimś albo nic nie pasuje (Asystent milczy albo pyta, czego nauczyć)
        internal static async Task<string> Polecenie(string zdanie, IEnumerable<(string fraza, string polecenie)> nauczone)
        {
            if (!Gotowy || string.IsNullOrWhiteSpace(zdanie)) return null;
            await blok.WaitAsync().ConfigureAwait(false);
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var odp = await Task.Run(() => Licz(Poczatek(nauczone) + "<|im_start|>user\n" + zdanie.Replace("<|", "") + "<|im_end|>\n<|im_start|>assistant\n", 24, DateTime.UtcNow.AddSeconds(10))).ConfigureAwait(false);
                Mowa.Dziennik("mysl: „" + zdanie + "” → " + odp + " (" + sw.ElapsedMilliseconds + " ms)");
                return NaZdanie(odp, nauczone);
            }
            catch (Exception e) { Mowa.Dziennik("mysl: " + e.Message); return null; }
            finally { blok.Release(); }
        }

        // liczy tylko to, czego model jeszcze nie przeczytał, potem najwyżej „ile” słów odpowiedzi do końca linii (zawsze najpewniejsze słowo - ta sama odpowiedź na to samo zdanie)
        static string Licz(string tekst, int ile, DateTime doKiedy)
        {
            var nowe = ctx.Tokenize(tekst, false, true).ToList();
            int wsp = 0; while (wsp < nowe.Count - 1 && wsp < wPamieci.Count && nowe[wsp].Equals(wPamieci[wsp])) wsp++;
            ctx.NativeHandle.KvCacheRemove((LLamaSeqId)0, wsp, -1); wPamieci.RemoveRange(wsp, wPamieci.Count - wsp);
            var paczka = new LLamaBatch(); int ost = 0;
            for (int i = wsp; i < nowe.Count;)
            {
                paczka.Clear();
                for (int k = 0; k < 256 && i < nowe.Count; k++, i++) { ost = paczka.Add(nowe[i], i, (LLamaSeqId)0, i == nowe.Count - 1); wPamieci.Add(nowe[i]); }
                Dekoduj(paczka);
            }
            var tekstOdp = new StreamingTokenDecoder(ctx); var sb = new StringBuilder();
            for (int n = 0; n < ile && DateTime.UtcNow < doKiedy; n++)
            {
                var l = ctx.NativeHandle.GetLogitsIth(ost); int naj = 0; for (int k = 1; k < l.Length; k++) if (l[k] > l[naj]) naj = k;
                var t = (LLamaToken)naj; if (t.IsEndOfGeneration(wagi.NativeHandle)) break;
                tekstOdp.Add(t); sb.Append(tekstOdp.Read()); if (sb.ToString().TrimStart().Contains("\n")) break;
                paczka.Clear(); ost = paczka.Add(t, wPamieci.Count, (LLamaSeqId)0, true); wPamieci.Add(t); Dekoduj(paczka);
            }
            return sb.ToString().Trim();
        }

        static void Dekoduj(LLamaBatch p)
        {
            var w = ctx.Decode(p); if (w == DecodeResult.Ok) return;
            ctx.NativeHandle.KvCacheClear(); wPamieci.Clear(); throw new InvalidOperationException("llama: " + w);   // następne zdanie liczy wszystko od nowa
        }

        static string Poczatek(IEnumerable<(string fraza, string polecenie)> nauczone)
        {
            var s = new StringBuilder();
            s.Append("<|im_start|>system\nJesteś Velivo, asystentem głosowym dla osoby starszej lub niepełnosprawnej. Zdanie pochodzi z rozpoznawania mowy - może mieć błędy i niewyraźne słowa (uszkodzona wymowa). ");
            s.Append("Odpowiedz JEDNĄ linią w postaci AKCJA albo AKCJA|X. Gdy zdanie nie jest poleceniem dla asystenta (rozmowa z kimś, telewizja w tle), odpowiedz: nic.\nAKCJE:\n");
            foreach (var a in Akcje) s.Append(a.a).Append(a.zdanie.Contains("{0}") ? "|X" : "").Append(" - ").Append(a.opis).Append('\n');
            s.Append("Przykłady: \"chcę obejrzeć tvn24\" → tv|TVN24; \"puść mi jakiś film szczęki\" → film|Szczęki; \"ile mam cukru\" → cukier; \"otwórz mi onet\" → strona|onet.pl; \"włącz kalkulator\" → aplikacja|Kalkulator; \"zrób głośniej\" → glosniej; \"pokaż mi pulpit\" → pulpit; \"co mam dziś wziąć\" → przypomnienia; \"włącz wiadomości na polsacie\" → tv|Polsat; \"a ty co dziś robisz\" → nic; \"ten film był słaby\" → nic.\n");
            var l = nauczone?.Take(40).ToList() ?? new List<(string, string)>();
            if (l.Count > 0)
            {
                s.Append("moje|N - polecenie nauczone przez użytkownika, N = numer z listy. Nauczone (ważniejsze od reszty):\n");
                for (int i = 0; i < l.Count; i++) s.Append(i + 1).Append(". \"").Append(l[i].Item1).Append("\" znaczy: ").Append(l[i].Item2).Append('\n');
            }
            s.Append("<|im_end|>\n");
            return s.ToString();
        }

        static string NaZdanie(string odp, IEnumerable<(string fraza, string polecenie)> nauczone)
        {
            var c = odp.Split('|'); var a = c[0].Trim().ToLowerInvariant(); var x = c.Length > 1 ? c[1].Trim() : "";
            if (a == "moje") { var l = nauczone?.Take(40).ToList(); return l != null && int.TryParse(x, out int n) && n >= 1 && n <= l.Count ? l[n - 1].Item2 : null; }
            foreach (var k in Akcje)
                if (k.a == a) return k.zdanie.Contains("{0}") ? (x.Length == 0 ? null : string.Format(k.zdanie, x)) : k.zdanie;
            return null;   // „nic” albo coś spoza listy
        }
    }
}
