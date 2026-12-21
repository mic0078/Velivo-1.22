using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace VelivoProcesor
{
    // 🧠 SI – bandyta kontekstowy LinUCB (Li i in. 2010): dla każdego trybu (Cichy / Zrównoważony / Turbo) model liniowy przewiduje nagrodę z CAŁEJ sytuacji naraz
    // (obciążenie procesora i karty, rdzeń programu, dysk - prędkość i kolejka (HDD i SSD), pamięć RAM i stronicowanie, temperatura procesora i karty, bateria, pora dnia), a niepewność (mało danych w podobnej sytuacji) daje premię za sprawdzenie.
    // Uczy się co sekundę nagrodą trybu, który naprawdę działał (ta sama ocena co nauka skutków: cisza bez przycięć +, przycięcie −, ciepło −).
    // Odwrotność macierzy aktualizowana wzorem Shermana–Morrisona - bez odwracania; razem kilka tablic 9×9, praktycznie bez kosztu.
    sealed class Si
    {
        const int D = 13, K = 3; const double Alfa = 0.5;
        readonly double[][,] ainv = new double[K][,]; readonly double[][] b = new double[K][]; readonly int[] n = new int[K];
        public int Razem => n.Sum();
        public readonly double[] Ost = new double[K];   // ostatnie oceny (przewidywana nagroda + premia) - do okna AI
        static string Plik => Path.Combine(Silnik.Dir, "si-linucb-13.txt");   // nowy plik przy innej liczbie cech - stary model (9 cech) nie pasuje

        public Si()
        {
            for (int k = 0; k < K; k++) { ainv[k] = new double[D, D]; for (int i = 0; i < D; i++) ainv[k][i, i] = 1; b[k] = new double[D]; }
            Wczytaj();
            try { File.Delete(Path.Combine(Silnik.Dir, "si-linucb.txt")); } catch (Exception) { }   // model z 9 cechami (wersja próbna) - już nieużywany
        }

        // cechy sytuacji (0–1), pierwsza stała 1 = wyraz wolny
        public static double[] Cechy(Pomiar p)
        {
            double h = DateTime.Now.Hour + DateTime.Now.Minute / 60.0;
            return new[] { 1, p.Cpu / 100, Math.Max(0, p.Gpu) / 100, p.ProgCpu >= 0 ? Math.Min(100, p.ProgCpu) / 100 : p.Cpu / 100, Math.Min(1, p.DyskMBs / 100),
                p.Temp > 0 ? p.Temp / 100 : 0.5, p.Bateria ? 1 : 0, (Math.Sin(h / 24 * 2 * Math.PI) + 1) / 2, (Math.Cos(h / 24 * 2 * Math.PI) + 1) / 2,
                p.Ram >= 0 ? p.Ram / 100 : 0.5, Math.Min(1, p.Stronicowanie / 500), Math.Min(1, p.DyskKol / 4), Nv.Ost != null && Nv.Ost.Temp > 0 ? Nv.Ost.Temp / 100 : 0.5 };   // RAM, brak RAM (stronicowanie), kolejka dysku, temperatura karty
        }

        // tryb z najwyższą górną granicą (przewidywanie + niepewność); remis - cichszy
        public int Wybierz(double[] x)
        {
            int best = 0;
            for (int k = 0; k < K; k++)
            {
                var ax = Mnoz(ainv[k], x); double th = 0, var = 0;
                for (int i = 0; i < D; i++) { double t = 0; for (int j = 0; j < D; j++) t += ainv[k][i, j] * b[k][j]; th += t * x[i]; var += x[i] * ax[i]; }
                Ost[k] = th + Alfa * Math.Sqrt(Math.Max(0, var));
                if (Ost[k] > Ost[best] + 0.05) best = k;
            }
            return best;
        }

        // nauka: w sytuacji x tryb t dał nagrodę r
        public void Ucz(double[] x, int t, double r)
        {
            var A = ainv[t]; var ax = Mnoz(A, x); double den = 1; for (int i = 0; i < D; i++) den += x[i] * ax[i];
            for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) A[i, j] -= ax[i] * ax[j] / den;   // Sherman–Morrison: (A + x xᵀ)⁻¹
            for (int i = 0; i < D; i++) b[t][i] += r * x[i];
            n[t]++;
            if (Razem % 300 == 0) Zapisz();   // co 5 min pracy
        }

        public void Wyzeruj() { for (int k = 0; k < K; k++) { ainv[k] = new double[D, D]; for (int i = 0; i < D; i++) ainv[k][i, i] = 1; b[k] = new double[D]; n[k] = 0; } Zapisz(); }
        static double[] Mnoz(double[,] m, double[] x) { var r = new double[D]; for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) r[i] += m[i, j] * x[j]; return r; }

        public void Zapisz()
        {
            try
            {
                var l = new System.Collections.Generic.List<string>();
                for (int k = 0; k < K; k++)
                {
                    l.Add("N\t" + k + "\t" + n[k]);
                    l.Add("B\t" + k + "\t" + string.Join("\t", b[k].Select(v => v.ToString("R", CultureInfo.InvariantCulture))));
                    for (int i = 0; i < D; i++) l.Add("A\t" + k + "\t" + i + "\t" + string.Join("\t", Enumerable.Range(0, D).Select(j => ainv[k][i, j].ToString("R", CultureInfo.InvariantCulture))));
                }
                File.WriteAllLines(Plik + ".tmp", l); if (File.Exists(Plik)) File.Replace(Plik + ".tmp", Plik, null); else File.Move(Plik + ".tmp", Plik);
            }
            catch (Exception) { }
        }
        void Wczytaj()
        {
            try
            {
                if (!File.Exists(Plik)) return;
                foreach (var l in File.ReadAllLines(Plik))
                {
                    var a = l.Split('\t'); int k = int.Parse(a[1]);
                    if (a[0] == "N") n[k] = int.Parse(a[2]);
                    else if (a[0] == "B" && a.Length == D + 2) for (int i = 0; i < D; i++) b[k][i] = double.Parse(a[i + 2], CultureInfo.InvariantCulture);
                    else if (a[0] == "A" && a.Length == D + 3) { int i = int.Parse(a[2]); for (int j = 0; j < D; j++) ainv[k][i, j] = double.Parse(a[j + 3], CultureInfo.InvariantCulture); }
                }
            }
            catch (Exception) { }
        }
    }
}
