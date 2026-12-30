using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📊 „Moje statystyki” (właściciel 2026-12-30: „z czego i jak często i jak długo się korzystało”): dzień -> program -> ile razy i ile sekund. Tylko nazwy rzeczy z listy Orbita i liczby, wyłącznie na tym komputerze (Orbit\statystyki.json), najwyżej 400 dni
    static class Statystyki
    {
        internal static string Plik = System.IO.Path.Combine(Dziennik.Folder, "statystyki.json"); const int NajDni = 400; static readonly object _kl = new object(); static Dictionary<string, Dictionary<string, int[]>> dni; static bool nowe; static readonly Dictionary<string, DateTime> ostatnio = new Dictionary<string, DateTime>();
        static Dictionary<string, Dictionary<string, int[]>> Dni()
        {
            if (dni != null) return dni; try { if (File.Exists(Plik)) dni = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, Dictionary<string, int[]>>>(File.ReadAllText(Plik, Encoding.UTF8))?.Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value.Where(y => y.Value?.Length == 2).ToDictionary(y => y.Key, y => y.Value)); } catch (Exception ex) { Dziennik.Blad(ex, "statystyki.json"); } return dni ?? (dni = new Dictionary<string, Dictionary<string, int[]>>());
        }
        static int[] Wpis(string id, DateTime t) { var d = Dni(); var k = t.ToString("yyyy-MM-dd"); if (!d.TryGetValue(k, out var x)) { d[k] = x = new Dictionary<string, int[]>(); foreach (var s in d.Keys.OrderBy(q => q, StringComparer.Ordinal).Take(d.Count - NajDni).ToList()) d.Remove(s); } if (!x.TryGetValue(id, out var w)) x[id] = w = new int[2]; nowe = true; return w; }
        // powrót do programu po chwili to dalej to samo użycie; nowe liczy się po 10 minutach przerwy
        internal static void Uzyto(string id, DateTime t) { lock (_kl) { bool dalej = ostatnio.TryGetValue(id, out var o) && t >= o && (t - o).TotalMinutes < 10; ostatnio[id] = t; if (!dalej) Wpis(id, t)[0]++; } }
        internal static void Czas(string id, int sekund, DateTime t) { lock (_kl) { ostatnio[id] = t; Wpis(id, t)[1] += sekund; } }
        // dni = 0: od początku
        internal static Dictionary<string, (int razy, int sek)> Suma(int ile, DateTime t)
        {
            var od = ile == 0 ? "" : t.Date.AddDays(1 - ile).ToString("yyyy-MM-dd"); var w = new Dictionary<string, (int, int)>(); lock (_kl) foreach (var d in Dni().Where(d => string.CompareOrdinal(d.Key, od) >= 0)) foreach (var x in d.Value) { w.TryGetValue(x.Key, out var b); w[x.Key] = (b.Item1 + x.Value[0], b.Item2 + x.Value[1]); } return w;
        }
        internal static DateTime? Od() { lock (_kl) return Dni().Count == 0 || !DateTime.TryParse(Dni().Keys.Min(StringComparer.Ordinal), out var d) ? (DateTime?)null : d; }
        static string Min(this IEnumerable<string> l, StringComparer c) => l.OrderBy(x => x, c).First();
        internal static void Zapisz()
        {
            lock (_kl)
            {
                if (!nowe) return; try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(dni), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); nowe = false; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "statystyki.json"); }
            }
        }
        internal static void Wyczysc() { lock (_kl) { dni = new Dictionary<string, Dictionary<string, int[]>>(); ostatnio.Clear(); nowe = true; } Zapisz(); }
        [StructLayout(LayoutKind.Sequential)] struct Wejscie { internal int Ile; internal uint Kiedy; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Wejscie w);
        internal static Func<int> Bezczynny = () => { var w = new Wejscie { Ile = 8 }; return GetLastInputInfo(ref w) ? unchecked(Environment.TickCount - (int)w.Kiedy) / 1000 : 0; };   // sekund bez myszy i klawiatury
        internal static string Slowami(int sek) { int m = sek / 60; return m < 1 ? Tr("poniżej minuty") : m < 60 ? m + " min" : m / 60 + Tr(" godz.") + (m % 60 > 0 ? " " + m % 60 + " min" : ""); }
        internal static string Razy(int n) => n == 1 ? Tr("1 raz") : n + Tr(" razy");
    }

    sealed partial class Okno
    {
        DispatcherTimer statystykiZ; int statystykiO, statystykiZapis; static readonly int[] _okresy = { 1, 7, 30, 0 }; static readonly string[] _okresyN = { "Dziś", "7 dni", "30 dni", "Cały czas" };
        void StartStatystyk() { statystykiO = statystykiZapis = Environment.TickCount; statystykiZ = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) }; statystykiZ.Tick += Dziennik.Pewnie(() => LiczCzas(Win.NaWierzchu())); statystykiZ.Start(); }
        // liczy się program na wierzchu; po pięciu minutach bez ruchu tylko wtedy, gdy zajmuje cały ekran (film, gra na kontrolerze). Uśpiony komputer nie dolicza nocy
        internal void LiczCzas(IntPtr h)
        {
            int t = Environment.TickCount, sek = Math.Min(20, unchecked(t - statystykiO) / 1000); if (sek < 1) return; statystykiO = t; if (!U.Statystyki || h == IntPtr.Zero || czyta) return; if (unchecked(t - statystykiZapis) > 300000) { statystykiZapis = t; ThreadPool.QueueUserWorkItem(_ => Statystyki.Zapisz()); }
            if (Statystyki.Bezczynny() > 300 && !NaPelnym()) return; var r = RzeczOkna(h); if (r?.Program == true && !r.Id.StartsWith("sys:", StringComparison.Ordinal)) Statystyki.Czas(r.Id, sek, DateTime.Now);
        }
        internal void OtworzStatystyki(Point? p) { if (w.T != Typ.Statystyki) Wejdz(new Widok { T = Typ.Statystyki, Tytul = Tr("Moje statystyki") }, p); }
        void RysujStatystyki(double W, double H)
        {
            srSrodka = 0; naSrodkuK = null; var c = new Point(W / 2, H / 2); double d = Math.Min(W, H) * 0.92; Tlo(0, 0, c, d); double pt = Math.Max(14, Math.Min(28, d * 0.038)), pm = Math.Max(12, Math.Min(16.5, d * 0.022)), gr = GrubLuku(pm), y = c.Y - d * 0.4; int okres = Math.Max(0, Math.Min(3, U.StatystykiOkres));
            var s = Statystyki.Suma(_okresy[okres], DateTime.Now); var wsz = Wszystko.Where(r => s.ContainsKey(r.Id)).Select(r => (r, s[r.Id].razy, s[r.Id].sek)); var l = (U.StatystykiRazy ? wsz.OrderByDescending(x => x.razy).ThenByDescending(x => x.sek) : wsz.OrderByDescending(x => x.sek).ThenByDescending(x => x.razy)).ToList();
            void Nap(string t, double p, Brush b, FontWeight g, double szer) { var q = Kolo.T(t, p, g, b); q.IsHitTestVisible = false; var v = new Przewijany(q, szer, p * 2.8); v.Measure(new Size(szer, double.PositiveInfinity)); Canvas.SetLeft(v, c.X - v.DesiredSize.Width / 2); Canvas.SetTop(v, y); pole.Children.Add(v); y += v.DesiredSize.Height; }
            Nap(Tr("Moje statystyki"), pt, Kolo.Napis, FontWeights.Bold, d * 0.5); y += 2; Nap(!U.Statystyki ? Tr("Zbieranie jest wyłączone") : l.Count == 0 ? Tr("Zaczynam liczyć. Zajrzyj tu za jakiś czas") : Tr(_okresyN[okres]) + ": " + Statystyki.Slowami(l.Sum(x => x.sek)), pm, l.Count == 0 ? Kolo.Szary : Kolo.Mieta, FontWeights.Normal, d * 0.62); y += pm * 0.7;
            double wys = Math.Max(36, Math.Min(66, d * 0.079)); int miesci = Math.Max(1, (int)((c.Y + d * 0.235 - y) / wys)); if (w.Obrot >= l.Count) w.Obrot = 0; var tu = l.Skip(w.Obrot).Take(miesci).ToList(); double naj = Math.Max(1, l.Count == 0 ? 1 : l.Max(x => U.StatystykiRazy ? x.razy : x.sek));
            double gora = Math.Max(0, c.Y - y), pol = Math.Min(d * 0.37, Math.Sqrt(Math.Max(0, d * d * 0.2209 - gora * gora)) - 6);   // wszystkie wiersze równe, tak szerokie, jak pozwala kula przy pierwszym
            foreach (var (r, razy, sek) in tu)
            {
                double x0 = c.X - pol, sr = wys * 0.8, szerN = 2 * pol - sr - 12; var k = KulaProgramu(r, Krotka(r.Nazwa).Split('\n')[0], sr, new Point(x0 + sr / 2, y + wys / 2)); k.Click += (q, e) => Otworz(r, k.Srodek); k.MouseRightButtonUp += (q, e) => { e.Handled = true; Menu(k, e.GetPosition(Ekran)); }; k.ToolTip = Listwa.Dymek(Tr("Otwórz"));
                var ile = Kolo.T(Statystyki.Slowami(sek) + "  ·  " + Statystyki.Razy(razy), pm * 0.96, FontWeights.Normal, Kolo.Szary); ile.TextWrapping = TextWrapping.NoWrap; ile.IsHitTestVisible = false; ile.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double yn = y + wys / 2 - pm * 1.35, x1 = x0 + sr + 12; Canvas.SetLeft(ile, x0 + 2 * pol - ile.DesiredSize.Width); Canvas.SetTop(ile, yn + 1); pole.Children.Add(ile);
                var n = new Przewijany(Kolo.T(Krotka(r.Nazwa).Split('\n')[0], pm * 1.08), Math.Max(40, szerN - ile.DesiredSize.Width - 12)) { IsHitTestVisible = false }; Canvas.SetLeft(n, x1); Canvas.SetTop(n, yn); pole.Children.Add(n); double g = Math.Max(5, wys * 0.11), yp = y + wys / 2 + pm * 0.42; void Pas(double sz, Brush b) { var q = new Rectangle { Width = Math.Max(g, sz), Height = g, RadiusX = g / 2, RadiusY = g / 2, Fill = b, IsHitTestVisible = false }; Canvas.SetLeft(q, x1); Canvas.SetTop(q, yp); pole.Children.Add(q); }
                Pas(szerN, Kolo.Tor); Pas(szerN * (U.StatystykiRazy ? razy : sek) / naj, Kolo.Mieta); y += wys;
            }
            var cz = new List<Czynnosc>(); void P(string t, Action a, bool m, string dymek = null) => cz.Add(new Czynnosc { T = t, A = a, Mieta = m, Dymek = dymek }); void Zmien(Action a) { a(); Zapisz(); w.Obrot = 0; Rysuj(null, false); }
            if (tu.Count < l.Count) P(Tr("Pokaż więcej"), () => { w.Obrot = w.Obrot + miesci >= l.Count ? 0 : w.Obrot + miesci; Rysuj(null, false); }, false);
            P(Tr(U.StatystykiRazy ? "Najczęściej" : "Najdłużej"), () => Zmien(() => U.StatystykiRazy = !U.StatystykiRazy), false, Tr(U.StatystykiRazy ? "Ułóż od najdłużej używanego" : "Ułóż od najczęściej używanego")); P(Tr("Okres: ") + Tr(_okresyN[okres]), () => Wybierz(Tr("Za jaki czas?"), okres, _okresyN.Select((x, i) => (Tr(x), (Action)(() => Zmien(() => U.StatystykiOkres = i)))).ToList(), "p-slonce", "p-kalendarz", "p-kalendarz", "u-ostatnio"), false);
            P(Tr("Zbieranie"), () => Krag(Srodek(), Tr("Moje statystyki"), new List<(string, Action)> { (Tr(U.Statystyki ? "Nie zbieraj" : "Zbieraj"), () => Zmien(() => U.Statystyki = !U.Statystyki)), (Tr("Co jest zapisane?"), () => Pytanie(Tr("Które programy były na wierzchu, ile razy i jak długo każdego dnia. Bez nazw plików, stron i treści. Wszystko zostaje tylko na tym komputerze.") + (Statystyki.Od() is DateTime od ? "\n\n" + Tr("Liczone od ") + od.ToString("d MMMM yyyy", CzegoSzukam.Kultura) : ""), Tr("Rozumiem"), () => { }, true)), (Tr("Zacznij od nowa"), () => Pytanie(Tr("Skasować całe statystyki i liczyć od zera?"), Tr("Zacznij od nowa"), () => { Statystyki.Wyczysc(); Rysuj(null, false); })) }, true, U.Statystyki ? "o-zamknij" : "o-otworz", "p-pytanie", "u-odnowa"), false); P(Tr(droga.Count > 1 ? "Wstecz" : "Początek"), droga.Count > 1 ? Wstecz : (Action)DoSrodka, true);
            var lu = Luki(pole, c, d * 0.48 - gr - 4, gr, pm, cz, (d * 0.3, y - c.Y)) ?? Luki(3, pole, c, d * 0.48 - gr - 4, gr, 12, cz, _ => NajKat); if (lu?.Count > 0) poczatek = lu[lu.Count - 1];
        }
    }
}
