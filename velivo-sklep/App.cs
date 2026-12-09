using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Velivo;

namespace VelivoSklep
{
    static class Start
    {
        [STAThread] static void Main() { var a = new Application(); a.Run(new Okno()); }
    }

    // okno 16:9: programy z tozsamosc.txt (ProduktId) po lewej, stan i wysyłka po prawej
    sealed class Okno : Window
    {
        static readonly string Dane = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Sklep");
        static readonly string KontoPlik = Path.Combine(Dane, "konto.dat");
        readonly string repo = ZnajdzRepo();
        readonly StackPanel lista = new StackPanel(), kroki = new StackPanel();
        readonly TextBlock tytul = T("", 18, true), stan = T("", 13), konto = T("", 12);
        readonly TextBox log = new TextBox(), notatka = new TextBox();
        string wybrany; bool pracuje;

        public Okno()
        {
            Title = "Velivo Sklep"; Width = 1120; Height = 630; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = VelivoTlo.Tlo(); Foreground = VelivoTlo.Tekst; FontFamily = new FontFamily("Segoe UI");
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var lewa = new StackPanel { Margin = new Thickness(14) };
            lewa.Children.Add(T("🛍 Velivo Sklep", 20, true)); lewa.Children.Add(T("Programy w Microsoft Store", 12, false, VelivoTlo.Szary));
            lista.Margin = new Thickness(0, 12, 0, 12); lewa.Children.Add(lista);
            lewa.Children.Add(konto); lewa.Children.Add(Przycisk("🔑 Konto Partner Center", UstawKonto));
            g.Children.Add(Karta(lewa, new Thickness(10)));

            var prawa = new DockPanel { Margin = new Thickness(0, 10, 10, 10) };
            var gora = new StackPanel(); gora.Children.Add(tytul); gora.Children.Add(stan);
            var g1 = Karta(gora, new Thickness(0, 0, 0, 10)); DockPanel.SetDock(g1, Dock.Top); prawa.Children.Add(g1);
            kroki.Children.Add(T("Wyślij nową wersję", 14, true));
            kroki.Children.Add(T("1. Budowa paczki z najnowszego kodu  2. Podmiana paczki w zgłoszeniu (stara znika)  3. Wysłanie do certyfikacji", 12, false, VelivoTlo.Szary));
            kroki.Children.Add(T("Notatka dla testerów Microsoft:", 12));
            notatka.Text = "Update: fixes and improvements. No new capabilities."; Pole(notatka); kroki.Children.Add(notatka);
            var rz = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            rz.Children.Add(Przycisk("🚀 Zbuduj i wyślij", () => Wysylka(true), true));
            rz.Children.Add(Przycisk("📦 Wyślij gotową paczkę", () => Wysylka(false)));
            rz.Children.Add(Przycisk("🔄 Odśwież stan", () => _ = Odswiez()));
            rz.Children.Add(Przycisk("🌐 Partner Center", () => Otworz("https://partner.microsoft.com/dashboard/products/" + Produkt(wybrany))));
            kroki.Children.Add(rz);
            var g2 = Karta(kroki, new Thickness(0, 0, 0, 10)); DockPanel.SetDock(g2, Dock.Top); prawa.Children.Add(g2);
            log.IsReadOnly = true; log.TextWrapping = TextWrapping.Wrap; log.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; Pole(log); log.FontFamily = new FontFamily("Consolas");
            prawa.Children.Add(Karta(log, new Thickness(0)));
            Grid.SetColumn(prawa, 1); g.Children.Add(prawa);
            Content = g;
            Programy(); PokazKonto();
            if (repo == null) Log("Nie znalazłem folderu Velivo z plikiem zbuduj-sklep.ps1 – uruchom program z folderu Velivo albo z build\\sklep-narzedzie.");
        }

        static string ZnajdzRepo()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "zbuduj-sklep.ps1"))) return d.FullName;
            const string dom = @"D:\Velivo 1.24 folder dla claude"; return File.Exists(Path.Combine(dom, "zbuduj-sklep.ps1")) ? dom : null;
        }

        string Produkt(string p)
        {
            if (repo == null || p == null) return null;
            var f = Path.Combine(repo, "sklep", p, "tozsamosc.txt"); if (!File.Exists(f)) return null;
            var w = File.ReadAllLines(f).Select(l => l.Split('=', 2)).FirstOrDefault(x => x.Length == 2 && x[0].Trim() == "ProduktId");
            return w?[1].Trim();
        }

        void Programy()
        {
            lista.Children.Clear(); if (repo == null) return;
            foreach (var d in Directory.GetDirectories(Path.Combine(repo, "sklep")).Select(Path.GetFileName).Where(n => File.Exists(Path.Combine(repo, "sklep", n, "AppxManifest.xml"))))
            {
                var id = Produkt(d); var n = d;
                var b = Przycisk(d + "\n" + (id != null ? "Microsoft Store: " + id : "brak ProduktId w tozsamosc.txt"), () => { wybrany = n; Programy(); _ = Odswiez(); });
                b.HorizontalAlignment = HorizontalAlignment.Stretch; if (d == wybrany) b.Background = VelivoTlo.Zaznaczone;
                lista.Children.Add(b);
            }
            if (wybrany == null && lista.Children.Count > 0) { wybrany = Directory.GetDirectories(Path.Combine(repo, "sklep")).Select(Path.GetFileName).FirstOrDefault(n => Produkt(n) != null); if (wybrany != null) { Programy(); _ = Odswiez(); } }
        }

        string Paczka(string p) => repo == null ? null : new DirectoryInfo(Path.Combine(repo, "build", "sklep", p)).Exists
            ? new DirectoryInfo(Path.Combine(repo, "build", "sklep", p)).GetFiles("*.msix").OrderByDescending(f => f.LastWriteTime).FirstOrDefault()?.FullName : null;

        async Task Odswiez()
        {
            tytul.Text = "Velivo " + wybrany; var pk = Paczka(wybrany);
            var dysk = pk != null ? $"Na dysku: {Path.GetFileName(pk)} ({File.GetLastWriteTime(pk):d.MM HH:mm})" : "Na dysku: brak paczki – kliknij „Zbuduj i wyślij”";
            var id = Produkt(wybrany); var api = Api();
            if (id == null) { stan.Text = "Ten program nie ma jeszcze nazwy w sklepie (dopisz ProduktId= w sklep\\" + wybrany + "\\tozsamosc.txt).\n" + dysk; return; }
            if (api == null) { stan.Text = "Wpisz konto Partner Center (przycisk po lewej).\n" + dysk; return; }
            stan.Text = "Sprawdzam stan w sklepie…\n" + dysk;
            try { stan.Text = "Microsoft Store: " + await api.Stan(id) + "\n" + dysk; }
            catch (Exception e) { stan.Text = "Nie udało się sprawdzić stanu: " + e.Message + "\n" + dysk; }
        }

        async void Wysylka(bool buduj)
        {
            if (pracuje) return;
            var id = Produkt(wybrany); var api = Api();
            if (id == null || api == null) { _ = Odswiez(); return; }
            pracuje = true; log.Clear();
            try
            {
                if (buduj)
                {
                    Log("Buduję paczkę " + wybrany + "…");
                    var kod = await Uruchom("-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(repo, "zbuduj-sklep.ps1") + "\" -Program " + wybrany);
                    if (kod != 0) throw new Exception("Budowa paczki nie powiodła się – komunikat powyżej.");
                }
                var pk = Paczka(wybrany) ?? throw new Exception("Brak gotowej paczki – kliknij „Zbuduj i wyślij”.");
                Log("Paczka: " + Path.GetFileName(pk));
                var n = notatka.Text; await api.WyslijPaczke(id, pk, n, s => Dispatcher.Invoke(() => Log(s)));
            }
            catch (Exception e) { Log("❌ " + e.Message); }
            finally { pracuje = false; _ = Odswiez(); }
        }

        Task<int> Uruchom(string argumenty)
        {
            var exe = File.Exists(@"C:\Program Files\PowerShell\7\pwsh.exe") ? @"C:\Program Files\PowerShell\7\pwsh.exe" : "powershell.exe";
            var p = new Process { StartInfo = new ProcessStartInfo(exe, argumenty) { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 }, EnableRaisingEvents = true };
            var t = new TaskCompletionSource<int>();
            p.OutputDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Dispatcher.Invoke(() => Log(e.Data)); };
            p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Dispatcher.Invoke(() => Log(e.Data)); };
            p.Exited += (s, e) => t.TrySetResult(p.ExitCode);
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            return t.Task;
        }

        // konto: Tenant ID, Client ID, klucz - zaszyfrowane dla tego użytkownika Windows (DPAPI), nigdzie nie wysyłane poza logowanie Microsoft
        string[] Konto()
        {
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(KontoPlik), null, DataProtectionScope.CurrentUser)).Split('\n'); } catch { return null; }
        }
        Api Api() { var k = Konto(); return k?.Length == 3 ? new Api(k[0], k[1], k[2]) : null; }
        void PokazKonto() { konto.Text = Konto() != null ? "● konto Partner Center zapisane" : "○ brak konta Partner Center"; konto.Foreground = Konto() != null ? Brushes.LightGreen : VelivoTlo.Szary; }

        void UstawKonto()
        {
            var w = new Window { Title = "Konto Partner Center", Width = 640, Height = 360, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = VelivoTlo.Tlo(), Foreground = VelivoTlo.Tekst, ResizeMode = ResizeMode.NoResize };
            var s = new StackPanel { Margin = new Thickness(16) };
            s.Children.Add(T("Partner Center → ⚙ Account settings → User management → Microsoft Entra applications → Twoja aplikacja (rola Manager) → Add new key", 12, false, VelivoTlo.Szary));
            TextBox Wiersz(string n) { s.Children.Add(T(n, 12)); var t = new TextBox(); Pole(t); s.Children.Add(t); return t; }
            var a = Wiersz("Tenant ID"); var b = Wiersz("Client ID"); s.Children.Add(T("Key (klucz)", 12)); var c = new PasswordBox { Background = VelivoTlo.Pole, Foreground = VelivoTlo.Tekst, BorderBrush = VelivoTlo.Linia, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 2, 0, 8) }; s.Children.Add(c);
            var k = Konto(); if (k?.Length == 3) { a.Text = k[0]; b.Text = k[1]; }
            s.Children.Add(Przycisk("💾 Zapisz", () =>
            {
                var klucz = c.Password.Length > 0 ? c.Password : k?.Length == 3 ? k[2] : "";
                if (a.Text.Trim() == "" || b.Text.Trim() == "" || klucz == "") { MessageBox.Show(w, "Wpisz wszystkie trzy wartości.", "Velivo Sklep"); return; }
                Directory.CreateDirectory(Dane);
                File.WriteAllBytes(KontoPlik, ProtectedData.Protect(Encoding.UTF8.GetBytes(a.Text.Trim() + "\n" + b.Text.Trim() + "\n" + klucz.Trim()), null, DataProtectionScope.CurrentUser));
                w.Close(); PokazKonto(); _ = Odswiez();
            }, true));
            w.Content = s; w.ShowDialog();
        }

        void Log(string s) { log.AppendText($"{DateTime.Now:HH:mm:ss} {s}\n"); log.ScrollToEnd(); }
        static void Otworz(string u) { try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { } }

        static TextBlock T(string s, double r, bool b = false, Brush k = null) => new TextBlock { Text = s, FontSize = r, FontWeight = b ? FontWeights.SemiBold : FontWeights.Normal, Foreground = k ?? VelivoTlo.Tekst, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) };
        static Border Karta(UIElement e, Thickness m) => new Border { Child = e, Background = VelivoTlo.Karta, CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = m };
        static void Pole(TextBox t) { t.Background = VelivoTlo.Pole; t.Foreground = VelivoTlo.Tekst; t.BorderBrush = VelivoTlo.Linia; t.CaretBrush = VelivoTlo.Tekst; t.Padding = new Thickness(6, 4, 6, 4); t.Margin = new Thickness(0, 2, 0, 8); }

        // przycisk Velivo: Border z własnym kolorem najechania (nigdy zwykły Button WPF)
        static Border Przycisk(string s, Action a, bool glowny = false)
        {
            var tlo = glowny ? VelivoTlo.K(0xFF, 0x00, 0x8C, 0x96) : VelivoTlo.K(0xFF, 0x2A, 0x2F, 0x55);
            var b = new Border { Child = new TextBlock { Text = s, Foreground = VelivoTlo.Tekst, FontWeight = glowny ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }, Background = tlo, CornerRadius = new CornerRadius(7), Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(0, 4, 8, 4), Cursor = Cursors.Hand };
            b.MouseEnter += (o, e) => { if (b.Background != VelivoTlo.Zaznaczone) b.Background = VelivoTlo.Najechane; };
            b.MouseLeave += (o, e) => { if (b.Background == VelivoTlo.Najechane) b.Background = tlo; };
            b.MouseLeftButtonUp += (o, e) => a();
            return b;
        }
    }
}
