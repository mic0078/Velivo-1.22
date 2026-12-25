using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🤝 Velivo Procesor, gdy działa, prowadzi priorytety programów i grę (właściciel 2026-12-24: „niech steruje w zgodzie z Velivo Procesor”). Orbit nie rusza tego, co on ustawił, i schodzi z pierwszeństwa, gdy Procesor rozpozna grę - także w oknie bez ramki
    static class ZProcesorem
    {
        // kopia z uprawnieniami administratora nie wpuszcza zwykłego programu, ale to też znaczy, że działa
        static bool Jest(string nazwa) { try { bool jest = Mutex.TryOpenExisting(nazwa, out var m); m?.Dispose(); return jest; } catch (UnauthorizedAccessException) { return true; } }
        internal static bool Dziala => Jest(@"Local\VelivoProcesor");
        internal static bool Gra => Jest(@"Local\Velivo.Gra");
    }

    // 🧠 podgląd na żywo: co własne, lekkie AI Orbita teraz robi i dlaczego (właściciel 2026-12-24: „podgląd, jak steruje”). Liczy tylko, gdy jest otwarty; zatrzymuje się razem z nim
    sealed partial class Okno
    {
        void JakMysli()
        {
            var ja = Process.GetCurrentProcess(); var bylo = ja.TotalProcessorTime; var czas = Stopwatch.StartNew(); double zuzycie = -1; var t = Pytanie(CoRobi(zuzycie), Tr("Rozumiem"), () => { }, true, 640, 0.033);
            var z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; z.Tick += Dziennik.Pewnie(() =>
            {
                if (zamyka || !t.IsVisible) { z.Stop(); ja.Dispose(); return; } ja.Refresh(); var teraz = ja.TotalProcessorTime; double p = (teraz - bylo).TotalSeconds / czas.Elapsed.TotalSeconds / Environment.ProcessorCount * 100; bylo = teraz; czas.Restart(); zuzycie = zuzycie < 0 ? p : zuzycie * 0.6 + p * 0.4;
                var n = CoRobi(zuzycie); if (t.Text != n) t.Text = n;
            }); z.Start();
        }
        internal string CoRobi(double zuzycie)
        {
            var l = new List<string>(); int gra = Podklad.Teraz; bool muz = gra != Podklad.Bez && !U.PodkladStoi, nasz = Array.IndexOf(Podklad.Nasze, gra) >= 0;
            string m = !muz ? Tr("cisza") : NazwaDzwieku(gra, U.PodkladPlik); if (muz && nasz && U.PodkladLosowo) { var w = nauka.WagiMuzyki(DateTime.Now); var lub = w == null ? new List<int>() : Podklad.Nasze.Where(i => i != gra && w[i] > 1.2).OrderByDescending(i => w[i]).Take(2).ToList(); m += lub.Count > 0 ? Tr(". O tej porze lubisz też: ") + string.Join(", ", lub.Select(i => Tr(Podklad.Nazwy[i]))) : Tr(". Następny utwór wylosuje"); }
            l.Add(Tr("Muzyka: ") + m);
            double s = Podklad.Przesuniecie(gra), don = s - (Podklad.Przesuniecie(gra, false)); l.Add(Tr("Ton do relaksu: ") + (!U.TonGra ? Tr("wyłączony") : U.TonStoi ? Tr("zatrzymany") : Tr(Podklad.Tony[U.TonTla]) + (nasz && muz ? Math.Abs(don) < 0.05 ? Tr(". Pasuje do utworu bez zmian") : Tr(". Utwór dostrojony do niego o ") + don.ToString("+0.0;-0.0") + Tr(" półtonu") : "")));
            l.Add(Tr("Odgłosy: ") + (Math.Abs(Dzwiek.Ton) < 0.05 ? Tr("w swojej tonacji") : Tr("przestrojone do muzyki o ") + Dzwiek.Ton.ToString("+0.0;-0.0") + Tr(" półtonu")));
            l.Add(Tr("Podpowiedzi: ") + (nauka.Wylaczona ? Tr("uczenie się jest wyłączone") : Tr("znam Twoje rzeczy: ") + nauka.Rzeczy.Count + Tr(", pod zegarem teraz: ") + (podsuniete == "" ? 0 : podsuniete.Split('|').Length)));
            l.Add(Tr("Ruch: ") + Tr(U.BezAnimacji ? "animacje wyłączone w Ustawieniach" : !System.Windows.SystemParameters.ClientAreaAnimation ? "animacje wyłączone w Windows" : U.RuchStoi ? "animacje zatrzymane błyskawicą" : "animacje włączone") + (U.Kokpit == 0 ? "" : Tr(U.KokpitBezRuchu ? ", kokpit spokojny" : ", kokpit żywy")));
            if (WspolnyTakt || WidacKokpit && !KokpitStoi) l.Add(Tr("Grafika: rysuję ok. ") + Math.Round(1000 / OdstepKlatek) + Tr(" klatek na sekundę") + (Pomiary.GpuNasz < 0 ? "" : Tr(", biorę ") + Math.Round(Pomiary.GpuNasz) + "%" + (tempo.Stopien == 0 ? "" : Tr(TloStoi ? ". Tło na razie stoi, żeby karta odpoczęła" : ". Zwolniłem, żeby karta odpoczęła"))));
            int spi = Usypianie.Ile; l.Add("Windows: " + (spi > 0 ? Tr("zbędne programy śpią w tle: ") + spi : U.Usypia ? Tr("nic nie trzeba usypiać") : Tr("pracuje jak zwykle")));
            bool proc = ZProcesorem.Dziala, graTeraz = ZProcesorem.Gra; l.Add(Tr("Pierwszeństwo: ") + (graTeraz ? Tr("ustępuję grze") : Waznosc.Wazny ? Tr("Orbit przed zwykłymi programami") : Tr("na równi z innymi")));
            l.Add("Velivo Procesor: " + Tr(proc ? "działa, nie ruszam tego, co on ustawił" : "nie jest uruchomiony, radzę sobie bez niego"));
            if (zuzycie >= 0) l.Add(Tr("Orbit zużywa teraz: ") + zuzycie.ToString(zuzycie < 10 ? "0.0" : "0") + Tr("% procesora"));
            return Tr("Jak myśli Orbit") + "\n\n" + string.Join("\n", l);
        }
    }
}
