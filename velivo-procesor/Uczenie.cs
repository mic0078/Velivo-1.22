using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace VelivoProcesor
{
    // 🤖 Głosowanie (Ensemble) i przewidywanie (Prediction) - wnioski z CPU Manager v40, w najlżejszej postaci:
    // kilka „głosów” proponuje tryb, każdy ma trafność liczoną ze skutków (co naprawdę było potrzebne chwilę później),
    // wygrywa suma trafności; przy remisie cichszy, Turbo tylko przy wyraźnej przewadze. Same tablice liczb - bez kosztu.
    sealed partial class Silnik
    {
        const int GQ = 0, GProg = 1, GTrend = 2, GPora = 3, GSi = 4, GLiczba = 5;
        static readonly string[] GNazwy = { Tr("nauka skutków"), Tr("profil programu"), "przewidywanie", Tr("pora dnia"), Tr("SI (LinUCB)") };
        readonly double[] trafnosc = { 0.6, 0.6, 0.5, 0.4, 0.6 };
        readonly int[] ostGlos = { -1, -1, -1, -1, -1 };
        // 🧠 SI (Si.cs): bandyta kontekstowy LinUCB - głosuje po 5 min nauki; uczy się co sekundę skutkiem trybu, który działał w poprzedniej sekundzie
        readonly Si si = new Si(); double[] siX;
        // przewidywanie: ostatnie 30 s obciążenia + średnia dla godziny i dnia tygodnia
        readonly double[] bufor = new double[30]; int bufPos, bufN;
        readonly double[,] tydzien = new double[7, 24]; readonly int[,] tydzienN = new int[7, 24];
        static string GlosyFile => Path.Combine(Dir, "glosy.txt");
        bool glosyWczytane;

        double Przewiduj(double cpu)
        {   // za ok. 5 s: średnia z ostatnich 10 s + trend (nachylenie z 30 s)
            bufor[bufPos] = cpu; bufPos = (bufPos + 1) % bufor.Length; if (bufN < bufor.Length) bufN++;
            var d = DateTime.Now; int dt = (int)d.DayOfWeek, h = d.Hour; int n = Math.Min(++tydzienN[dt, h], 3600); tydzien[dt, h] += (cpu - tydzien[dt, h]) / n;
            if (bufN < 10) return cpu;
            double s10 = 0; for (int i = 1; i <= 10; i++) s10 += bufor[(bufPos - i + bufor.Length) % bufor.Length];
            double stare = bufor[(bufPos - bufN + bufor.Length) % bufor.Length];
            double nach = (bufor[(bufPos - 1 + bufor.Length) % bufor.Length] - stare) / Math.Max(1, bufN - 1);
            return Math.Max(0, Math.Min(100, s10 / 10 + nach * 5));
        }
        readonly double[] wynik = new double[3]; double ostPrz; public int Glosow; public bool ZAi;   // do paska decyzji: ile głosów ma zdanie, czy decydowało AI   // bez nowych obiektów co sekundę
        // opis słowami - tylko gdy głosowanie decyduje
        string GlosOpis(string prog, Tryb w)
        {
            var za = "";
            for (int i = 0; i < GLiczba; i++) if (ostGlos[i] == (int)w) za += (za.Length > 0 ? ", " : "") + GNazwy[i] + " " + (trafnosc[i] * 100).ToString("0") + "%";
            return (string.IsNullOrEmpty(prog) ? "" : prog + " – ") + Tr("głosowanie: ") + Nazwa(w) + " (" + za + Tr("; przewiduję ") + ostPrz.ToString("0") + " %).";
        }
        // próg z histerezą (jak termostat): zmiana głosu dopiero 4 punkty za progiem - obciążenie krążące wokół progu nie przełącza trybu co chwilę
        int Prog(double cpu, int bylo)
        {
            const double H = 4;
            int teraz = cpu > ProgWysoki ? 2 : cpu < ProgNiski ? 0 : 1;
            if (bylo < 0 || teraz == bylo) return teraz;
            if (bylo == 0 && teraz == 1 && cpu < ProgNiski + H) return 0;
            if (bylo == 1 && teraz == 0 && cpu > ProgNiski - H) return 1;
            if (bylo == 2 && teraz == 1 && cpu > ProgWysoki - H) return 2;
            if (bylo == 1 && teraz == 2 && cpu < ProgWysoki + H) return 1;
            return teraz;
        }

        // głosowanie; null = żaden głos nie ma zdania
        Tryb? Glosuj(Pomiar p)
        {
            if (!glosyWczytane) { glosyWczytane = true; WczytajGlosy(); }
            // ⚖ trafność poprzednich głosów ze skutku
            // trafność tą samą miarą co nauka (skutek, nie próg obciążenia): przycięcie - trafne Turbo, cichsze błędne; bez przycięcia - najcichszy wystarczający najlepszy,
            // Zrównoważony prawie tak samo dobry, Turbo bez potrzeby (małe obciążenie) błędne
            bool lag = p.Lag || p.Cpu > 90;   // procesor pełny (budowa w tle) = potrzeba mocy, jak przycięcie
            for (int i = 0; i < GLiczba; i++)
                if (ostGlos[i] >= 0)
                {
                    int g = ostGlos[i]; double ok = lag ? (g == 2 ? 1 : g == 1 ? 0.3 : 0) : (g == 0 ? 1 : g == 1 ? 0.7 : p.Cpu < 30 ? 0 : 0.5);
                    trafnosc[i] += (ok - trafnosc[i]) * 0.01;
                }
            double prz = Przewiduj(p.Cpu);
            UczSi(p);
            var d = DateTime.Now;
            ostGlos[GQ] = Oceniony(p.Program, out var q) ? (int)q : -1;
            ostGlos[GProg] = ZnanyProgram(p.Program, out var v) && v.N >= 30 ? (int)Wyuczony(v) : -1;
            ostGlos[GTrend] = bufN >= 10 ? Prog(prz, ostGlos[GTrend]) : -1;
            ostGlos[GSi] = si.Razem >= 300 ? si.Wybierz(siX) : -1;
            ostGlos[GPora] = tydzienN[(int)d.DayOfWeek, d.Hour] > 600 ? Prog(tydzien[(int)d.DayOfWeek, d.Hour], ostGlos[GPora]) : -1;
            Array.Clear(wynik, 0, 3); int glosow = 0, naTurbo = 0;
            for (int i = 0; i < GLiczba; i++) if (ostGlos[i] >= 0) { wynik[ostGlos[i]] += trafnosc[i]; glosow++; if (ostGlos[i] == 2) naTurbo++; }
            Glosow = glosow; if (glosow < 2) return null;   // za mało wiedzy - decydują zwykłe zasady
            int w = wynik[0] >= wynik[1] && wynik[0] >= wynik[2] * 0.9 ? 0 : wynik[2] > wynik[1] && naTurbo >= 2 ? 2 : 1;   // przy remisie cichszy, Turbo co najmniej 2 głosy
            ostPrz = prz; return (Tryb)w;
        }

        // 🧠 SI uczy się w każdej sekundzie, w której Velivo steruje (Auto i tryb wybrany ręcznie): sytuacja z poprzedniej sekundy + skutek trybu, który wtedy działał
        void UczSi(Pomiar p)
        {
            if (siX != null) si.Ucz(siX, (int)Obecny, Nagroda(p, Obecny));
            siX = Si.Cechy(p);
        }
        void UczSiPrzerwa() => siX = null;   // wstrzymany / ustawienia Windows: bez sterowania nie ma skutku trybu - po powrocie nauka bez starej, nieaktualnej sytuacji

        void WczytajGlosy()
        {
            try
            {
                if (!File.Exists(GlosyFile)) return;
                foreach (var l in File.ReadAllLines(GlosyFile))
                {
                    var a = l.Split('\t');
                    if (a[0] == "W" && a.Length >= 2 && a.Length <= GLiczba + 1) for (int i = 0; i < a.Length - 1; i++) trafnosc[i] = double.Parse(a[i + 1], Inv);   // starszy plik (4 głosy) - SI zaczyna od domyślnej
                    else if (a[0] == "D" && a.Length == 5) { int dt = int.Parse(a[1]), h = int.Parse(a[2]); tydzien[dt, h] = double.Parse(a[3], Inv); tydzienN[dt, h] = int.Parse(a[4]); }
                }
            }
            catch (Exception) { }
        }
        public void ZapiszGlosy()
        {
            try
            {
                var l = new System.Collections.Generic.List<string> { "W\t" + string.Join("\t", Array.ConvertAll(trafnosc, x => x.ToString("0.000", Inv))) };
                for (int dt = 0; dt < 7; dt++) for (int h = 0; h < 24; h++) if (tydzienN[dt, h] > 0) l.Add("D\t" + dt + "\t" + h + "\t" + tydzien[dt, h].ToString("0.0", Inv) + "\t" + tydzienN[dt, h]);
                File.WriteAllLines(GlosyFile, l); si.Zapisz();
            }
            catch (Exception) { }
        }

        // 🤖 dla okna „Jak myśli AI” - kopia stanu (czytana tylko, gdy okno otwarte)
        public sealed class AiStan { public double[] SiOst; public int SiN; public string Proba; public string[] Nazwy; public double[] Traf; public int[] Glos; public double Teraz, Przew, Pora; public double[,] Tydz; public List<(string Prog, double[] Q, int N, DateTime Ost)> Programy; }
        public AiStan StanAi()
        {
            var d = DateTime.Now; var st = new AiStan { SiOst = (double[])si.Ost.Clone(), SiN = si.Razem, Proba = probaProg != null ? probaProg + " – " + Nazwa(probaTryb) + Tr(" jeszcze ") + Math.Max(0, (int)(probaDo - DateTime.UtcNow).TotalSeconds) + " s" : null, Nazwy = GNazwy, Traf = (double[])trafnosc.Clone(), Glos = (int[])ostGlos.Clone(), Przew = ostPrz, Tydz = (double[,])tydzien.Clone(),
                Teraz = bufN > 0 ? bufor[(bufPos - 1 + bufor.Length) % bufor.Length] : 0, Pora = tydzienN[(int)d.DayOfWeek, d.Hour] > 0 ? tydzien[(int)d.DayOfWeek, d.Hour] : -1 };
            lock (programy) st.Programy = ocena.Select(o => (o.Key, (double[])o.Value.Q.Clone(), o.Value.N, ostatnio.TryGetValue(o.Key, out var od) ? od : DateTime.MinValue)).ToList();
            return st;
        }
        // „Zapomnij” w oknie AI: cała nauka o programie (ocena trybów, profil obciążenia, próby) - ustawienia (zawsze ten tryb, priorytet, Studio) zostają
        public void ZapomnijOcene(string prog) { lock (programy) { ocena.Remove(prog); ostatnio.Remove(prog); programy.Remove(prog); proby.Remove(prog); probaOst.Remove(prog); } ZapiszNauke(); }
        // 🧹 cała nauka od zera: programy, wzorzec dnia i godzin, przewidywanie, trafność, model SI, nauczone zegary karty; ustawienia zostają
        public void WyzerujNauke()
        {
            lock (programy) { ocena.Clear(); ostatnio.Clear(); programy.Clear(); proby.Clear(); probaOst.Clear(); probaProg = null; }
            Array.Clear(godziny, 0, 24); Array.Clear(godzN, 0, 24); Array.Clear(tydzien, 0, tydzien.Length); Array.Clear(tydzienN, 0, tydzienN.Length); bufN = 0; siX = null;
            si.Wyzeruj(); Nv.ZapomnijWszystko(); ZerujTrafnosc(); ZapiszNauke();
        }
        public void ZerujTrafnosc() { trafnosc[0] = trafnosc[1] = trafnosc[4] = 0.6; trafnosc[2] = 0.5; trafnosc[3] = 0.4; ZapiszGlosy(); }
    }
}
