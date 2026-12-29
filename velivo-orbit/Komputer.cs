using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖥 Orbit rozpoznaje komputer i proponuje pasujące ustawienia ruchu (pomysł właściciela 2026-12-25: „ale zawsze można też ustawiać po swojemu”). Nic nie zmienia bez zgody, pyta raz na komputer: znowu dopiero po wymianie karty, procesora albo pamięci
    sealed class Komputer
    {
        internal const int BezKarty = 0, Slaby = 1, Sredni = 2, Mocny = 3;   // to samo co numery profili w „Ruch i animacje” (Animacje.cs)
        internal string Karta = "", Procesor = ""; internal int Watki = Environment.ProcessorCount; internal double Pamiec;
        internal string Podpis => Karta + "|" + Procesor + "|" + Math.Round(Pamiec);

        internal static Komputer Rozpoznaj()
        {
            var k = new Komputer(); IEnumerable<string> W(string klasa, string pole) { var l = new List<string>(); try { using (var s = new ManagementObjectSearcher("SELECT " + pole + " FROM " + klasa)) using (var w = s.Get()) foreach (ManagementObject o in w) using (o) if (o[pole] != null) l.Add(o[pole].ToString().Trim()); } catch (Exception ex) when (ex is ManagementException || ex is System.Runtime.InteropServices.COMException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, klasa); } return l; }
            k.Karta = W("Win32_VideoController", "Name").OrderByDescending(Sila).FirstOrDefault() ?? ""; k.Procesor = Krotko(W("Win32_Processor", "Name").FirstOrDefault() ?? ""); double.TryParse(W("Win32_ComputerSystem", "TotalPhysicalMemory").FirstOrDefault(), out var b); k.Pamiec = b / 1073741824; return k;
        }
        static string Krotko(string p) => Regex.Replace(Regex.Replace(p, @"\((R|TM)\)|\bCPU\b|\s@.*$|\b\d+-Core Processor\b|\bwith Radeon.*$", " ", RegexOptions.IgnoreCase), @"\s+", " ").Trim();
        // 3 osobna karta, 2 nowsza grafika w procesorze, 1 starsza albo nieznana, 0 bez sterownika
        internal static int Sila(string n)
        {
            bool Ma(string w) => Regex.IsMatch(n, w, RegexOptions.IgnoreCase); if (n == "" || Ma("Basic (Display|Render)|Remote|Virtual|Parsec|Meta Monitor|IddCx|DisplayLink")) return 0;
            if (Ma(@"\b(GeForce )?(MX ?\d|GT ?\d{3,4}\b|9\d0M\b|8\d0M\b)")) return 2; if (Ma(@"RTX|GTX|Quadro|Radeon (RX|Pro)|\bArc(\(TM\))? ?(Pro )?[AB]\d{2,3}")) return 3; return Ma(@"Iris|Vega|Radeon|Arc|Adreno") ? 2 : 1;
        }
        // Najmniej do pełnych animacji ze słońcem: grafika w procesorze jak Radeon w Ryzen 7 5825U (pomiar właściciela 2026-12-29: wszystko na max, karta średnio 36–49 %). Windows nazywa ją samym „Radeon Graphics”, tak samo jak dużo słabszą w procesorach do dużych komputerów, więc rozstrzyga nazwa procesora
        internal static bool MocnaWbudowana(string karta, string procesor) => Regex.IsMatch(karta, @"Radeon.*\b(6[68]0M|7[68]0M|8[689]0M)|\bArc\b", RegexOptions.IgnoreCase) || Regex.IsMatch(karta, "Radeon", RegexOptions.IgnoreCase) && Regex.IsMatch(procesor, @"Ryzen [79] (PRO )?\d{4}(U|H|HS|G|GE)\b", RegexOptions.IgnoreCase);
        internal int Moc => RenderCapability.Tier >> 16 == 0 ? BezKarty : Ocen(Sila(Karta), Watki, Pamiec, MocnaWbudowana(Karta, Procesor));
        internal static int Ocen(int karta, int watki, double pamiec, bool wbudowana = false) => karta == 0 ? BezKarty : watki < 4 || pamiec > 0 && pamiec < 5.5 ? Slaby : karta == 3 && watki >= 6 && pamiec >= 7 || karta == 2 && wbudowana && watki >= 12 && pamiec >= 11 ? Mocny : karta == 1 && watki < 8 ? Slaby : Sredni;
        internal string Opis => string.Join("\n", new[] { Karta, Procesor + (Pamiec > 0 ? (Procesor == "" ? "" : ", ") + Math.Round(Pamiec) + " GB" : "") }.Where(x => x != ""));
    }

    sealed partial class Okno
    {
        static Komputer ten;   // rozpoznany raz na uruchomienie
        // po cichu w tle: okno „Ruch i animacje” dopisze przy profilu, że pasuje do tego komputera
        void PoznajKomputer(Action potem) => ThreadPool.QueueUserWorkItem(_ => { try { ten = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); return; } Dispatcher.BeginInvoke(potem); });
        void ProponujPrzyStarcie()
        {
            if (U.DobraneDla == "*" || !SystemParameters.ClientAreaAnimation) return; ThreadPool.QueueUserWorkItem(_ =>
            {
                Komputer k; try { k = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); return; }
                Dispatcher.BeginInvoke(new Action(() => { if (k.Podpis == U.DobraneDla || k.Karta == "") return; var z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; z.Tick += Dziennik.Pewnie(() => { if (zamyka) { z.Stop(); return; } if (powitanie != null || czyta || !IsActive || w.T != Typ.Srodek || nakladka.Visibility == Visibility.Visible || ciagniete != null) return; z.Stop(); Proponuj(k, false); }); z.Start(); }));   // dopiero gdy Kosmos stoi spokojnie przed użytkownikiem
            });
        }
        internal void Proponuj(Komputer k, bool zUstawien)
        {
            if (U.DobraneDla != "*") U.DobraneDla = k.Podpis; Zapisz(); int m = k.Moc; if (ProfilRuchu() == m) { if (zUstawien) Pytanie(k.Opis + "\n\n" + Tr("Ustawienia już pasują do tego komputera"), Tr("Dobrze"), () => { }, true, 480, 0.045); return; }
            Pytanie(k.Opis + "\n\n" + Tr("Proponowane animacje: ") + Tr(Profile[m].nazwa).ToLower() + ".\n" + OpisProfilu(m) + ".\n" + Tr("Wszystko zmienisz potem w Ustawieniach."), Tr("Ustaw tak"), () => UstawProfilRuchu(m), false, 520, 0.04, Tr("Zostaw po mojemu"));
        }
        void ProponujTeraz() { Powiedz(Tr("Sprawdzam ten komputer…")); ThreadPool.QueueUserWorkItem(_ => { Komputer k; try { k = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); return; } Dispatcher.BeginInvoke(new Action(() => Proponuj(k, true))); }); }
    }
}
