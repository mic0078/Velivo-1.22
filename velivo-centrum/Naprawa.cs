using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VelivoCentrum
{
    // 🔧 Napraw Velivo (VelivoCentrum.exe --napraw, skrót „Napraw Velivo”): samo po otwarciu, na „coś siedzi, blokuje, nie daje się zainstalować” -
    // zamyka programy, które potrafiły zostać w pamięci, usuwa resztki po odinstalowanych i uruchamia od nowa te, które działały. Programy i dane zostają.
    sealed partial class Centrum
    {
        // 🤖 samo, w tle: program odinstalowany, a wciąż działający (właściciel 2026-12-22: „sam ma to naprawić”). Sprawdzenie co 5 min;
        // sprzątanie dopiero, gdy widać go dwa razy z rzędu - w trakcie instalowania folder też chwilę nie ma wpisu. Zainstalowanych programów nie dotyka.
        static Timer sieroty; static HashSet<string> byly = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void PilnujSierot() => sieroty = new Timer(_ =>
        {
            try
            {
                var progs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"); if (!Directory.Exists(progs)) return;
                var zywe = Zywe();
                var teraz = Directory.GetDirectories(progs, "Velivo*").Where(d => !zywe.Contains(d) && Directory.GetFiles(d, "Velivo*.exe").Any(f => BezZamykania.Contains(Path.GetFileNameWithoutExtension(f)) && Process.GetProcessesByName(Path.GetFileNameWithoutExtension(f)).Length > 0)).ToList();
                bool sprzataj = teraz.Any(byly.Contains); byly = new HashSet<string>(teraz, StringComparer.OrdinalIgnoreCase);
                if (sprzataj) Porzadki_(t => { }, false);
            }
            catch (Exception) { }   // następna próba za 5 minut
        }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5));

        internal void Napraw()
        {
            var w = new Window { Title = Tr("Napraw Velivo"), Width = 800, Height = 450, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, ResizeMode = ResizeMode.CanMinimize };
            var g = new DockPanel { Margin = new Thickness(24) };
            void Gora(UIElement e) { DockPanel.SetDock(e, Dock.Top); g.Children.Add(e); }
            Gora(Txt(Tr("🔧 Napraw Velivo"), 24, null, true));
            var opis = Txt(Tr("Gdy program Velivo się zawiesił, wciąż działa po odinstalowaniu albo nie daje się zainstalować. Zamknę programy Velivo, usunę resztki i uruchomię je od nowa. Twoje programy i dane zostają."), 16); opis.Margin = new Thickness(0, 8, 0, 14); Gora(opis);
            var przyc = new StackPanel { Orientation = Orientation.Horizontal }; Gora(przyc);
            var stan = Txt("", 16, Fg); stan.Margin = new Thickness(0, 12, 0, 8); Gora(stan);
            var log = new ListBox { Background = Field, Foreground = Fg, BorderThickness = new Thickness(0), FontSize = 13 }; g.Children.Add(log);
            void Zapisz(string t) => w.Dispatcher.BeginInvoke(new Action(() => { log.Items.Add(t); log.ScrollIntoView(t); }));
            void Stan(string t, Brush c) => w.Dispatcher.BeginInvoke(new Action(() => { stan.Text = t; stan.Foreground = c; }));
            bool trwa = false; Button go = null, zam = null;
            void Start()
            {
                trwa = true; go.IsEnabled = zam.IsEnabled = false; log.Items.Clear(); Stan(Tr("Naprawiam…"), Fg);
                new Thread(() =>
                {
                    bool ok = true; var wroc = new List<string>();
                    try
                    {
                        foreach (var a in Zainstalowane())
                        {
                            var dir = Path.GetDirectoryName(a.Exe ?? ""); if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                            var exe = Directory.GetFiles(dir, "Velivo*.exe").FirstOrDefault(f => BezZamykania.Contains(Path.GetFileNameWithoutExtension(f)));
                            if (exe == null) continue;
                            var ps = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)); foreach (var x in ps) x.Dispose();
                            if (ps.Length == 0) continue;
                            if (Zamknij(dir, BezZamykania.Contains)) { wroc.Add(exe); Zapisz(Tr("   zamknięty: ") + a.Nazwa); }
                            else { ok = false; Zapisz(Tr("   nie dał się zamknąć: ") + a.Nazwa); }
                        }
                        Porzadki_(Zapisz, false);
                    }
                    catch (Exception ex) { ok = false; Zapisz(Tr("Błąd: ") + ex.Message); }
                    foreach (var e in wroc)   // także po błędzie - to, co działało, wraca
                        try { Process.Start(new ProcessStartInfo(e, "--autostart 0") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(e) }); Zapisz(Tr("   uruchomiony od nowa: ") + Path.GetFileNameWithoutExtension(e)); }
                        catch (Exception ex) { ok = false; Zapisz(Tr("Błąd: ") + ex.Message); }
                    Stan(ok ? Tr("✅ Gotowe. Możesz teraz instalować i używać programów Velivo.") : Tr("Nie wszystko się udało. Uruchom komputer ponownie i otwórz „Napraw Velivo” jeszcze raz."), ok ? OnFg : Warn);
                    w.Dispatcher.BeginInvoke(new Action(() => { trwa = false; go.IsEnabled = zam.IsEnabled = true; }));
                }) { IsBackground = true }.Start();
            }
            go = Btn(Tr("🔧 Napraw jeszcze raz"), Start, Accent);
            zam = Btn(Tr("Zamknij"), () => w.Close());
            foreach (var b in new[] { go, zam }) { b.FontSize = 18; b.Padding = new Thickness(24, 12, 24, 12); przyc.Children.Add(b); }
            w.Content = g;
            w.Closing += (s, e) => { if (trwa) e.Cancel = true; };
            w.Closed += (s, e) => Application.Current.Shutdown();
            w.Show(); w.Activate(); Start();   // samo, bez klikania (właściciel 2026-12-22)
        }
    }
}
