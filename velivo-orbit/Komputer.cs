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
        internal const int Slaby = 0, Sredni = 1, Mocny = 2;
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
        internal int Moc => RenderCapability.Tier >> 16 == 0 ? Slaby : Ocen(Sila(Karta), Watki, Pamiec);
        internal static int Ocen(int karta, int watki, double pamiec) => karta == 0 || watki < 4 || pamiec > 0 && pamiec < 5.5 ? Slaby : karta == 3 && watki >= 6 && pamiec >= 7 ? Mocny : karta == 1 && watki < 8 ? Slaby : Sredni;
        internal string Opis => string.Join("\n", new[] { Karta, Procesor + (Pamiec > 0 ? (Procesor == "" ? "" : ", ") + Math.Round(Pamiec) + " GB" : "") }.Where(x => x != ""));
    }

    sealed partial class Okno
    {
        // zmienia tylko to, co kosztuje: rodzaj ruchu wybrany przez użytkownika zostaje, o ile pasuje do komputera
        internal static bool Pasuje(Uklad u, int moc) => moc == Komputer.Slaby ? u.BezAnimacji && u.KokpitBezRuchu : !u.BezAnimacji && !u.KokpitBezRuchu && (moc == Komputer.Mocny ? u.RuchTla > 0 : u.RuchTla == 0 && u.RuchKuli != Zagiecia);
        internal static void Dobierz(Uklad u, int moc)
        {
            u.BezAnimacji = u.KokpitBezRuchu = moc == Komputer.Slaby; if (moc == Komputer.Slaby) return; u.RuchStoi = false; if (moc == Komputer.Mocny) { if (u.RuchTla == 0) u.RuchTla = 3; return; }
            u.RuchTla = 0; if (u.RuchKuli == Zagiecia) u.RuchKuli = Blask;   // siatka na cały ekran i płynące tło przemalowują całe okno w każdej klatce
        }
        static readonly string[] _propozycje = { "Lekki komputer. Proponuję spokojny Kosmos bez animacji, a kokpit pokaże same liczby", "Dobry komputer. Proponuję ruch planet, kul i kokpitu, a tło niech stoi", "Mocny komputer. Proponuję pełny ruch: planety, tło i kokpit" },
            _bezKokpitu = { "Lekki komputer. Proponuję spokojny Kosmos bez animacji", "Dobry komputer. Proponuję ruch planet i kul, a tło niech stoi", "Mocny komputer. Proponuję pełny ruch planet i tła" };   // kokpit włącza tylko użytkownik, więc bez niego propozycja o nim nie mówi (właściciel 2026-12-25: „ustawiłem, jak zaproponował, kokpitu nie ma”)
        void ProponujPrzyStarcie()
        {
            if (U.DobraneDla == "*") return; ThreadPool.QueueUserWorkItem(_ =>
            {
                Komputer k; try { k = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); return; }
                Dispatcher.BeginInvoke(new Action(() => { if (k.Podpis == U.DobraneDla || k.Karta == "") return; var z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; z.Tick += Dziennik.Pewnie(() => { if (zamyka) { z.Stop(); return; } if (powitanie != null || czyta || !IsActive || w.T != Typ.Srodek || nakladka.Visibility == Visibility.Visible || ciagniete != null) return; z.Stop(); Proponuj(k, false); }); z.Start(); }));   // dopiero gdy Kosmos stoi spokojnie przed użytkownikiem
            });
        }
        internal void Proponuj(Komputer k, bool zUstawien)
        {
            if (U.DobraneDla != "*") U.DobraneDla = k.Podpis; Zapisz(); int m = k.Moc; if (Pasuje(U, m)) { if (zUstawien) Pytanie(k.Opis + "\n\n" + Tr("Ustawienia już pasują do tego komputera"), Tr("Dobrze"), () => { }, true, 480, 0.045); return; }
            Pytanie(k.Opis + "\n\n" + Tr((U.Kokpit > 0 ? _propozycje : _bezKokpitu)[m]) + ".\n" + Tr("Wszystko zmienisz potem w Ustawieniach."), Tr("Ustaw tak"), () => { Dobierz(U, m); KursorOrbita.Zywe = Anim && !U.RuchStoi; BlaskPrzyciskow.Stoi = U.RuchStoi; UstawTlo(); Dzwiek.Graj("odlozenie"); Zapisz(); dolny.Buduj(); Rysuj(null, false); Powiedz(Tr("Ustawione pod ten komputer. Zmienisz to w Ustawieniach, w Ruch i efekty")); }, false, 520, 0.04, Tr("Zostaw po mojemu"));
        }
        void ProponujTeraz() { Powiedz(Tr("Sprawdzam ten komputer…")); ThreadPool.QueueUserWorkItem(_ => { Komputer k; try { k = Komputer.Rozpoznaj(); } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); return; } Dispatcher.BeginInvoke(new Action(() => Proponuj(k, true))); }); }
    }
}
