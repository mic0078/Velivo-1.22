using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Velivo;

namespace VelivoCentrum
{
    // 🗑 deinstalator Velivo (VelivoCentrum.exe --odinstaluj, skrót „Odinstaluj Velivo”): wybór programów, kopia danych przed usunięciem (ta sama, co w 🧹 Porządki i kopia),
    // każdy program odinstalowuje jego własny deinstalator (Procesor, Audio Balance, Kursory przywracają ustawienia Windows), potem porządki - tylko resztki Velivo,
    // których program już nie istnieje. Dane zostają (chyba że zaznaczone „usuń też dane” - do Kosza). Dziennik: pulpit\velivo-deinstalacja.txt.
    // Działa z kopii w TEMP (VelivoOdinstaluj.exe) - może odinstalować też samo Centrum.
    sealed partial class Centrum
    {
        internal const string OdinstalujExe = "VelivoOdinstaluj.exe";
        sealed class Aplikacja { public string Nazwa, Wersja, Klucz, Exe; public CheckBox Box; }
        static string ExeZ(string s)
        {   // ścieżka exe z polecenia ("C:\…\x.exe" --arg albo C:\…\x.exe,0)
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Environment.ExpandEnvironmentVariables(s).Trim();
            if (s.StartsWith("\"")) { int e = s.IndexOf('"', 1); if (e > 1) return s.Substring(1, e - 1); }
            int i = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); return i > 0 ? s.Substring(0, i + 4) : null;
        }
        static bool Brak(string exe) => exe != null && !File.Exists(exe);
        const string Uninst = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        static List<Aplikacja> Zainstalowane()
        {
            var l = new List<Aplikacja>();
            using (var u = Registry.CurrentUser.OpenSubKey(Uninst))
                foreach (var n in u?.GetSubKeyNames() ?? new string[0])
                    using (var k = u.OpenSubKey(n))
                    {
                        var dn = k?.GetValue("DisplayName") as string; var us = k?.GetValue("UninstallString") as string;
                        if (dn == null || us == null || !dn.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase)) continue;
                        l.Add(new Aplikacja { Nazwa = dn, Wersja = k.GetValue("DisplayVersion") as string ?? "", Klucz = n, Exe = ExeZ(us) });
                    }
            // najpierw programy, które coś w Windows przywracają (zasilanie, głośniki, kursory); Centrum (ten deinstalator) na końcu
            int Waga(string n) => n.Contains("Procesor") ? 0 : n.Contains("Firewall") ? 1 : n.Contains("Audio Balance") ? 1 : n.Contains("Kursory") ? 2 : n.Contains("Centrum") ? 9 : 5;
            return l.OrderBy(a => Waga(a.Nazwa)).ThenBy(a => a.Nazwa).ToList();
        }

        internal void Odinstaluj()
        {
            var apps = Zainstalowane();
            var w = new Window { Title = "Odinstaluj Velivo", Width = 620, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height - 40, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, ResizeMode = ResizeMode.CanMinimize };
            try { var ico = Path.Combine(Path.GetDirectoryName(ExePath), "odinstaluj.ico"); if (File.Exists(ico)) w.Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(ico)); } catch (Exception) { }
            var sp = new StackPanel { Margin = new Thickness(18) };
            sp.Children.Add(Txt("🗑 Odinstaluj Velivo", 19, null, true));
            sp.Children.Add(Txt("Zaznacz programy do usunięcia. Każdy odinstaluje jego własny deinstalator (Procesor, Audio Balance i Kursory przywracają ustawienia Windows, Firewall usuwa swoje blokady z Zapory Windows). Twoje dane – biblioteka, kontakty i rozmowy, hasła, nauka klawiatury – zostają, chyba że zaznaczysz ich usunięcie.", 12.5, Dim));
            var lista = new StackPanel { Margin = new Thickness(0, 10, 0, 4) };
            foreach (var a in apps) { a.Box = Box(true, Txt(a.Nazwa + (a.Wersja.Length > 0 ? "   " + a.Wersja : ""), 13)); lista.Children.Add(a.Box); }
            if (apps.Count == 0) lista.Children.Add(Txt("Nie znaleziono zainstalowanych programów Velivo – zostały tylko porządki.", 13, Dim));
            sp.Children.Add(new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Child = new ScrollViewer { Content = lista, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
            var zazn = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; sp.Children.Add(zazn);
            // opcje
            var silnik = VelivoExe();
            var kop = Box(silnik != null && Directory.Exists(KopiaSkladniki.Lokal), Txt("💾 Najpierw pełna kopia danych (zalecane) – do folderu kopii: " + KopieDir, 12.5));
            if (silnik == null) { kop.IsEnabled = false; ((TextBlock)kop.Content).Text = "💾 Kopia niemożliwa – kopię robi Velivo, a nie ma go na tym komputerze"; }
            var por = Box(true, Txt("🧹 Sprzątnij resztki (skróty, wpisy Windows i foldery po usuniętych programach Velivo)", 12.5));
            var dane = Box(false, Txt("Usuń też moje dane (do Kosza – da się odzyskać): " + Dane, 12.5, Warn));
            var opcje = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; opcje.Children.Add(kop); opcje.Children.Add(por); opcje.Children.Add(dane); sp.Children.Add(opcje);
            void Dane_()
            {   // dane tylko przy usuwaniu wszystkiego - pozostałe programy z nich korzystają
                bool wszystkie = apps.All(a => a.Box.IsChecked == true); dane.IsEnabled = wszystkie; if (!wszystkie) dane.IsChecked = false;
                dane.ToolTip = wszystkie ? null : "Tylko gdy usuwasz wszystkie programy – pozostałe korzystają z tych danych";
            }
            foreach (var a in apps) { a.Box.Click += (s, e) => Dane_(); }
            zazn.Children.Add(Btn("Zaznacz wszystkie", () => { foreach (var a in apps) a.Box.IsChecked = true; Dane_(); }));
            zazn.Children.Add(Btn("Odznacz wszystkie", () => { foreach (var a in apps) a.Box.IsChecked = false; Dane_(); }));
            Dane_();
            // przebieg
            var stan = Txt("", 13, OnFg, true); stan.Margin = new Thickness(0, 10, 0, 4); sp.Children.Add(stan);
            var log = new ListBox { Height = 170, Background = Field, Foreground = Fg, BorderThickness = new Thickness(0), Visibility = Visibility.Collapsed, FontSize = 12 }; sp.Children.Add(log);
            var przyc = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; sp.Children.Add(przyc);
            var logPlik = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "velivo-deinstalacja.txt");
            void Zapisz(string t)
            {
                try { File.AppendAllText(logPlik, DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine); } catch (Exception) { }
                w.Dispatcher.BeginInvoke(new Action(() => { log.Items.Add(t); log.ScrollIntoView(t); }));
            }
            void Stan(string t, Brush c = null) => w.Dispatcher.BeginInvoke(new Action(() => { stan.Text = t; stan.Foreground = c ?? OnFg; }));
            Button go = null, zamknij = null;
            go = Btn("🗑 Odinstaluj zaznaczone", () =>
            {
                var wyb = apps.Where(a => a.Box.IsChecked == true).ToList(); bool k = kop.IsChecked == true && wyb.Count > 0, p = por.IsChecked == true, d = dane.IsChecked == true;
                if (wyb.Count == 0 && !p) { MessageBox.Show(w, "Zaznacz programy do odinstalowania albo „Sprzątnij resztki”.", "Odinstaluj Velivo"); return; }
                var msg = wyb.Count == 0 ? "Sprzątnąć resztki po usuniętych programach Velivo?\n\nZainstalowane programy zostają."
                    : "Odinstalować:\n\n" + string.Join("\n", wyb.Select(a => "   • " + a.Nazwa)) + (k ? "\n\nNajpierw pełna kopia danych." : "\n\nBEZ kopii danych.") + (d ? "\n\nTwoje dane pójdą do Kosza." : "\n\nTwoje dane zostają.");
                if (MessageBox.Show(w, msg, "Odinstaluj Velivo", MessageBoxButton.YesNo, d ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                go.IsEnabled = false; zamknij.IsEnabled = false; lista.IsEnabled = opcje.IsEnabled = zazn.IsEnabled = false; log.Visibility = Visibility.Visible;
                try { File.WriteAllText(logPlik, "Velivo – deinstalacja " + DateTime.Now + Environment.NewLine); } catch (Exception) { }
                new Thread(() =>
                {
                    bool ok = true;
                    try
                    {
                        if (k) ok = Kopia_(silnik, Zapisz, Stan);
                        if (ok)
                        {
                            foreach (var a in wyb) Usun(a, Zapisz, Stan);
                            if (p) { Stan("Porządki…"); Porzadki_(Zapisz, wyb.Count == apps.Count); }
                            if (d) DaneDoKosza(Zapisz);
                        }
                    }
                    catch (Exception ex) { ok = false; Zapisz("Błąd: " + ex.Message); }
                    Stan(ok ? "✅ Gotowe. Dziennik na pulpicie: velivo-deinstalacja.txt" : "❌ Przerwano – nic nie zostało odinstalowane. Szczegóły w dzienniku na pulpicie.", ok ? OnFg : Warn);
                    w.Dispatcher.BeginInvoke(new Action(() => { zamknij.IsEnabled = true; }));
                }) { IsBackground = true }.Start();
            }, Red);
            zamknij = Btn("Zamknij", () => w.Close());
            przyc.Children.Add(go); przyc.Children.Add(zamknij);
            w.Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };   // długie napisy się zawijają, nie uciekają w prawo
            w.Closing += (s, e) => { if (!zamknij.IsEnabled) e.Cancel = true; };   // w trakcie odinstalowania okno zostaje
            w.Closed += (s, e) => Application.Current.Shutdown();
            w.Show(); w.Activate();
        }

        // 💾 pełna kopia - robi ją Velivo (ten sam kod co w 🧹 Porządki i kopia); bez udanej kopii nic nie jest usuwane
        static bool Kopia_(Prog silnik, Action<string> zapisz, Action<string, Brush> stan)
        {
            var plik = Path.Combine(Dane, KopiaSkladniki.StanPlik); try { File.Delete(plik); } catch (Exception) { }
            zapisz("Pełna kopia danych – robi ją " + silnik.Name + "…"); stan("💾 Robię kopię danych…", null);
            try { Process.Start(new ProcessStartInfo(silnik.Exe, "--kopia pelna") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(silnik.Exe) }); }
            catch (Exception ex) { zapisz("Nie udało się uruchomić " + silnik.Name + ": " + ex.Message); return false; }
            var start = DateTime.Now; var ost = DateTime.Now;
            while (true)
            {
                Thread.Sleep(500);
                string t = null; try { if (File.Exists(plik)) t = File.ReadAllText(plik); } catch (Exception) { }
                var p = (t ?? "").Split('|');
                if (p[0] == "trwa") { ost = DateTime.Now; stan("💾 Robię kopię… " + p.ElementAtOrDefault(1) + " plików", null); continue; }
                if (p[0] == "gotowe") { zapisz("Kopia gotowa: " + p.ElementAtOrDefault(1) + " (" + p.ElementAtOrDefault(2) + " plików)"); return true; }
                if (p[0] == "blad") { zapisz("Kopia nie udała się: " + p.ElementAtOrDefault(1)); return false; }
                if (DateTime.Now - ost > TimeSpan.FromSeconds(90)) { zapisz(silnik.Name + " nie odpowiada – kopia nie powstała (zaktualizuj Velivo do najnowszej wersji)."); return false; }
            }
        }

        static void Usun(Aplikacja a, Action<string> zapisz, Action<string, Brush> stan)
        {
            bool Jest() { using (var k = Registry.CurrentUser.OpenSubKey(Uninst + "\\" + a.Klucz)) return k != null; }
            if (!Jest()) { zapisz(a.Nazwa + ": już odinstalowany"); return; }
            if (a.Exe == null || Brak(a.Exe)) { zapisz(a.Nazwa + ": brak deinstalatora – wpis usunę w porządkach"); return; }
            stan("Odinstalowuję: " + a.Nazwa + "…", null); zapisz("Odinstalowuję: " + a.Nazwa + "…");
            try { using (var pr = Process.Start(new ProcessStartInfo(a.Exe, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = false })) pr.WaitForExit(); }
            catch (Exception ex) { zapisz("   błąd: " + ex.Message); return; }
            for (int i = 0; i < 120 && Jest(); i++) Thread.Sleep(1000);   // deinstalator Inno działa dalej ze swojej kopii w TEMP - czekam, aż wpis zniknie (do 2 min)
            zapisz(Jest() ? "   nie skończył w 2 min – sprawdź w Ustawienia → Aplikacje" : "   gotowe");
        }

        // 🧹 tylko resztki Velivo, których program już nie istnieje
        static void Porzadki_(Action<string> zapisz, bool wszystko)
        {
            int n = 0;
            void U(string opis, Action co) { try { co(); n++; zapisz("   usunięte: " + opis); } catch (Exception ex) { zapisz("   nie udało się: " + opis + " – " + ex.Message); } }
            var lok = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var zywe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var u = Registry.CurrentUser.OpenSubKey(Uninst))
                foreach (var kn in u?.GetSubKeyNames() ?? new string[0]) using (var k = u.OpenSubKey(kn)) if ((k?.GetValue("DisplayName") as string ?? "").StartsWith("Velivo") && k.GetValue("InstallLocation") is string il) zywe.Add(il.TrimEnd('\\'));
            // foldery programów bez wpisu deinstalacji (stare nazwy też); folder „Dane” w środku nigdy
            var progs = Path.Combine(lok, "Programs");
            if (Directory.Exists(progs))
                foreach (var f in Directory.GetDirectories(progs).Where(d => { var nm = Path.GetFileName(d); return nm.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase) || nm == "Przegladarka" || nm == "Tarcza"; }))
                {
                    if (zywe.Contains(f.TrimEnd('\\')) || f.Equals(Path.GetDirectoryName(ExePath), StringComparison.OrdinalIgnoreCase)) continue;
                    if (Path.GetFileName(f) == "Velivo Pakiet" && !wszystko) continue;
                    var d = Path.Combine(f, "Dane");
                    if (Directory.Exists(d)) U(f + " (bez folderu Dane)", () => { foreach (var x in Directory.GetFileSystemEntries(f).Where(x => !x.Equals(d, StringComparison.OrdinalIgnoreCase))) { if (Directory.Exists(x)) Directory.Delete(x, true); else File.Delete(x); } });
                    else { var f2 = f; U(f, () => Directory.Delete(f2, true)); }
                }
            // skróty z Velivo w nazwie prowadzące do nieistniejącego programu (pulpit, menu Start, autostart, pasek zadań)
            var sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            string Cel(string lnk)
            {
                try { var sc = sh.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk }); return sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null) as string; }
                catch (Exception) { return null; }
            }
            var miejsca = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.Startup), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar") };
            var wzor = new System.Text.RegularExpressions.Regex("Velivo|Przegl.darka|Tarcza|Komunikator", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (var m in miejsca.Where(Directory.Exists))
                foreach (var l in Directory.GetFiles(m, "*.lnk", SearchOption.AllDirectories).Where(x => wzor.IsMatch(Path.GetFileName(x))))
                {
                    var t = Cel(l);
                    bool staryPs = Path.GetFileName(l).Equals("Odinstaluj Velivo.lnk", StringComparison.OrdinalIgnoreCase) && (t ?? "").EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase);   // dawny skrót do skryptu PowerShell
                    if (staryPs || !string.IsNullOrEmpty(t) && Brak(t) && wzor.IsMatch(t)) { var l2 = l; U("skrót " + l, () => File.Delete(l2)); }
                }
            foreach (var d in Directory.GetDirectories(Environment.GetFolderPath(Environment.SpecialFolder.Programs)).Where(d => Path.GetFileName(d).StartsWith("Velivo") && !Directory.EnumerateFileSystemEntries(d).Any())) { var d2 = d; U("pusty folder menu Start " + d, () => Directory.Delete(d2)); }
            // wpisy Windows (HKCU) wskazujące na nieistniejący program Velivo
            using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                foreach (var v in r?.GetValueNames() ?? new string[0]) { var e = ExeZ(r.GetValue(v) as string); if (e != null && e.IndexOf("Velivo", StringComparison.OrdinalIgnoreCase) >= 0 && Brak(e)) { var v2 = v; U("autostart " + v, () => r.DeleteValue(v2)); } }
            void Klucze(string sciezka, Func<RegistryKey, string> exe, Action<string> poUsunieciu = null)
            {
                using (var r = Registry.CurrentUser.OpenSubKey(sciezka, true))
                    foreach (var kn in r?.GetSubKeyNames() ?? new string[0])
                    {
                        if (!kn.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase) && sciezka != @"Software\Velivo\Programy") continue;
                        string e; using (var k = r.OpenSubKey(kn)) e = exe(k);
                        if (e == null || !Brak(e)) continue;
                        var kn2 = kn; U(sciezka + "\\" + kn, () => { r.DeleteSubKeyTree(kn2); poUsunieciu?.Invoke(kn2); });
                    }
            }
            string Polecenie(RegistryKey k) { using (var c = k?.OpenSubKey(@"shell\open\command")) return ExeZ(c?.GetValue("") as string); }
            Klucze(@"Software\Velivo\Programy", k => k?.GetValue("Exe") as string);
            Klucze(@"Software\Classes", Polecenie);
            Klucze(@"Software\Clients\StartMenuInternet", Polecenie, kn => { using (var ra = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true)) if (ra?.GetValue(kn) != null) ra.DeleteValue(kn); });
            using (var u = Registry.CurrentUser.OpenSubKey(Uninst, true))
                foreach (var kn in u?.GetSubKeyNames() ?? new string[0])
                {
                    string dn, e; using (var k = u.OpenSubKey(kn)) { dn = k?.GetValue("DisplayName") as string ?? ""; e = ExeZ(k?.GetValue("UninstallString") as string); }
                    if (dn.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase) && (e == null || Brak(e))) { var kn2 = kn; U("martwy wpis w Aplikacjach: " + dn, () => u.DeleteSubKeyTree(kn2)); }
                }
            // pliki tymczasowe Velivo (TEMP, starsze niż dzień) i niedokończone zapisy w danych (starsze niż 2 dni); własny folder deinstalatora zostaje
            var ja = Path.GetDirectoryName(ExePath);
            foreach (var x in Directory.GetFileSystemEntries(Path.GetTempPath(), "Velivo*").Where(x => !x.Equals(ja, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(x) ? Directory.GetLastWriteTime(x) : File.GetLastWriteTime(x)) < DateTime.Now.AddDays(-1)))
            { var x2 = x; U("TEMP " + Path.GetFileName(x), () => { if (Directory.Exists(x2)) Directory.Delete(x2, true); else File.Delete(x2); }); }
            if (Directory.Exists(Dane))
                foreach (var f in Directory.EnumerateFiles(Dane, "*", SearchOption.AllDirectories).Where(f => (f.EndsWith(".tmp") || f.EndsWith(".part")) && File.GetLastWriteTime(f) < DateTime.Now.AddDays(-2)).ToList())
                { var f2 = f; U("niedokończony zapis " + f, () => File.Delete(f2)); }
            zapisz("Porządki: usunięte resztki – " + n);
        }

        static void DaneDoKosza(Action<string> zapisz)
        {
            if (!Directory.Exists(Dane)) return;
            try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(Dane, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); zapisz("Folder danych w Koszu: " + Dane); }
            catch (Exception ex) { zapisz("Folderu danych nie udało się przenieść do Kosza: " + ex.Message); }
        }

        // start „--odinstaluj”: kopia programu w TEMP (inna nazwa procesu - deinstalator Centrum zamyka VelivoCentrum.exe), stamtąd okno
        internal static bool StartOdinstaluj()
        {
            if (Path.GetFileName(ExePath).Equals(OdinstalujExe, StringComparison.OrdinalIgnoreCase)) return false;
            var dir = Path.Combine(Path.GetTempPath(), "VelivoOdinstaluj"); var src = Path.GetDirectoryName(ExePath);
            try
            {
                Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(src))
                {
                    var n = Path.GetFileName(f); if (n.StartsWith("VelivoCentrum.exe", StringComparison.OrdinalIgnoreCase)) n = "VelivoOdinstaluj.exe" + n.Substring("VelivoCentrum.exe".Length);   // .exe i .exe.config
                    try { File.Copy(f, Path.Combine(dir, n), true); } catch (IOException) when (File.Exists(Path.Combine(dir, n))) { }   // poprzednie okno deinstalatora jeszcze otwarte - jego plik zostaje
                }
                Process.Start(new ProcessStartInfo(Path.Combine(dir, OdinstalujExe), "--odinstaluj") { UseShellExecute = true, WorkingDirectory = dir });
            }
            catch (Exception ex) { MessageBox.Show("Nie udało się uruchomić deinstalatora: " + ex.Message, "Odinstaluj Velivo", MessageBoxButton.OK, MessageBoxImage.Error); }   // zamiast cichego zamknięcia
            return true;
        }
    }
}
