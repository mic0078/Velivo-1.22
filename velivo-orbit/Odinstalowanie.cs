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
        internal sealed class Wpis { internal string Klucz, Nazwa, Polecenie, Ikona, Folder, Pakiet; internal bool Uzytkownika, Stary; internal long Rozmiar; internal DateTime Od; }   // Rozmiar i Od z zapisów Windows; 0 = nie podał
        const string Spis = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        internal static Func<List<Wpis>> Czyta = Czytaj; internal static Action<string, string> Rusz = (plik, arg) => { if (Paczka.PrzezPulpit(plik, arg)) return; string f = null; if (plik.Length > 2 && plik[1] == ':') f = Path.GetDirectoryName(plik); using (Process.Start(new ProcessStartInfo(plik, arg) { UseShellExecute = true, WorkingDirectory = f ?? "" })) { } };
        // spis z pamięci, żeby kula była od razu; świeży odczyt go odnawia
        static volatile List<Wpis> spis; internal static Wpis ZPamieci(Rzecz r) => spis == null ? null : Znajdz(r, spis); internal static Wpis Swiezo(Rzecz r) { spis = Czyta(); return Znajdz(r, spis); } internal static List<Wpis> Odswiez() => spis = Czyta(); internal static void Przygotuj() => System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { spis = Czyta(); } catch (Exception ex) { Dziennik.Blad(ex, "spis programów"); } });
        static RegistryKey Korzen(bool uzytkownika, bool stary) => RegistryKey.OpenBaseKey(uzytkownika ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, stary ? RegistryView.Registry32 : RegistryView.Registry64);
        static List<Wpis> Czytaj()
        {
            var l = new List<Wpis>(); foreach (var (uz, st) in new[] { (false, false), (false, true), (true, false) }) using (var m = Korzen(uz, st)) using (var s = m.OpenSubKey(Spis)) foreach (var n in s?.GetSubKeyNames() ?? new string[0]) using (var k = s.OpenSubKey(n))
            {
                string T(string w) => (k.GetValue(w)?.ToString() ?? "").Trim(); if (k == null || T("DisplayName") == "" || T("SystemComponent") == "1" || T("NoRemove") == "1" || T("ParentKeyName") != "") continue;
                var p = T("UninstallString"); if (T("WindowsInstaller") == "1" && Regex.IsMatch(n, @"^\{[0-9A-Fa-f-]{36}\}$")) p = "msiexec.exe /X" + n;   // zapisane polecenie pakietu MSI często otwiera zmianę składników zamiast usunięcia
                if (p != "") l.Add(new Wpis { Klucz = n, Nazwa = T("DisplayName"), Polecenie = p, Ikona = Plik(T("DisplayIcon")), Folder = T("InstallLocation").Trim('"').TrimEnd('\\'), Uzytkownika = uz, Stary = st, Rozmiar = k.GetValue("EstimatedSize") is int kb && kb > 0 ? kb * 1024L : 0, Od = DateTime.TryParseExact(T("InstallDate"), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var od) ? od : default });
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
        static readonly List<string> _wspolne = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments }.Select(Environment.GetFolderPath).Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") }).Where(x => x.Length > 3).ToList();
        internal static bool Wlasny(string f) => f.Length > 3 && f[1] == ':' && !FolderyTarczy.Windows(f) && !_wspolne.Any(x => (x + "\\").StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase));
        static readonly Regex _wersja = new Regex(@"\(.*?\)|\b(x64|x86|64-?bit|32-?bit|64 bit|32 bit|wersja|version|v?\d+(\.\d+)+)\b", RegexOptions.IgnoreCase); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _same = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(); static string Sama(string n) => _same.GetOrAdd(n, x => Czytnik.Klucz(_wersja.Replace(x.Split('\n')[0], " ").Trim()));
        // tytuł gry, nazwa sprzed zmiany przez użytkownika i nazwa skrótu
        static HashSet<string> Nazwy(Rzecz r) => new HashSet<string>(new[] { r.Nazwa, r.Automat, r.Surowa }.Where(x => x != null).Select(Sama).Where(x => x != ""));
        // z kilku skrótów jednego programu ten, który otwiera sam program
        internal static Rzecz Znajdz(Wpis w, List<Rzecz> l) => l.FirstOrDefault(r => Nazwy(r).Contains(Sama(w.Nazwa))) ?? l.FirstOrDefault(r => w.Ikona != "" && w.Ikona.Equals(r.Cel, StringComparison.OrdinalIgnoreCase)) ?? l[0];
        // im pewniejszy ślad, tym wyżej: numer gry w Steam, ta sama ikona co plik programu, ta sama nazwa, folder programu (najgłębszy, bo gry leżą w folderze sklepu)
        internal static Wpis Znajdz(Rzecz r, List<Wpis> l)
        {
            var st = Regex.Match(r.Otworz + " " + r.Cel + " " + r.Arg, @"(?:rungameid/|-applaunch\s+)(\d+)", RegexOptions.IgnoreCase); if (st.Success) return l.FirstOrDefault(w => w.Klucz == "Steam App " + st.Groups[1].Value);
            var n = Nazwy(r); var tenSam = l.FirstOrDefault(w => n.Contains(Sama(w.Nazwa))); var c = r.Cel; if (c.Length < 4 || c[1] != ':' || FolderyTarczy.Windows(c) || Path.GetFileNameWithoutExtension(c).EndsWith("_proxy", StringComparison.OrdinalIgnoreCase)) return tenSam;   // strona jako program wskazuje na przeglądarkę, a nie na siebie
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
        void PytajOdinstaluj(Rzecz r, Odinstalowanie.Wpis x, Zainstalowany z = null)
        {
            Dzwiek.Graj("menu"); const double W = 900; var p = new StackPanel { Width = W - 100 }; Action zdejmij = null; void T(string t, double nad, Brush b) { var n = NapisOkna(t, 18, false, b, W - 100); n.Margin = new Thickness(0, nad, 0, 0); p.Children.Add(n); }
            var im = new Image { Source = r.Ikona ?? Kolo.Rysunek("programy"), Width = 64, Height = 64 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); if (r.Ikona == null && (z == null || z.R != null || x.Ikona != "")) DajIkone(r, i => { if (i != null) im.Source = i; }); var ty = Pion(new Przewijany(Lad(Tr("Odinstalować ") + x.Nazwa + "?", 30, true, Kolo.Mieta), W - 190)); long ile = z?.Rozmiar ?? x.Rozmiar; if (ile > 0) ty.Children.Add(Lad(Tr("Zwolni się około ") + KoszWindows.Rozmiar(ile), 18, false, Kolo.Szary)); ty.Margin = new Thickness(22, 0, 0, 0); var gora = new StackPanel { Orientation = Orientation.Horizontal, Height = 74 }; gora.Children.Add(im); gora.Children.Add(ty); p.Children.Add(gora);
            SprawdzDziala(); var dziala1 = (z?.Rzeczy ?? new List<Rzecz> { r }).FirstOrDefault(Dziala); if (dziala1 != null) p.Children.Add(Ostrzezenie(Tr("Ten program teraz działa."), Tr("Zapisz w nim swoją pracę i zamknij go, zanim go usuniesz."))); if (GryZeSklepow.NaInnym(x)) p.Children.Add(Ostrzezenie(Tr("Ta gra leży na innym komputerze."), Tr("Zniknie także tam. Żeby znowu w nią zagrać, trzeba będzie pobrać ją od nowa."))); if (z != null ? GrupaP(z) == SpisProgramow.Skladniki : SpisProgramow.Skladnik(x.Nazwa)) p.Children.Add(Ostrzezenie(Tr("To składnik Windows."), Tr("Bez niego inne programy mogą przestać się uruchamiać.")));
            T(Tr(x.Pakiet != null ? "Aplikacja zniknie z komputera, nie tylko z Orbita. Zainstalujesz ją znowu ze sklepu Microsoft." : "Program zniknie z komputera, nie tylko z Orbita. Otworzy się jego własny program usuwający. Jeśli zapyta o Twoje ustawienia albo pliki, przeczytaj, zanim się zgodzisz."), 18, Kolo.Napis); bool lista = z == null && NaLiscie(r); if (lista) T(Tr("Chcesz tylko schować ikonę? Wybierz „Usuń z listy”, a program zostanie."), 12, Kolo.Szary);
            var od = LadB(Tr("Odinstaluj"), "odinstaluj", () => { bool tu = programyWidac && x.Pakiet != null; if (tu) zdejmij(); else ZamknijNakladke(); Odinstaluj(x); }, false, 54, 18); od.BorderBrush = PanelWindows.Barwa(0xFFFF6B81); od.BorderThickness = new Thickness(2); var l = new List<Button> { od }; if (lista) l.Add(Przycisk(Tr("Usuń z listy"), 18, () => { ZamknijNakladke(); UsunZListy(r); }, false)); if (dziala1 != null) l.Add(Przycisk(Tr("Przejdź do programu"), 18, () => { ZamknijNakladke(); Otworz(dziala1, Srodek()); }, false));
            PokazPytanie(p, W, l, () => zdejmij(), d => zdejmij = d);
        }
        // w kolejce kilku programów wynik idzie do niej, a osobnych meldunków nie ma
        void Odinstaluj(Odinstalowanie.Wpis x, Action<bool> wynik = null, Func<bool> czeka = null) => ThreadPool.QueueUserWorkItem(_ =>
        {
            string b = null; if (x.Pakiet != null)
            {
                if (wynik == null) Dispatcher.BeginInvoke(new Action(() => Powiedz(Tr("Odinstalowuję: ") + x.Nazwa))); try { b = Odinstalowanie.UsunPakiet(x.Pakiet); } catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { Dziennik.Blad(ex, "odinstalowanie " + x.Nazwa); b = Tr("Windows nie pozwala usunąć tej aplikacji"); }
                Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; if (wynik != null) { wynik(b == null); return; } if (b != null) Melduj(Meldunki.Blad, Tr("Nie odinstalowano: ") + x.Nazwa, b); else { Melduj(Meldunki.Gotowe, Tr("Odinstalowany: ") + x.Nazwa, Tr("Nie ma go już na komputerze")); Wczytaj(); if (programyWidac) CzytajProgramy(); } })); return;
            }
            try { var (p, a) = Odinstalowanie.Rozbij(x.Polecenie); Odinstalowanie.Rusz(p, a); }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { b = Tr("Bez zgody Windows nic się nie zmieniło"); } catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is InvalidOperationException || ex is ArgumentException) { Dziennik.Blad(ex, "odinstalowanie " + x.Nazwa); b = Tr("Jego program usuwający się nie otworzył. Zrobisz to w Ustawieniach Windows"); }
            Dispatcher.BeginInvoke(new Action(() => { if (wynik != null) { if (b != null) wynik(false); return; } if (b != null) Melduj(Meldunki.Blad, Tr("Nie odinstalowano: ") + x.Nazwa, b, Tr("Otwórz"), () => Strona("ms-settings:appsfeatures")); else Powiedz(Tr("Otwieram program usuwający: ") + x.Nazwa); })); if (b != null) return;
            // „odinstalowany” dopiero, gdy Windows skreśli go ze swojego spisu; kto się rozmyśli, nie zobaczy nic
            int co = wynik == null ? 3000 : 1000; for (int i = 0; i < 900000 / co && !zamyka && czeka?.Invoke() != false; i++) { Thread.Sleep(co); if (Odinstalowanie.Jest(x)) continue; Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; if (wynik != null) { wynik(true); return; } Melduj(Meldunki.Gotowe, Tr("Odinstalowany: ") + x.Nazwa, Tr("Nie ma go już na komputerze")); Wczytaj(); if (programyWidac) CzytajProgramy(); })); return; }
        });
        bool NaLiscie(Rzecz r) => Wszystko.Any(x => x.Id == r.Id) && !U.Usuniete.Contains(r.Id) && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && !U.Wlasne.ContainsKey(r.Otworz);
        void UsunZListy(Rzecz r) { U.Usuniete.Add(r.Id); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Powiedz(Tr(r.Program ? "Usunięte z listy. Program został w komputerze. Wróci z Ustawień." : "Usunięte z listy. Plik został na dysku. Wróci z Ustawień.")); }
    }
}
