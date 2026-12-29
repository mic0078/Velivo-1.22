using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.Win32;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔈 Narrator Windows (czytanie ekranu na głos) tylko na życzenie (właściciel 2026-12-29): przy Orbicie skrót Ctrl + Windows + Enter, łatwy do wciśnięcia przypadkiem obok skrótu pulpitów, go nie włącza.
    // Kto naprawdę z niego korzysta (już działa albo rusza razem z Windows), ma wszystko po staremu
    static class Czytanie
    {
        const string Klucz = @"Software\Microsoft\Windows NT\CurrentVersion\Accessibility";
        internal static Func<bool> Dziala = () => { var l = Process.GetProcessesByName("Narrator"); foreach (var p in l) p.Dispose(); return l.Length > 0; };   // w próbach podstawiane
        internal static bool ZWindows()
        {
            foreach (var g in new[] { Registry.CurrentUser, Registry.LocalMachine }) try { using (var k = g.OpenSubKey(Klucz)) if ((k?.GetValue("Configuration") as string ?? "").Split(',').Any(x => x.Trim().Equals("narrator", StringComparison.OrdinalIgnoreCase))) return true; } catch (Exception ex) when (ex is SecurityException || ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "Narrator"); }
            return false;
        }
        internal static bool Wlacz() { try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "Narrator.exe")) { UseShellExecute = true })?.Dispose(); return true; } catch (Exception ex) when (ex is Win32Exception || ex is FileNotFoundException) { Dziennik.Blad(ex, "Narrator"); return false; } }
        internal static bool Wylacz() { foreach (var p in Process.GetProcessesByName("Narrator")) using (p) try { p.Kill(); p.WaitForExit(2000); } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { Dziennik.Blad(ex, "Narrator"); } return !Dziala(); }
    }

    sealed partial class Okno
    {
        bool SkrotNarratoraMilczy() => !U.NarratorSkrotem && !zamyka && !Czytanie.Dziala() && !Czytanie.ZWindows();
        void NarratorZatrzymany() => Melduj(Meldunki.Nowe, Tr("Narrator nie został włączony"), Tr("To czytanie ekranu na głos. Zmienisz to w Ustawieniach"), Tr("Włącz go"), WlaczNarratora, klucz: "narrator");
        void WlaczNarratora() { if (!Czytanie.Wlacz()) Powiedz(Tr("Windows nie włączył Narratora")); }
        void WybierzNarratora()
        {
            bool gra = Czytanie.Dziala(); Wybierz(Tr("Narrator czyta ekran na głos"), U.NarratorSkrotem ? 1 : 0, new List<(string, Action)>
            {
                (Tr("Tylko na życzenie"), () => SkrotNarratora(false)), (Tr("Także skrótem Windows"), () => SkrotNarratora(true)),
                gra ? (Tr("Wyłącz teraz"), (Action)(() => Powiedz(Tr(Czytanie.Wylacz() ? "Narrator milczy" : "Windows nie pozwolił. Naciśnij Ctrl + Windows + Enter")))) : (Tr("Włącz teraz"), (Action)WlaczNarratora)
            }, "u-ukryte", "p-klawiatura", gra ? "o-cisza" : "o-glos");
        }
        void SkrotNarratora(bool tak) { U.NarratorSkrotem = tak; Zapisz(); Rysuj(null, false); Powiedz(Tr(tak ? "Ctrl + Windows + Enter włącza Narratora" : "Ctrl + Windows + Enter już nie włączy Narratora")); }
    }
}
