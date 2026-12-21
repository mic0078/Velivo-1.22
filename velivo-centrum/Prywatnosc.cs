using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace VelivoCentrum
{
    // 🔒 prywatność (makieta dokumentacja/makieta-centrum-prywatnosc.html): co Windows wysyła do Microsoftu i co da się wyłączyć.
    // Stan każdej pozycji odczytywany z systemu (rejestr, usługa). Ustawienia komputera (HKLM, usługa) zmienia ten sam program uruchomiony
    // z uprawnieniami administratora (--prywatnosc), ustawienia użytkownika - zwykły Centrum (właściwy profil). Windows Update i licencja - nigdy.
    sealed partial class Centrum
    {
        sealed class Pryw
        {
            public string Id, Nazwa, Zablok, Otwarte;
            public Func<bool?> Stan;            // true zablokowane, false aktywne, null - tego Windows nie ma
            public Action<bool> Admin, User;    // true blokuj, false przywróć
        }
        const string PolW = @"SOFTWARE\Policies\Microsoft\Windows\";
        static RegistryKey Baza(RegistryHive h) => RegistryKey.OpenBaseKey(h, RegistryView.Registry64);
        static int? Rd(RegistryHive h, string path, string name)
        {
            try { using (var b = Baza(h)) using (var k = b.OpenSubKey(path)) return k?.GetValue(name) is int v ? v : (int?)null; } catch (Exception) { return null; }
        }
        static void Wr(RegistryHive h, string path, string name, int? v)   // null - usuń (wraca ustawienie Windows)
        {
            using (var b = Baza(h))
            {
                if (v == null) { using (var k = b.OpenSubKey(path, true)) k?.DeleteValue(name, false); }
                else using (var k = b.CreateSubKey(path)) k.SetValue(name, v.Value, RegistryValueKind.DWord);
            }
        }
        static int Build { get { try { using (var b = Baza(RegistryHive.LocalMachine)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return int.TryParse(k?.GetValue("CurrentBuild") as string, out var n) ? n : 0; } catch (Exception) { return 0; } } }
        static string Edycja { get { try { using (var b = Baza(RegistryHive.LocalMachine)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return k?.GetValue("EditionID") as string ?? ""; } catch (Exception) { return ""; } } }
        // dane diagnostyczne: 0 (wyłączone) przyjmują tylko Enterprise / Education / IoT / Server; Home i Pro traktują 0 jak 1 („wymagane”)
        static bool ZeroMozliwe => new[] { "Enterprise", "Education", "IoT", "Server" }.Any(e => Edycja.IndexOf(e, StringComparison.OrdinalIgnoreCase) >= 0);
        static int MinDane => ZeroMozliwe ? 0 : 1;
        static string NazwaWindows
        {
            get
            {
                var e = Edycja; string n = e.StartsWith("Core", StringComparison.OrdinalIgnoreCase) ? "Home" : e == "Professional" ? "Pro" : e == "ProfessionalWorkstation" ? "Pro for Workstations" : e == "ProfessionalEducation" ? "Pro Education" : e;
                return "Windows " + (Build >= 22000 ? "11" : "10") + " " + n;
            }
        }
        static void Sc(string args) { try { using (var p = Process.Start(new ProcessStartInfo("sc.exe", args) { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(15000); } catch (Exception) { } }

        static readonly Pryw[] PrywLista =
        {
            new Pryw { Id = "diag", Nazwa = Tr("Usługa telemetrii (DiagTrack)"),
                Zablok = Tr("Wysyłanie danych o działaniu komputera do Microsoftu – usługa zatrzymana i wyłączona."),
                Otwarte = Tr("Usługa „Środowisko użytkownika i telemetria” działa i wysyła dane o komputerze do Microsoftu."),
                Stan = () => { var s = Rd(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\DiagTrack", "Start"); return s == null ? (bool?)null : s == 4; },
                Admin = on => { if (on) { Sc("stop DiagTrack"); Sc("config DiagTrack start= disabled"); } else { Sc("config DiagTrack start= auto"); Sc("start DiagTrack"); } } },
            new Pryw { Id = "dane", Nazwa = Tr("Dane diagnostyczne"),
                Zablok = "", Otwarte = "",   // opis zależy od wersji Windows - PrywOpis
                Stan = () => { var v = Rd(RegistryHive.LocalMachine, PolW + "DataCollection", "AllowTelemetry"); return v != null && v <= MinDane; },
                Admin = on => Wr(RegistryHive.LocalMachine, PolW + "DataCollection", "AllowTelemetry", on ? MinDane : (int?)null) },
            new Pryw { Id = "reklama", Nazwa = Tr("Identyfikator reklamowy"),
                Zablok = Tr("Programy nie dopasowują reklam do Ciebie."),
                Otwarte = Tr("Programy mogą używać Twojego identyfikatora, żeby dopasować reklamy."),
                Stan = () => Rd(RegistryHive.LocalMachine, PolW + "AdvertisingInfo", "DisabledByGroupPolicy") == 1 || Rd(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled") == 0,
                Admin = on => Wr(RegistryHive.LocalMachine, PolW + "AdvertisingInfo", "DisabledByGroupPolicy", on ? 1 : (int?)null),
                User = on => Wr(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", on ? 0 : 1) },
            new Pryw { Id = "historia", Nazwa = Tr("Historia działań i dopasowane środowiska"),
                Zablok = Tr("Windows nie zapisuje, czego używasz, i nie podpowiada na podstawie danych diagnostycznych."),
                Otwarte = Tr("Windows zapisuje, czego używasz, i podpowiada na tej podstawie."),
                Stan = () => Rd(RegistryHive.LocalMachine, PolW + "System", "PublishUserActivities") == 0 && Rd(RegistryHive.LocalMachine, PolW + "System", "UploadUserActivities") == 0
                    && Rd(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled") == 0,
                Admin = on => { foreach (var n in new[] { "EnableActivityFeed", "PublishUserActivities", "UploadUserActivities" }) Wr(RegistryHive.LocalMachine, PolW + "System", n, on ? 0 : (int?)null); },
                User = on => Wr(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", on ? 0 : 1) },
            new Pryw { Id = "bing", Nazwa = Tr("Bing w wyszukiwaniu Start"),
                Zablok = Tr("To, co wpisujesz w Start, nie idzie do internetu – szuka tylko w komputerze (działa po ponownym zalogowaniu)."),
                Otwarte = Tr("To, co wpisujesz w Start, idzie też do Bing (wyniki z internetu)."),
                Stan = () => Rd(RegistryHive.CurrentUser, PolW + "Explorer", "DisableSearchBoxSuggestions") == 1,
                Admin = on => Wr(RegistryHive.CurrentUser, PolW + "Explorer", "DisableSearchBoxSuggestions", on ? 1 : (int?)null),   // zasady użytkownika: zapis tylko jako administrator
                User = on => Wr(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", on ? 0 : (int?)null) },
            new Pryw { Id = "copilot", Nazwa = "Copilot",
                Zablok = Tr("Asystent Microsoftu wyłączony (aplikacja Copilot, jeśli zainstalowana, nie wysyła nic, dopóki jej nie otworzysz)."),
                Otwarte = Tr("Asystent Microsoftu w Windows włączony."),
                Stan = () => Rd(RegistryHive.CurrentUser, PolW + "WindowsCopilot", "TurnOffWindowsCopilot") == 1 || Rd(RegistryHive.LocalMachine, PolW + "WindowsCopilot", "TurnOffWindowsCopilot") == 1,
                Admin = on => { Wr(RegistryHive.LocalMachine, PolW + "WindowsCopilot", "TurnOffWindowsCopilot", on ? 1 : (int?)null); Wr(RegistryHive.CurrentUser, PolW + "WindowsCopilot", "TurnOffWindowsCopilot", on ? 1 : (int?)null); } },
            new Pryw { Id = "recall", Nazwa = Tr("Recall (zrzuty ekranu co kilka sekund)"),
                Zablok = Tr("Windows nie robi i nie zapisuje zrzutów ekranu."), Otwarte = Tr("Windows może co kilka sekund zapisywać zrzuty ekranu do przeszukiwania."),
                Stan = () => !RecallJest() ? (bool?)null : Rd(RegistryHive.LocalMachine, PolW + "WindowsAI", "DisableAIDataAnalysis") == 1 || Rd(RegistryHive.CurrentUser, PolW + "WindowsAI", "DisableAIDataAnalysis") == 1,
                Admin = on => { Wr(RegistryHive.LocalMachine, PolW + "WindowsAI", "DisableAIDataAnalysis", on ? 1 : (int?)null); Wr(RegistryHive.LocalMachine, PolW + "WindowsAI", "AllowRecallEnablement", on ? 0 : (int?)null); Wr(RegistryHive.CurrentUser, PolW + "WindowsAI", "DisableAIDataAnalysis", on ? 1 : (int?)null); } },
        };
        // Recall jest tylko w Windows 11 24H2 na komputerach Copilot+ (składnik systemowy AIX)
        static bool RecallJest() { try { return Build >= 26100 && Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps"), "MicrosoftWindows.Client.AIX_*").Length > 0; } catch (Exception) { return false; } }
        static string PrywOpis(Pryw p, bool on) => p.Id != "dane" ? (on ? p.Zablok : p.Otwarte)
            : on ? (ZeroMozliwe ? Tr("Wyłączone – Windows nie wysyła danych diagnostycznych.") : Tr("Ustawione na „wymagane” – mniej się w Windows Home/Pro nie da (zero tylko w Enterprise/Education)."))
                 : Tr("Windows wysyła też opcjonalne dane diagnostyczne (strony, aplikacje, użycie).");

        // ids zablokowanych przez Velivo - pozycja z tej listy, która znów jest aktywna = „wróciło” (np. po aktualizacji Windows)
        const string KluczC = @"Software\Velivo\Centrum";
        static HashSet<string> Zablokowane
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(KluczC)) return new HashSet<string>(((k?.GetValue("prywatnosc") as string) ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); } catch (Exception) { return new HashSet<string>(); } }
            set { try { using (var k = Registry.CurrentUser.CreateSubKey(KluczC)) k.SetValue("prywatnosc", string.Join(",", value)); } catch (Exception) { } }
        }
        static List<Pryw> Wrocilo() { var z = Zablokowane; return PrywLista.Where(p => z.Contains(p.Id) && p.Stan() == false).ToList(); }

        // proces z uprawnieniami administratora: VelivoCentrum.exe --prywatnosc z:diag,dane / p:diag,dane
        public static int PrywatnoscAdmin(string arg)
        {
            if (arg == null || arg.Length < 2) return 2;
            bool on = arg[0] == 'z'; var ids = new HashSet<string>(arg.Substring(2).Split(','));
            int bl = 0;
            foreach (var p in PrywLista.Where(x => ids.Contains(x.Id))) { try { p.Admin?.Invoke(on); } catch (Exception) { bl++; } }
            return bl;
        }

        // zmiana: najpierw ustawienia użytkownika (ten profil), potem jedno „Tak” Windows na ustawienia komputera
        async Task<string> PrywZmien(IEnumerable<Pryw> co, bool on)
        {
            var l = co.ToList(); if (l.Count == 0) return null;
            foreach (var p in l) try { p.User?.Invoke(on); } catch (Exception) { }
            var z = Zablokowane; foreach (var p in l) { if (on) z.Add(p.Id); else z.Remove(p.Id); } Zablokowane = z;
            var adm = l.Where(p => p.Admin != null).ToList(); if (adm.Count == 0) return null;
            return await Task.Run(() =>
            {
                try
                {
                    using (var pr = Process.Start(new ProcessStartInfo(ExePath, "--prywatnosc " + (on ? "z:" : "p:") + string.Join(",", adm.Select(p => p.Id))) { UseShellExecute = true, Verb = "runas" }))
                    { pr.WaitForExit(60000); return pr.HasExited && pr.ExitCode == 0 ? null : Tr("Część ustawień nie dała się zmienić."); }
                }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return Tr("Bez zgody administratora ustawienia komputera zostały bez zmian."); }
                catch (Exception ex) { return Tr("Nie udało się: ") + ex.Message; }
            });
        }

        Window prywWin;
        public void Prywatnosc()
        {
            if (prywWin != null) { if (prywWin.WindowState == WindowState.Minimized) prywWin.WindowState = WindowState.Normal; prywWin.Activate(); return; }
            var w = prywWin = new Window { Title = Tr("Velivo Centrum – prywatność"), Width = 780, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, Icon = IconOf(ExePath) };
            w.Closed += (s, e) => prywWin = null;
            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(Txt(Tr("🔒 Prywatność – śledzenie przez Microsoft"), 17, null, true));
            root.Children.Add(Txt(Tr("Co Windows wysyła do Microsoftu i co możesz wyłączyć. Stan każdej pozycji Centrum odczytuje z systemu (nie zgaduje). Zmiany wymagają zgody administratora 🔑. Każdą da się cofnąć."), 11.5, Dim));
            var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 10, 0, 6) };
            var rows = new StackPanel();
            var info = Txt("", 12, Dim); info.Margin = new Thickness(0, 4, 0, 0);
            root.Children.Add(tiles); root.Children.Add(rows);
            var btns = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            root.Children.Add(btns); root.Children.Add(info);
            var note = new Border { Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x1A, 0x10)), BorderBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x4A, 0x1A)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 10, 0, 0),
                Child = Txt(Tr("⚠ Nie blokuje Windows Update ani sprawdzania licencji – ich wyłączenie psuje system i bezpieczeństwo. Duża aktualizacja Windows może coś przywrócić – Centrum sprawdza co 6 godzin i pokazuje, co wróciło."), 12, new SolidColorBrush(Color.FromRgb(0xE8, 0xD9, 0xA8))) };
            root.Children.Add(note);
            bool zajety = false;
            Action fill = null;
            async void Zmien(IEnumerable<Pryw> co, bool on)
            {
                if (zajety) return; zajety = true; info.Foreground = Dim; info.Text = Tr("Zmieniam… (Windows zapyta o zgodę administratora)");
                var err = await PrywZmien(co, on); zajety = false;
                fill(); info.Foreground = err == null ? OnFg : Warn; info.Text = err ?? Tr("✓ Zrobione – stan powyżej odczytany z systemu.");
            }
            Border Tile(string big, Brush c, string small, Action klik = null)
            {
                var sp = new StackPanel(); sp.Children.Add(Txt(big, 18, c, true));
                var t = Txt(small, 11.5, Dim); if (klik != null) { t.TextDecorations = TextDecorations.Underline; t.Cursor = Cursors.Hand; t.MouseLeftButtonUp += (s, e) => klik(); }
                sp.Children.Add(t);
                return new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 8, 0), Child = sp };
            }
            fill = () =>
            {
                tiles.Children.Clear(); rows.Children.Clear();
                var z = Zablokowane; var stany = PrywLista.Select(p => (p, s: p.Stan())).ToList();
                int jest = stany.Count(x => x.s != null), zab = stany.Count(x => x.s == true); var wr = stany.Where(x => x.s == false && z.Contains(x.p.Id)).Select(x => x.p).ToList();
                tiles.Children.Add(Tile(zab + Tr(" z ") + jest, zab == jest ? OnFg : Fg, "zablokowane"));
                tiles.Children.Add(wr.Count > 0 ? Tile(wr.Count.ToString(), Warn, Tr("wróciło (np. po aktualizacji Windows) – zablokuj znowu"), () => Zmien(wr, true)) : Tile("0", Dim, Tr("nic nie wróciło")));
                tiles.Children.Add(Tile(NazwaWindows, Fg, Tr("najniższy możliwy poziom danych: ") + (ZeroMozliwe ? Tr("„wyłączone”") : Tr("„wymagane”"))));
                foreach (var (p, s) in stany)
                {
                    var row = new DockPanel { LastChildFill = true };
                    string st = s == null ? Tr("– brak") : s == true ? (p.Id == "dane" && !ZeroMozliwe ? Tr("✓ najniżej") : Tr("✓ zablokowane")) : z.Contains(p.Id) ? Tr("✗ wróciło") : Tr("✗ aktywne");
                    var stT = Txt(st, 12, s == null ? Dim : s == true ? OnFg : Warn, true); stT.Width = 118; DockPanel.SetDock(stT, Dock.Left); row.Children.Add(stT);
                    // przełącznik: niebieski = zablokowane
                    var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, HorizontalAlignment = s == true ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3, 0, 3, 0) };
                    var sw = new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Background = s == true ? new SolidColorBrush(Color.FromRgb(0x2F, 0x7D, 0xE1)) : new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x52)), Child = knob, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
                    if (s == null) sw.Opacity = 0.35;
                    else { sw.Cursor = Cursors.Hand; var pp = p; bool cel = s != true; sw.ToolTip = cel ? Tr("Kliknij – zablokuj") : Tr("Kliknij – przywróć ustawienie Windows"); sw.MouseLeftButtonUp += (o, e) => Zmien(new[] { pp }, cel); }
                    DockPanel.SetDock(sw, Dock.Right); row.Children.Add(sw);
                    var t = new StackPanel(); t.Children.Add(Txt(p.Nazwa, 13, null, true));
                    t.Children.Add(Txt(s == null ? Tr("Ten Windows go nie ma – nie ma czego wyłączać.") : s == false && z.Contains(p.Id) ? Tr("Windows włączył to znowu (np. po aktualizacji). ") + PrywOpis(p, false) : PrywOpis(p, s == true), 11.5, Dim));
                    row.Children.Add(t);
                    rows.Children.Add(new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6), Child = row });
                }
            };
            btns.Children.Add(Btn(Tr("🔒 Zablokuj wszystko"), () => Zmien(PrywLista.Where(p => p.Stan() == false), true), Accent));
            btns.Children.Add(Btn(Tr("↺ Przywróć ustawienia Windows"), () =>
            {
                if (MessageBox.Show(w, Tr("Przywrócić wszystkie ustawienia prywatności do domyślnych ustawień Windows?\n\nWindows znów będzie wysyłać dane diagnostyczne, pokazywać wyniki Bing w Start itd."), Tr("Velivo Centrum"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    Zmien(PrywLista.Where(p => p.Stan() == true || Zablokowane.Contains(p.Id)), false);
            }));
            btns.Children.Add(Btn(Tr("🔄 Sprawdź teraz"), () => { fill(); info.Foreground = Dim; info.Text = Tr("Sprawdzone ") + DateTime.Now.ToString("HH:mm:ss") + "."; }));
            fill();
            w.Content = root; w.Show(); w.Activate();
        }
    }
}
