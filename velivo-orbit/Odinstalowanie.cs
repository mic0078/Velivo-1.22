using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🗑 odinstalowanie programu (makieta właściciela 2026-12-28: „brakuje odinstaluj”). Windows prowadzi spis zainstalowanych programów z ich własnym poleceniem usunięcia; Orbit znajduje w nim program i uruchamia to polecenie. Sam nic nie kasuje
    static class Odinstalowanie
    {
        internal sealed class Wpis { internal string Klucz, Nazwa, Polecenie, Ikona, Folder, Pakiet; internal bool Uzytkownika, Stary; }
        const string Spis = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        internal static Func<List<Wpis>> Czyta = Czytaj; internal static Action<string, string> Rusz = (plik, arg) => { string f = null; if (plik.Length > 2 && plik[1] == ':') f = Path.GetDirectoryName(plik); using (Process.Start(new ProcessStartInfo(plik, arg) { UseShellExecute = true, WorkingDirectory = f ?? "" })) { } };
        // spis z pamięci, żeby kula była od razu; świeży odczyt go odnawia
        static volatile List<Wpis> spis; internal static Wpis ZPamieci(Rzecz r) => spis == null ? null : Znajdz(r, spis); internal static Wpis Swiezo(Rzecz r) { spis = Czyta(); return Znajdz(r, spis); } internal static void Przygotuj() => System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { spis = Czyta(); } catch (Exception ex) { Dziennik.Blad(ex, "spis programów"); } });
        static RegistryKey Korzen(bool uzytkownika, bool stary) => RegistryKey.OpenBaseKey(uzytkownika ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, stary ? RegistryView.Registry32 : RegistryView.Registry64);
        static List<Wpis> Czytaj()
        {
            var l = new List<Wpis>(); foreach (var (uz, st) in new[] { (false, false), (false, true), (true, false) }) using (var m = Korzen(uz, st)) using (var s = m.OpenSubKey(Spis)) foreach (var n in s?.GetSubKeyNames() ?? new string[0]) using (var k = s.OpenSubKey(n))
            {
                string T(string w) => (k.GetValue(w)?.ToString() ?? "").Trim(); if (k == null || T("DisplayName") == "" || T("SystemComponent") == "1" || T("NoRemove") == "1" || T("ParentKeyName") != "") continue;
                var p = T("UninstallString"); if (T("WindowsInstaller") == "1" && Regex.IsMatch(n, @"^\{[0-9A-Fa-f-]{36}\}$")) p = "msiexec.exe /X" + n;   // zapisane polecenie pakietu MSI często otwiera zmianę składników zamiast usunięcia
                if (p != "") l.Add(new Wpis { Klucz = n, Nazwa = T("DisplayName"), Polecenie = p, Ikona = Plik(T("DisplayIcon")), Folder = T("InstallLocation").Trim('"').TrimEnd('\\'), Uzytkownika = uz, Stary = st });
            }
            return l;
        }
        // aplikacja ze sklepu Microsoft: Windows usuwa ją od razu, bez jej własnego programu i bez zgody administratora. null = zrobione
        internal static Wpis ZeSklepu(Rzecz r) { int i = r.Aumid?.IndexOf('!') ?? -1; var p = i > 0 ? r.Aumid.Substring(0, i) : ""; return Regex.IsMatch(p, @"^[\w.\-]+_[0-9a-z]{13}$", RegexOptions.IgnoreCase) ? new Wpis { Nazwa = r.Nazwa.Split('\n')[0], Pakiet = p } : null; }
        internal static Func<string, string> UsunPakiet = p =>
        {
            var s = "$ErrorActionPreference='Stop'; try { $x=@(Get-AppxPackage | Where-Object { $_.PackageFamilyName -eq '" + p + "' }); if ($x.Count -eq 0) { exit 3 }; $x | Remove-AppxPackage; exit 0 } catch { exit 2 }";
            using (var pr = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(s))) { UseShellExecute = false, CreateNoWindow = true })) { if (!pr.WaitForExit(180000)) { pr.Kill(); return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz"); } return pr.ExitCode == 0 ? null : Tr(pr.ExitCode == 3 ? "Windows nie widzi już tej aplikacji" : "Windows nie pozwala usunąć tej aplikacji"); }
        };
        internal static bool Jest(Wpis w) { using (var m = Korzen(w.Uzytkownika, w.Stary)) using (var k = m.OpenSubKey(Spis + "\\" + w.Klucz)) return k != null; }
        static string Plik(string s) { int i = s.LastIndexOf(','); if (i > 2 && int.TryParse(s.Substring(i + 1), out _)) s = s.Substring(0, i); return s.Trim('"', ' '); }
        // własny folder programu: nie folder wspólny (Program Files, pulpit), bo wtedy pasowałoby do niego wszystko
        static bool Wlasny(string f)
        {
            if (f.Length < 4 || f[1] != ':' || FolderyTarczy.Windows(f)) return false; var wspolne = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments }.Select(Environment.GetFolderPath).Where(x => x.Length > 3).ToList(); wspolne.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
            return !wspolne.Any(x => (x + "\\").StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase));
        }
        static readonly Regex _wersja = new Regex(@"\(.*?\)|\b(x64|x86|64-?bit|32-?bit|64 bit|32 bit|wersja|version|v?\d+(\.\d+)+)\b", RegexOptions.IgnoreCase); static string Sama(string n) => Czytnik.Klucz(_wersja.Replace(n.Split('\n')[0], " ").Trim());
        // im pewniejszy ślad, tym wyżej: numer gry w Steam, ta sama ikona co plik programu, ta sama nazwa, folder programu (najgłębszy, bo gry leżą w folderze sklepu)
        internal static Wpis Znajdz(Rzecz r, List<Wpis> l)
        {
            var st = Regex.Match(r.Otworz + " " + r.Cel + " " + r.Arg, @"(?:rungameid/|-applaunch\s+)(\d+)", RegexOptions.IgnoreCase); if (st.Success) return l.FirstOrDefault(w => w.Klucz == "Steam App " + st.Groups[1].Value);
            var n = Sama(r.Nazwa); var tenSam = n == "" ? null : l.FirstOrDefault(w => Sama(w.Nazwa) == n); var c = r.Cel; if (c.Length < 4 || c[1] != ':' || FolderyTarczy.Windows(c) || Path.GetFileNameWithoutExtension(c).EndsWith("_proxy", StringComparison.OrdinalIgnoreCase)) return tenSam;   // strona jako program wskazuje na przeglądarkę, a nie na siebie
            bool W(string f) => Wlasny(f) && c.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase); string Usuwacz(Wpis w) { var p = Rozbij(w.Polecenie).plik; return p.Length > 3 && p[1] == ':' ? Path.GetDirectoryName(p) ?? "" : ""; }
            var ikona = l.Where(w => w.Ikona.Equals(c, StringComparison.OrdinalIgnoreCase)).ToList(); if (ikona.Count > 0) return ikona.Contains(tenSam) ? tenSam : ikona[0]; if (tenSam != null) return tenSam;
            return l.Select(w => (w, f: new[] { w.Folder, Usuwacz(w) }.Where(W).OrderByDescending(x => x.Length).FirstOrDefault())).Where(x => x.f != null).OrderByDescending(x => x.f.Length).Select(x => x.w).FirstOrDefault();
        }
        // zapisy bywają bez cudzysłowu, ze spacjami w ścieżce
        internal static (string plik, string arg) Rozbij(string p)
        {
            p = Environment.ExpandEnvironmentVariables(p.Trim()); if (p.StartsWith("\"", StringComparison.Ordinal)) { int i = p.IndexOf('"', 1); return i < 0 ? (p.Trim('"'), "") : (p.Substring(1, i - 1), p.Substring(i + 1).Trim()); }
            var m = Regex.Match(p, @"^(.+?\.(?:exe|bat|cmd|com))(?=\s|$)", RegexOptions.IgnoreCase); return m.Success ? (m.Groups[1].Value, p.Substring(m.Length).Trim()) : (p, "");
        }
    }

    sealed partial class Okno
    {
        void PytajOdinstaluj(Rzecz r, Odinstalowanie.Wpis x)
        {
            Dzwiek.Graj("menu"); Nakladka(); const double W = 800, H = 356; var kap = Kapsula(new Size(W, H)); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double a, double b, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, a); else Canvas.SetLeft(e, a); Canvas.SetTop(e, b); c.Children.Add(e); }
            var im = new Image { Source = r.Ikona ?? Kolo.Rysunek("programy"), Width = 64, Height = 64 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); if (r.Ikona == null) DajIkone(r, i => { if (i != null) im.Source = i; }); Na(im, 44, 34); var ty = NapisOkna(Tr("Odinstalować ") + x.Nazwa + "?", 30, true, Kolo.Mieta, 0); ty.TextWrapping = TextWrapping.NoWrap; Na(new Przewijany(ty, W - 128 - 50), 128, 44);
            Na(NapisOkna(Tr(x.Pakiet != null ? "Aplikacja zniknie z komputera, nie tylko z Orbita. Zainstalujesz ją znowu ze sklepu Microsoft." : "Program zniknie z komputera, nie tylko z Orbita. Otworzy się jego własny program usuwający i poprowadzi Cię dalej."), 18, false, Kolo.Napis, W - 90), 46, 120); bool lista = NaLiscie(r); if (lista) Na(NapisOkna(Tr("Chcesz tylko schować ikonę? Wybierz „Usuń z listy”, a program zostanie."), 18, false, Kolo.Szary, W - 90), 46, 194);
            var od = Przycisk(Tr("Odinstaluj"), 18, () => { ZamknijNakladke(); Odinstaluj(x); }, false); od.BorderBrush = PanelWindows.Barwa(0xFFFF6B81); od.BorderThickness = new Thickness(2); od.Height = 50; Na(od, 44, H - 84); if (lista) { var us = Przycisk(Tr("Usuń z listy"), 18, () => { ZamknijNakladke(); UsunZListy(r); }, false); us.Height = 50; Na(us, 56 + Szer(od), H - 84); }
            var nie = Przycisk(Tr("Nie, zostaw"), 18, ZamknijNakladke, true); nie.Height = 50; Na(nie, 44, H - 84, true); NaSrodek(kap, W, H); nie.Focus();
        }
        void Odinstaluj(Odinstalowanie.Wpis x) => ThreadPool.QueueUserWorkItem(_ =>
        {
            string b = null; if (x.Pakiet != null)
            {
                Dispatcher.BeginInvoke(new Action(() => Powiedz(Tr("Odinstalowuję: ") + x.Nazwa))); try { b = Odinstalowanie.UsunPakiet(x.Pakiet); } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { Dziennik.Blad(ex, "odinstalowanie " + x.Nazwa); b = Tr("Windows nie pozwala usunąć tej aplikacji"); }
                Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; if (b != null) Melduj(Meldunki.Blad, Tr("Nie odinstalowano: ") + x.Nazwa, b); else { Melduj(Meldunki.Gotowe, Tr("Odinstalowany: ") + x.Nazwa, Tr("Nie ma go już na komputerze")); Wczytaj(); } })); return;
            }
            try { var (p, a) = Odinstalowanie.Rozbij(x.Polecenie); Odinstalowanie.Rusz(p, a); }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { b = Tr("Bez zgody Windows nic się nie zmieniło"); } catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is InvalidOperationException || ex is ArgumentException) { Dziennik.Blad(ex, "odinstalowanie " + x.Nazwa); b = Tr("Jego program usuwający się nie otworzył. Zrobisz to w Ustawieniach Windows"); }
            Dispatcher.BeginInvoke(new Action(() => { if (b != null) Melduj(Meldunki.Blad, Tr("Nie odinstalowano: ") + x.Nazwa, b, Tr("Otwórz"), () => Strona("ms-settings:appsfeatures")); else Powiedz(Tr("Otwieram program usuwający: ") + x.Nazwa); })); if (b != null) return;
            // „odinstalowany” dopiero, gdy Windows skreśli go ze swojego spisu; kto się rozmyśli, nie zobaczy nic
            for (int i = 0; i < 300 && !zamyka; i++) { Thread.Sleep(3000); if (Odinstalowanie.Jest(x)) continue; Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; Melduj(Meldunki.Gotowe, Tr("Odinstalowany: ") + x.Nazwa, Tr("Nie ma go już na komputerze")); Wczytaj(); })); return; }
        });
        bool NaLiscie(Rzecz r) => Wszystko.Any(x => x.Id == r.Id) && !U.Usuniete.Contains(r.Id) && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && !U.Wlasne.ContainsKey(r.Otworz);
        void UsunZListy(Rzecz r) { U.Usuniete.Add(r.Id); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Powiedz(Tr(r.Program ? "Usunięte z listy. Program został w komputerze. Wróci z Ustawień." : "Usunięte z listy. Plik został na dysku. Wróci z Ustawień.")); }
    }
}
