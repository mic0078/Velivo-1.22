using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Velivo;

namespace VelivoKopia
{
    // 💾 Velivo Kopia (makieta okna: dokumentacja/makieta-kopia-pozioma.html): kopia i przywracanie danych i ustawień wszystkich programów Velivo,
    // kopia sama wg harmonogramu (w tle przy zegarze, także gdy inne programy Velivo są zamknięte).
    // Kopię robi i przywraca silnik Velivo (ten sam co 🧹 w przeglądarce i Velivo Centrum: przyrosty, hasło przeniesienia, zamiana ścieżek konta) -
    // ten program wybiera, planuje i pokazuje. Każdy folder programu Velivo trafia do kopii sam (KopiaSkladniki.FolderyModulow) - nowy moduł bez zmian tutaj.
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            using (var one = new Mutex(true, @"Local\Velivo.Kopia", out bool first))
            {
                if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\Velivo.Kopia.Pokaz")) ev.Set(); } catch (Exception) { } return; }   // drugie uruchomienie (skrót) - pokaż okno działającego
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var o = new Okno(args.Contains("--zasobnik") && StartZWindows.Zminimalizowany("VelivoKopia"));
                app.Startup += (s, e) => o.Start();
                app.Run();
            }
        }
    }

    sealed class Okno
    {
        static readonly Brush Win = Velivo.VelivoTlo.Tlo(), Card = Velivo.VelivoTlo.K(0xA8, 0x0C, 0x12, 0x24), Line = Velivo.VelivoTlo.K(0x2B, 0xFF, 0xFF, 0xFF), Fg = Velivo.VelivoTlo.Tekst, Dim = B(0xC6, 0xCD, 0xEA),
            Ok = B(0x4A, 0xDE, 0x80), Warn = B(0xFF, 0xC0, 0x4D), Hot = B(0xF8, 0x71, 0x71), Turkus = B(0x22, 0xB8, 0xD4), Wybrane = B(0x0D, 0x5C, 0x73), Jasna = B(0x2D, 0xD4, 0xE4), Fiolet = B(0x3A, 0x2A, 0x78), FioletLinia = B(0x8F, 0x7B, 0xEA), Najechane = Velivo.VelivoTlo.K(0x22, 0xFF, 0xFF, 0xFF);
        static readonly Brush Grad = new LinearGradientBrush(Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0x0E, 0x9F, 0xB5), 0);
        static readonly System.Globalization.CultureInfo Kult = System.Globalization.CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL");
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        readonly bool ukryty; Window win; System.Windows.Forms.NotifyIcon tray;
        public Okno(bool zasobnik) { ukryty = zasobnik; }

        // ---------- dane i ustawienia (wspólne z Velivo i Velivo Centrum: rejestr HKCU\Software\Velivo\Kopia) ----------
        static string Dane { get { try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo")) if (k?.GetValue("Dane") is string d && Directory.Exists(d)) return d; } catch (Exception) { } return Path.Combine(KopiaSkladniki.Lokal, "Dane"); } }
        static string KopieDir { get { var d = KopiaSkladniki.Get("kopia-folder"); return string.IsNullOrWhiteSpace(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Velivo - kopie") : d; } }
        const string Prefix = "Velivo-kopia-";
        static bool Przyrost(string f) => Path.GetFileNameWithoutExtension(f).EndsWith("-przyrost", StringComparison.OrdinalIgnoreCase);
        static string Mb(long b) => b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", Kult) + " GB" : b < 100L << 10 ? "< " + 0.1.ToString(Kult) + " MB" : (b / 1048576.0).ToString(b < 10L << 20 ? "0.0" : "0", Kult) + " MB";
        static int Dni => int.TryParse(KopiaSkladniki.Get("kopia-auto"), out var d) ? d : 0;   // jak w Velivo: bez wyboru użytkownika wyłączona
        static int Godzina => int.TryParse(KopiaSkladniki.Get("kopia-godzina"), out var h) && h >= 0 && h < 24 ? h : -1;   // -1 = o dowolnej porze
        static List<FileInfo> Kopie() { try { return Directory.Exists(KopieDir) ? new DirectoryInfo(KopieDir).GetFiles(Prefix + "*.zip").OrderByDescending(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList() : new List<FileInfo>(); } catch (Exception) { return new List<FileInfo>(); } }
        static DateTime Ostatnia()
        {
            DateTime last = DateTime.TryParse(KopiaSkladniki.Get("kopia-ostatnia"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var l) ? l : DateTime.MinValue;
            foreach (var z in Kopie()) if (z.LastWriteTime > last) last = z.LastWriteTime;   // data z samych kopii - wspólna dla Velivo, Centrum i tego programu
            return last;
        }
        static DateTime? Nastepna()
        {
            if (Dni <= 0) return null;
            var t = Ostatnia() == DateTime.MinValue ? DateTime.Now : Ostatnia().AddDays(Dni);
            if (Godzina >= 0) { var g = t.Date.AddHours(Godzina); t = g < t ? g.AddDays(1) : g; }
            return t;
        }

        // programy Velivo (spis instalatorów HKCU\Software\Velivo\Programy, zapasowo folder domyślny)
        static string Exe(string pid, string dir)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Programy\" + pid)) if (k?.GetValue("Exe") is string e && File.Exists(e)) return e; } catch (Exception) { }
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", dir, pid + ".exe");
            return File.Exists(d) ? d : null;
        }
        // silnik kopii: program Velivo, który ją robi (najpierw działający) - pełne Velivo, Przeglądarka, Odtwarzacz, Klawiatura
        static string Silnik()
        {
            var l = new[] { ("Velivo", "Velivo"), ("VelivoPrzegladarka", "Velivo Przeglądarka"), ("VelivoOdtwarzacz", "Velivo Odtwarzacz"), ("VelivoKlawiatura", "Velivo Klawiatura") }
                .Select(x => (Pid: x.Item1, Exe: Exe(x.Item1, x.Item2))).Where(x => x.Exe != null).ToList();
            return l.OrderByDescending(x => Process.GetProcessesByName(x.Pid).Length > 0).Select(x => x.Exe).FirstOrDefault();
        }
        static bool Uruchom(string args, Window owner)
        {
            var exe = Silnik();
            if (exe == null) { if (owner != null) MessageBox.Show(owner, Tr("Kopię robi i przywraca Velivo, a nie znalazłem go na tym komputerze (pełne Velivo, Przeglądarka, Odtwarzacz albo Klawiatura). Zainstaluj najpierw pakiet Velivo."), Tr("Velivo Kopia")); return false; }
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); return true; }
            catch (Exception ex) { if (owner != null) MessageBox.Show(owner, Tr("Nie udało się uruchomić ") + Path.GetFileName(exe) + ": " + ex.Message, Tr("Velivo Kopia")); return false; }
        }

        // ---------- moduły w kopii ----------
        sealed class Modul { public string Id, Nazwa, Opis; public bool Jest; public Func<long> Rozmiar; }
        static readonly Dictionary<string, (string Pid, string Dir)> Foldery = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Procesor"] = ("VelivoProcesor", "Velivo Procesor"),
            ["Kursory"] = ("VelivoKursory", "Velivo Kursory"),
            ["Firewall"] = ("VelivoFirewall", "Velivo Firewall"),
        };
        // krótkie opisy do kafelków (Id modułu); folder bez opisu - „ustawienia i dane”
        static string Opis(string id)
        {
            switch (id)
            {
                case "velivo": return Tr("przeglądarka, filmy, komunikator");
                case "przegladarka": return Tr("strony, logowania, miniatury");
                case "odtwarzacz": return Tr("filmy, TV, lektor");
                case "komunikator": return Tr("rozmowy, pliki, skrzynka");
                case "klawiatura": return Tr("słownik i nauczone słowa");
                case "ab": return Tr("ustawienia, wtyczki, kanały i filmy");
                case "monitor": return Tr("ustawienia");
                case "wspolne": return Tr("zakładki, hasła, narzędzia");
                case "f:Procesor": return Tr("tryb, suwaki, priorytety");
                case "f:Kursory": return Tr("rozmiar i styl");
                case "f:Firewall": return Tr("zablokowane programy");
                case "f:Echo Sync": return Tr("zadania i ustawienia");
                case "f:Glucose Monitor": return Tr("historia i ustawienia");
                case "f:Schowek": return Tr("ustawienia i foldery");
                case "f:Asystent": return Tr("ustawienia i nauka");
                default: return Tr("ustawienia i dane");
            }
        }
        static string Krotka(string n) => n.StartsWith("Velivo ") && !n.StartsWith("Velivo (") ? n.Substring(7) : n;   // w oknie Velivo wystarczy „Przeglądarka”
        static readonly Dictionary<string, string> Dir = new Dictionary<string, string> { ["Velivo"] = "Velivo", ["VelivoPrzegladarka"] = "Velivo Przeglądarka", ["VelivoOdtwarzacz"] = "Velivo Odtwarzacz", ["VelivoKomunikator"] = "Velivo Komunikator",
            ["VelivoKlawiatura"] = "Velivo Klawiatura", ["VelivoAudioBalance"] = "Velivo Audio Balance for Windows", ["VelivoMonitor"] = "Velivo Monitor" };
        static long Suma(string root, Func<string, bool> pasuje)
        {
            long n = 0; if (!Directory.Exists(root)) return 0;
            try { foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) { var r = f.Substring(root.Length).TrimStart('\\'); if (pasuje(r)) try { n += new FileInfo(f).Length; } catch (Exception) { } } } catch (Exception) { }
            return n;
        }
        static List<Modul> Moduly()
        {
            var l = new List<Modul>(); var dane = Dane;
            // folder danych przeglądany raz dla wszystkich programów, które w nim mają pliki (było: osobno dla każdego)
            var wDanych = new Lazy<Dictionary<string, long>>(() =>
            {
                var r = new Dictionary<string, long>();
                try
                {
                    foreach (var f in Directory.EnumerateFiles(dane, "*", SearchOption.AllDirectories))
                    {
                        var id = KopiaSkladniki.Wlasciciel(f.Substring(dane.Length).TrimStart('\\'))?.Id ?? "wspolne"; long n = 0;
                        try { n = new FileInfo(f).Length; } catch (Exception) { }
                        r[id] = (r.TryGetValue(id, out var v) ? v : 0) + n;
                    }
                }
                catch (Exception) { }
                return r;
            }, LazyThreadSafetyMode.ExecutionAndPublication);
            foreach (var s in KopiaSkladniki.Wszystkie)
            {
                bool jest = s.Proc == null || Dir.TryGetValue(s.Proc, out var dd) && Exe(s.Proc, dd) != null || s.Uzywaja.Any(u => Dir.TryGetValue(u, out var d2) && Exe(u, d2) != null);
                var sk = s;
                Func<long> roz = s.Inny != null ? (Func<long>)(() => Suma(KopiaSkladniki.FolderInny(sk), r => KopiaSkladniki.PlikModulu(sk.Inny, r)))
                    : () => wDanych.Value.TryGetValue(sk.Id, out var v) ? v : 0;
                l.Add(new Modul { Id = s.Id, Nazwa = Krotka(Tr(s.Nazwa)), Opis = jest ? Opis(s.Id) : Tr("nie zainstalowany"), Jest = jest, Rozmiar = roz });
            }
            // pozostałe foldery programów Velivo (Procesor, Kursory, każdy nowy moduł) - także wyłączone z kopii, żeby dało się je włączyć
            string[] dirs; try { dirs = Directory.Exists(KopiaSkladniki.Lokal) ? Directory.GetDirectories(KopiaSkladniki.Lokal) : new string[0]; } catch (Exception) { dirs = new string[0]; }
            foreach (var d in dirs)
            {
                var n = Path.GetFileName(d); var dd = d;
                if (string.Equals(n, "Dane", StringComparison.OrdinalIgnoreCase) || n == "Poważne błędy" || n == "Instalacja" || KopiaSkladniki.Wszystkie.Any(x => string.Equals(x.Inny, n, StringComparison.OrdinalIgnoreCase))
                    || string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(dane).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                bool znany = Foldery.TryGetValue(n, out var f);
                bool jest = !znany || Exe(f.Pid, f.Dir) != null;
                l.Add(new Modul { Id = "f:" + n, Nazwa = Krotka(Tr("Velivo " + n)), Opis = jest ? Opis("f:" + n) : Tr("dane są (program usunięty)"), Jest = jest, Rozmiar = () => Suma(dd, r => KopiaSkladniki.PlikModulu(n, r)) });
            }
            l.Add(new Modul { Id = null, Nazwa = Tr("Ustawienia systemu"), Opis = Tr("start z Windows, Centrum"), Jest = true });
            return l;
        }

        // ---------- start: zasobnik, harmonogram ----------
        public void Start()
        {
            if (KopiaSkladniki.Get("kopia-start-ustawiony") == null) { StartZWindows.Ustaw("VelivoKopia", "\"" + System.Reflection.Assembly.GetEntryAssembly().Location + "\" --zasobnik"); KopiaSkladniki.Set("kopia-start-ustawiony", "1"); }   // kopia sama wymaga programu przy zegarze
            Zbuduj();
            tray = new System.Windows.Forms.NotifyIcon { Text = Tr("Velivo Kopia"), Visible = true };
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetEntryAssembly().Location); } catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            var m = new System.Windows.Forms.ContextMenuStrip();
            m.Items.Add(Tr("💾 Otwórz Velivo Kopia"), null, (s, e) => Pokaz());
            m.Items.Add(Tr("＋ Zrób kopię teraz"), null, (s, e) => Zrob("auto", false));
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var mini = new System.Windows.Forms.ToolStripMenuItem(Tr("Uruchamiaj zminimalizowany")); m.Opening += (s, e) => mini.Checked = StartZWindows.Zminimalizowany("VelivoKopia"); mini.Click += (s, e) => StartZWindows.UstawZminimalizowany("VelivoKopia", !StartZWindows.Zminimalizowany("VelivoKopia")); m.Items.Add(mini);
            m.Items.Add(Tr("✕ Zamknij Velivo Kopia"), null, (s, e) => { tray.Visible = false; tray.Dispose(); Application.Current.Shutdown(); });
            tray.ContextMenuStrip = m;
            CentrumZasobnik.Podlacz(tray);
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Velivo.Kopia.Pokaz");
            new Thread(() => { while (ev.WaitOne()) win.Dispatcher.BeginInvoke(new Action(Pokaz)); }) { IsBackground = true }.Start();
            // ⏰ kopia sama: co minutę - termin minął (także po włączeniu komputera, gdy był wyłączony) i nadeszła wybrana godzina
            var zegar = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; const string Proba = "kopia-proba";
            zegar.Tick += (s, e) =>
            {
                var n = Nastepna(); if (n == null || DateTime.Now < n.Value || trwa || KopiaSkladniki.TrybGry || DateTime.TryParse(KopiaSkladniki.Get(Proba), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var pr) && pr <= DateTime.Now && (DateTime.Now - pr).TotalDays < 1) return;   // 🎮 w trakcie gry - po grze
                KopiaSkladniki.Set(Proba, DateTime.Now.ToString("s", System.Globalization.CultureInfo.InvariantCulture)); Zrob("auto", true);
            };
            zegar.Start();
            if (!ukryty) Pokaz();
        }
        void Pokaz() { if (!win.IsVisible) { OdswiezKopie(); OdswiezModuly(); } win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); }

        // ---------- okno (1120 × 630, wszystko widoczne bez przewijania; większe okno = większe napisy, mały ekran = całość pomniejszona) ----------
        Button gWroc, gPrzywroc; Grid panelKopia, panelPrzywroc, modulyRows; StackPanel kopieRows; TextBlock stan, planTxt, folderTxt, razemTxt, hasloTxt; ProgressBar bar; Button bAuto, bPelna, bStare, bPrzywroc, bHaslo; string wybrana;
        const string IkStrzalka = "M20,12 H5 M11,6 L5,12 L11,18", IkWroc = "M4,12 A8,8 0 1 0 7,5.8 M4,4 V9 H9", IkZegar = "M12,3.5 A8.5,8.5 0 1 1 12,20.5 A8.5,8.5 0 1 1 12,3.5 M12,7 V12 L15.5,14",
            IkFolder = "M3,6 H9 L11,8 H21 V19 H3 Z", IkKlucz = "M8,10 A4,4 0 1 1 8,18 A4,4 0 1 1 8,10 M11,11 L19,3 M16,6 L19,9", IkPtaszek = "M5,12.5 L10,17.5 L19,7";

        static TextBlock T(string t, double size = 14, Brush fg = null, FontWeight? w = null) => new TextBlock { Text = t, FontSize = size, Foreground = fg ?? Fg, FontWeight = w ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        static TextBlock Linijka(string t, double size, Brush fg, FontWeight? w = null) { var x = T(t, size, fg, w); x.TextWrapping = TextWrapping.NoWrap; x.TextTrimming = TextTrimming.CharacterEllipsis; return x; }
        static Viewbox Ikona(string d, double size = 18)
        {
            var c = new Canvas { Width = 24, Height = 24 }; c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Stroke = Brushes.White, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            return new Viewbox { Width = size, Height = size, Child = c };
        }
        static Border Karta(UIElement e, double gora = 0) => new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, gora, 0, 0), Child = e };
        static StackPanel Tytul(string t, string ikona = null, Brush kolo = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            if (ikona != null) sp.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = kolo, Margin = new Thickness(0, 0, 10, 0), Child = Ikona(ikona) });
            var x = T(t, 17, Fg, FontWeights.SemiBold); x.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(x); return sp;
        }
        // własne szablony kontrolek (bez białego tła Windows po najechaniu / wyłączeniu)
        static ControlTemplate Szablon(Type typ, Brush tlo, Brush ramka, Brush najechane, double promien, Thickness wnetrze, HorizontalAlignment wyrownanie, Brush zazn = null, Brush zaznRamka = null)
        {
            var bd = new FrameworkElementFactory(typeof(Border), "b"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(promien)); bd.SetValue(Border.PaddingProperty, wnetrze);
            bd.SetValue(Border.BackgroundProperty, tlo); bd.SetValue(Border.BorderBrushProperty, ramka); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, wyrownanie); cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); bd.AppendChild(cp);
            var tpl = new ControlTemplate(typ) { VisualTree = bd };
            var na = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; if (najechane == null) na.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85)); else na.Setters.Add(new Setter(Border.BackgroundProperty, najechane, "b")); tpl.Triggers.Add(na);
            if (zazn != null) { var z = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true }; z.Setters.Add(new Setter(Border.BackgroundProperty, zazn, "b")); z.Setters.Add(new Setter(Border.BorderBrushProperty, zaznRamka, "b")); tpl.Triggers.Add(z); }
            var wy = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; wy.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45)); tpl.Triggers.Add(wy);
            return tpl;
        }
        static Button Btn(string t, Action a, bool duzy = false, bool glowny = false, bool usuwa = false)
        {
            var b = new Button { Content = T(t, duzy ? 17 : 14, Fg, FontWeights.SemiBold), Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 10, 0), HorizontalAlignment = HorizontalAlignment.Left,
                Template = Szablon(typeof(Button), glowny ? Grad : usuwa ? B(0xA3, 0x30, 0x3F) : Fiolet, glowny ? Jasna : usuwa ? B(0xF0, 0x80, 0x8C) : FioletLinia, null, duzy ? 12 : 10, duzy ? new Thickness(24, 10, 24, 11) : new Thickness(12, 6, 12, 7), HorizontalAlignment.Center) };
            b.Click += (s, e) => a(); return b;
        }
        // pole wyboru: kwadrat z ptaszkiem i dowolna treść obok
        static CheckBox Ptaszek(UIElement tresc, bool wl, Action<bool> zmiana)
        {
            var zn = Ikona(IkPtaszek, 17); var kw = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Child = zn };
            var d = new DockPanel(); DockPanel.SetDock(kw, Dock.Left); d.Children.Add(kw); d.Children.Add(tresc);
            var cb = new CheckBox { Content = d, IsChecked = wl, Cursor = System.Windows.Input.Cursors.Hand, Template = Szablon(typeof(CheckBox), Brushes.Transparent, Brushes.Transparent, Najechane, 8, new Thickness(4, 0, 4, 0), HorizontalAlignment.Stretch) };
            void Rysuj() { bool on = cb.IsChecked == true; zn.Visibility = on ? Visibility.Visible : Visibility.Hidden; kw.Background = on ? B(0x0E, 0x9F, 0xB5) : Brushes.Transparent; kw.BorderBrush = on ? Turkus : B(0x8F, 0x9A, 0xC4); }
            Rysuj(); cb.Click += (s, e) => { Rysuj(); zmiana(cb.IsChecked == true); }; return cb;
        }
        // lista wyboru w stylu Velivo: przycisk z bieżącym wyborem, kliknięcie - menu z listą
        static Button Lista(string[] items, int sel, Action<int> zmiana)
        {
            sel = Math.Max(0, Math.Min(items.Length - 1, sel));
            Button b = null; b = Btn(items[sel] + " ▾", () => { b.ContextMenu.PlacementTarget = b; b.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; b.ContextMenu.IsOpen = true; }); b.Margin = new Thickness(0, 0, 8, 0);
            var ramka = new FrameworkElementFactory(typeof(Border)); ramka.SetValue(Border.BackgroundProperty, B(0x24, 0x1C, 0x48)); ramka.SetValue(Border.BorderBrushProperty, FioletLinia); ramka.SetValue(Border.BorderThicknessProperty, new Thickness(1)); ramka.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); ramka.SetValue(Border.PaddingProperty, new Thickness(4));
            var sv = new FrameworkElementFactory(typeof(ScrollViewer)); sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto); sv.SetValue(FrameworkElement.MaxHeightProperty, 330.0); sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); ramka.AppendChild(sv);
            var cm = new ContextMenu { HasDropShadow = false, Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = ramka } }; cm.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Pasek());
            for (int i = 0; i < items.Length; i++)
            {
                int k = i; var bd = new FrameworkElementFactory(typeof(Border), "b"); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.PaddingProperty, new Thickness(12, 6, 18, 6));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.ContentSourceProperty, "Header"); bd.AppendChild(cp);
                var tpl = new ControlTemplate(typeof(MenuItem)) { VisualTree = bd }; var na = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; na.Setters.Add(new Setter(Border.BackgroundProperty, Wybrane, "b")); tpl.Triggers.Add(na);
                var mi = new MenuItem { Header = T(items[i], 14), Template = tpl };
                mi.Click += (s, e) => { ((TextBlock)b.Content).Text = items[k] + " ▾"; zmiana(k); };
                cm.Items.Add(mi);
            }
            b.ContextMenu = cm; return b;
        }
        // wąski pasek przewijania w kolorach Velivo (tylko długie listy, w swojej ramce)
        static Style Pasek() => (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'><Setter Property='Width' Value='12'/><Setter Property='MinWidth' Value='12'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#8F7BEA' CornerRadius='4' Margin='3,0,1,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");
        static ScrollViewer Przewijane(UIElement e) { var sv = new ScrollViewer { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; sv.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Pasek()); return sv; }
        static Grid Siatka(params double[] wys) { var g = new Grid(); foreach (var h in wys) g.RowDefinitions.Add(new RowDefinition { Height = h < 0 ? new GridLength(-h, GridUnitType.Star) : new GridLength(h) }); return g; }
        static void Dodaj(Grid g, UIElement e, int rzad, int kol = 0) { Grid.SetRow(e, rzad); Grid.SetColumn(e, kol); g.Children.Add(e); }
        static Grid DwieKolumny(UIElement lewa, UIElement prawa)
        {
            var g = new Grid { Margin = new Thickness(18, 0, 18, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
            Dodaj(g, lewa, 0); Dodaj(g, prawa, 0, 2); return g;
        }

        void Zbuduj()
        {
            win = new Window { Title = Tr("Velivo Kopia"), Width = Math.Min(1120, SystemParameters.WorkArea.Width - 20), Height = Math.Min(630, SystemParameters.WorkArea.Height - 20), MinWidth = 800, MinHeight = 450, Background = Win, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kopia.ico"))); } catch (Exception) { }
            win.Closing += (s, e) => { e.Cancel = true; win.Hide(); };   // zamknięcie okna = zostaje przy zegarze (kopia sama); całkiem - menu ikony
            var g = Siatka(62, -1, 70); g.Width = 1104; g.Height = 591;
            // nagłówek: logo, nazwa, przejście do przywracania i z powrotem
            var head = new DockPanel { Margin = new Thickness(18, 0, 18, 0) };
            var logo = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Grad, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "V", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var title = T(Tr("Velivo Kopia"), 21, Fg, FontWeights.SemiBold); title.Margin = new Thickness(12, 0, 0, 0); title.VerticalAlignment = VerticalAlignment.Center;
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(tabs, Dock.Right);
            gWroc = Przejscie(Tr("Wróć"), IkStrzalka, () => Przelacz(true)); gPrzywroc = Przejscie(Tr("Przywróć"), IkWroc, () => Przelacz(false));
            tabs.Children.Add(gWroc); tabs.Children.Add(gPrzywroc); head.Children.Add(tabs); head.Children.Add(logo); head.Children.Add(title); Dodaj(g, head, 0);
            // stopka: ostatnia kopia albo postęp, podpis, przyciski
            var foot = new DockPanel { Margin = new Thickness(18, 0, 18, 0) };
            bAuto = Btn(Tr("Zrób kopię"), () => Zrob("auto", false), true, true); bPelna = Btn(Tr("Pełna kopia"), () => Zrob("pelna", false), true); bPrzywroc = Btn(Tr("Przywróć ten stan"), () => { if (wybrana != null) Przywroc(wybrana); }, true, true);
            bStare = Btn(Tr("Usuń stare kopie"), UsunStare, true); bStare.ToolTip = Tr("Zostaje najnowsza kopia, starsze są usuwane na stałe – z pytaniem");
            bAuto.Margin = bPrzywroc.Margin = new Thickness(0);
            bAuto.ToolTip = Tr("Przyrostowa (same zmiany), gdy włączona i jest świeża pełna kopia – inaczej pełna"); bPelna.ToolTip = Tr("Pełna kopia teraz – wszystkie dane od nowa");
            var fb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) }; fb.Children.Add(bStare); fb.Children.Add(bPelna); fb.Children.Add(bAuto); fb.Children.Add(bPrzywroc); DockPanel.SetDock(fb, Dock.Right); foot.Children.Add(fb);
            var lewo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bar = new ProgressBar { Height = 6, IsIndeterminate = true, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 5), Foreground = Jasna, Background = Line, BorderThickness = new Thickness(0) };
            stan = Linijka("", 14, Dim); planTxt = Linijka("", 14, Fg); lewo.Children.Add(bar); lewo.Children.Add(stan); lewo.Children.Add(planTxt); lewo.Children.Add(T(Velivo.VelivoTlo.PodpisTekst, 12, Dim));
            foot.Children.Add(lewo); Dodaj(g, foot, 2);
            panelKopia = PanelKopia(); panelPrzywroc = PanelPrzywroc(); Dodaj(g, panelKopia, 1); Dodaj(g, panelPrzywroc, 1);
            win.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g };
            Przelacz(true);
        }
        static Button Przejscie(string t, string ikona, Action a)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(Ikona(ikona)); var x = T(t, 15, Fg, FontWeights.SemiBold); x.Margin = new Thickness(9, 0, 0, 0); sp.Children.Add(x);
            var b = new Button { Content = sp, Cursor = System.Windows.Input.Cursors.Hand, Template = Szablon(typeof(Button), Brushes.Transparent, Velivo.VelivoTlo.Linia, Najechane, 12, new Thickness(20, 9, 20, 9), HorizontalAlignment.Center) };
            b.Click += (s, e) => a(); return b;
        }
        void Przelacz(bool kopia)
        {
            panelKopia.Visibility = gPrzywroc.Visibility = bStare.Visibility = bAuto.Visibility = bPelna.Visibility = kopia ? Visibility.Visible : Visibility.Collapsed; panelPrzywroc.Visibility = gWroc.Visibility = bPrzywroc.Visibility = kopia ? Visibility.Collapsed : Visibility.Visible;
            if (!trwa) stan.Text = ""; OdswiezPlan();
            if (win.IsVisible) { if (kopia) OdswiezModuly(); else OdswiezKopie(); }   // ukryte przy starcie z Windows - bez przeglądania dysku
        }

        // ---------- 💾 zrób kopię ----------
        Grid PanelKopia()
        {
            var lista = Siatka(33, -1); Dodaj(lista, Tytul(Tr("Co ma być w kopii")), 0);
            modulyRows = new Grid(); modulyRows.ColumnDefinitions.Add(new ColumnDefinition()); modulyRows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) }); modulyRows.ColumnDefinitions.Add(new ColumnDefinition());
            Dodaj(lista, Przewijane(modulyRows), 1);
            // ⏰ kopia sama
            var co = Lista(new[] { Tr("codziennie"), Tr("raz w tygodniu"), Tr("wyłączona") }, Dni == 1 ? 0 : Dni <= 0 ? 2 : 1, i => { KopiaSkladniki.Set("kopia-auto", i == 0 ? "1" : i == 1 ? "7" : "0"); stan.Text = ""; OdswiezPlan(); });
            var godz = Lista(new[] { Tr("o dowolnej porze") }.Concat(Enumerable.Range(0, 24).Select(h => Tr("o ") + h + ":00")).ToArray(), Godzina + 1, i => { KopiaSkladniki.Set("kopia-godzina", i == 0 ? "" : (i - 1).ToString()); stan.Text = ""; OdswiezPlan(); });
            godz.ToolTip = Tr("gdy komputer był wtedy wyłączony – zaraz po jego włączeniu");
            var r1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) }; r1.Children.Add(co); r1.Children.Add(godz);
            var inc = Ptaszek(T(Tr("Przyrostowa – pełna co 30 dni")), KopiaSkladniki.Get("kopia-przyrost") != "0", on => KopiaSkladniki.Set("kopia-przyrost", on ? "1" : "0"));
            inc.ToolTip = Tr("Pozostałe kopie tylko ze zmianami (zwykle kilka MB).") + "\n" + Tr("Przechowywane: 5 ostatnich pełnych kopii z ich przyrostowymi – starsze usuwane same."); inc.Height = 29;
            var auto = Ptaszek(T(Tr("Velivo Kopia startuje z Windows")), StartZWindows.Wlaczony("VelivoKopia"), on => StartZWindows.Ustaw("VelivoKopia", on ? "\"" + System.Reflection.Assembly.GetEntryAssembly().Location + "\" --zasobnik" : null));
            auto.ToolTip = Tr("Potrzebne, żeby kopia robiła się sama."); auto.Height = 29;
            var k1 = Srodek(Tytul(Tr("Kopia sama"), IkZegar, B(0x7C, 0x3A, 0xED)), r1, inc, auto);
            // 📁 gdzie
            folderTxt = Linijka("", 14, Fg); razemTxt = Linijka("", 14, Fg); razemTxt.Margin = new Thickness(0, 1, 0, 7);
            var fz = Btn(Tr("Zmień…"), () =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = Tr("Folder kopii Velivo"), SelectedPath = KopieDir })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { KopiaSkladniki.Set("kopia-folder", d.SelectedPath); OdswiezFolder(); }
            });
            fz.ToolTip = Tr("Najlepiej dysk zewnętrzny albo folder w sieci (np. NUCBOX) – nie ten sam dysk, co system.");
            var fo = Btn(Tr("Otwórz folder"), () => { try { Directory.CreateDirectory(KopieDir); Process.Start("explorer.exe", "\"" + KopieDir + "\""); } catch (Exception) { } });
            var r2 = new StackPanel { Orientation = Orientation.Horizontal }; r2.Children.Add(fz); r2.Children.Add(fo);
            var k2 = Srodek(Tytul(Tr("Gdzie zapisać"), IkFolder, B(0x0E, 0x9F, 0xB5)), folderTxt, razemTxt, r2);
            // 🔐 hasło przeniesienia (silnik Velivo: hasło albo klucz sprzętowy)
            hasloTxt = T("", 14); hasloTxt.Margin = new Thickness(0, 0, 0, 7);
            bHaslo = Btn("", () => { if (Uruchom("--kopia-zabezpiecz", win)) Opoznij(4, OdswiezHaslo); });
            bHaslo.ToolTip = T(Tr("Hasła stron, klucze komunikatora i Serwera Windows chroni tylko na tym komputerze – w kopii zamyka je hasło przeniesienia (albo klucz sprzętowy), żeby dało się je otworzyć na nowym. Bez niego reszta wraca, a te dane nie."), 13, Brushes.Black); ((TextBlock)bHaslo.ToolTip).MaxWidth = 420;
            var k3 = Srodek(Tytul(Tr("Hasło kopii"), IkKlucz, B(0xC2, 0x78, 0x0C)), hasloTxt, bHaslo);
            var prawo = Siatka(-154, -152, -147); Dodaj(prawo, Karta(k1), 0); Dodaj(prawo, Karta(k2, 10), 1); Dodaj(prawo, Karta(k3, 10), 2);
            OdswiezHaslo(); OdswiezPlan(); OdswiezFolder();
            return DwieKolumny(Karta(lista), prawo);
        }
        static StackPanel Srodek(params UIElement[] els) { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var e in els) sp.Children.Add(e); return sp; }
        int odswN;
        void OdswiezModuly()
        {
            if (modulyRows == null) return;
            modulyRows.Children.Clear(); modulyRows.RowDefinitions.Clear(); int nr = ++odswN; var l = Moduly(); int rz = (l.Count + 1) / 2;
            double wys = Math.Max(40, 402.0 / Math.Max(rz, 8));   // do 20 programów mieści się bez przewijania
            for (int i = 0; i < rz; i++) modulyRows.RowDefinitions.Add(new RowDefinition { Height = new GridLength(wys) });
            for (int i = 0; i < l.Count; i++)
            {
                var m = l[i]; var roz = T(m.Id == null ? Tr("zawsze") : "…", 14, Dim); roz.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(roz, Dock.Right);
                var opis = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; opis.Children.Add(Linijka(m.Nazwa, 15, m.Jest ? Fg : Dim, FontWeights.SemiBold)); opis.Children.Add(Linijka(m.Opis, 12.5, m.Jest ? Dim : Warn));
                var tr = new DockPanel(); tr.Children.Add(roz); tr.Children.Add(opis);
                var cb = Ptaszek(tr, m.Id == null || KopiaSkladniki.WKopii(m.Id), on => KopiaSkladniki.UstawWKopii(m.Id, on)); if (m.Id == null) { cb.IsHitTestVisible = cb.Focusable = false; ((Border)((DockPanel)cb.Content).Children[0]).Opacity = 0.5; }   // ustawienia systemu - zawsze w kopii
                Dodaj(modulyRows, new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = cb }, i % rz, i < rz ? 0 : 2);
                if (m.Id != null) Task.Run(() => m.Rozmiar()).ContinueWith(t => win.Dispatcher.BeginInvoke(new Action(() => { if (nr == odswN) roz.Text = Mb(t.Result); })));   // rozmiar w tle - okno od razu
            }
        }
        void OdswiezHaslo()
        {
            bool jest = !string.IsNullOrEmpty(KopiaSkladniki.Get("zamki")); hasloTxt.Text = jest ? Tr("Ustawione – hasła i rozmowy przeniosą się na nowy komputer.") : Tr("Nie ustawione – hasła i rozmowy nie przeniosą się na nowy komputer."); hasloTxt.Foreground = jest ? Ok : Warn;
            ((TextBlock)bHaslo.Content).Text = jest ? Tr("Zmień hasło…") : Tr("Ustaw hasło…");
        }
        void OdswiezFolder() { folderTxt.Text = KopieDir; folderTxt.ToolTip = KopieDir; OdswiezKopie(); }
        // stopka: gdy nic się nie dzieje - ostatnia i następna kopia (albo co zrobi przywracanie)
        void OdswiezPlan()
        {
            bool wolna = string.IsNullOrEmpty(stan.Text); stan.Visibility = wolna ? Visibility.Collapsed : Visibility.Visible; planTxt.Visibility = wolna ? Visibility.Visible : Visibility.Collapsed;
            if (panelPrzywroc?.Visibility == Visibility.Visible) { planTxt.Text = Tr("Programy Velivo zostaną na chwilę zamknięte."); return; }
            var last = Kopie().FirstOrDefault(); var n = Nastepna();
            planTxt.Text = (last != null ? Tr("Ostatnia: ") + last.LastWriteTime.ToString("dd.MM.yyyy HH:mm") + " · " + (Przyrost(last.Name) ? Tr("przyrostowa") : Tr("pełna")) + " · " + Mb(last.Length) : Tr("Jeszcze nie ma żadnej kopii"))
                + (n == null ? "" : " · " + Tr("następna: ") + (n.Value <= DateTime.Now ? Tr("zaraz") : n.Value.ToString("dd.MM.yyyy HH:mm")));
        }
        void Stan(string t, Brush kolor) { stan.Text = t; stan.ToolTip = t; stan.Foreground = kolor; OdswiezPlan(); }
        static void Opoznij(int s, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(s) }; t.Tick += (x, y) => { t.Stop(); a(); }; t.Start(); }

        // kopia przez silnik Velivo: postęp w kopia-stan.txt (trwa|N, gotowe|ścieżka|N, blad|opis)
        bool trwa;
        void Zrob(string rodzaj, bool cicho)
        {
            if (trwa) return;
            var plik = Path.Combine(Dane, KopiaSkladniki.StanPlik); try { File.Delete(plik); } catch (Exception) { }
            if (!Uruchom("--kopia " + rodzaj, cicho ? null : win)) { if (cicho) Stan(Tr("⚠ Kopia sama: nie znalazłem Velivo, które ją robi"), Warn); return; }
            trwa = true; bar.Visibility = Visibility.Visible; bAuto.IsEnabled = bPelna.IsEnabled = bStare.IsEnabled = false; Stan((rodzaj == "pelna" ? Tr("Pełna kopia") : Tr("Kopia")) + Tr(" – zaczynam…"), Fg);
            var start = DateTime.Now; var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            poll.Tick += (s, e) =>
            {
                string t = null; try { if (File.Exists(plik)) t = File.ReadAllText(plik); } catch (Exception) { }
                var p = (t ?? "").Split('|');
                if (p[0] == "trwa") { stan.Text = Tr("Tworzę kopię… ") + p.ElementAtOrDefault(1) + Tr(" plików"); return; }
                if (p[0] != "gotowe" && p[0] != "blad") { if (DateTime.Now - start < TimeSpan.FromSeconds(90)) return; p = new[] { "blad", Tr("Velivo nie odpowiada – zaktualizuj je do najnowszej wersji (starsza nie zna kopii z tego programu).") }; }
                poll.Stop(); trwa = false; bar.Visibility = Visibility.Collapsed; bAuto.IsEnabled = bPelna.IsEnabled = bStare.IsEnabled = true;
                bool ok = p[0] == "gotowe"; long len = 0; try { len = new FileInfo(p.ElementAtOrDefault(1) ?? "").Length; } catch (Exception) { }
                Stan(ok ? Tr("✅ Kopia gotowa: ") + Path.GetFileName(p[1]) + " · " + p.ElementAtOrDefault(2) + Tr(" plików · ") + Mb(len) : Tr("❌ Nie udało się: ") + p.ElementAtOrDefault(1), ok ? Ok : Hot);
                if (cicho && !ok) try { tray.ShowBalloonTip(8000, Tr("Velivo Kopia"), Tr("Kopia sama nie udała się: ") + p.ElementAtOrDefault(1), System.Windows.Forms.ToolTipIcon.Warning); } catch (Exception) { }
                OdswiezKopie();
            };
            poll.Start();
        }

        // ---------- ♻ przywróć ----------
        Grid PanelPrzywroc()
        {
            var lista = Siatka(33, -1, 46); Dodaj(lista, Tytul(Tr("Wybierz dzień")), 0);
            kopieRows = new StackPanel(); Dodaj(lista, Przewijane(kopieRows), 1);
            var inny = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var wb = Btn(Tr("Wybierz plik…"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = Tr("Kopia Velivo do przywrócenia"), Filter = Tr("Kopia Velivo") + "|" + Prefix + "*.zip;*.zip" };
                if (Directory.Exists(KopieDir)) d.InitialDirectory = KopieDir;
                if (d.ShowDialog(win) == true) Przywroc(d.FileName);
            });
            wb.Margin = new Thickness(0); DockPanel.SetDock(wb, Dock.Right); inny.Children.Add(wb);
            var it = T(Tr("Kopia z innego miejsca, np. dysk zewnętrzny:"), 14, Dim); it.VerticalAlignment = VerticalAlignment.Center; inny.Children.Add(it); Dodaj(lista, inny, 2);
            var co = new StackPanel(); co.Children.Add(Tytul(Tr("Co wróci"), IkWroc, B(0x0E, 0x9F, 0xB5)));
            foreach (var t in new[] { Tr("Dane i ustawienia programów Velivo."), Tr("Start z Windows – te same programy co wtedy."), Tr("Przypięte w Centrum i ustawienia kopii."), Tr("Hasła, rozmowy, słownik i konta – po podaniu hasła kopii.") }) { var x = T(t); x.Margin = new Thickness(0, 5, 0, 0); co.Children.Add(x); }
            var bez = new StackPanel(); bez.Children.Add(Tytul(Tr("Co zostaje bez zmian")));
            foreach (var t in new[] { Tr("Plan zasilania i limity BIOS, numer w sieci domowej, pamięć podręczna."), Tr("Sterowanie mocą w Velivo Procesor włączasz potem jednym „Tak” w tym programie."), Tr("Po przywróceniu najlepiej uruchomić komputer ponownie.") }) { var x = T(t); x.Margin = new Thickness(0, 5, 0, 0); bez.Children.Add(x); }
            var prawo = Siatka(-1, -1); Dodaj(prawo, Karta(co), 0); Dodaj(prawo, Karta(bez, 12), 1);
            return DwieKolumny(Karta(lista), prawo);
        }
        void OdswiezKopie()
        {
            if (kopieRows == null) return;
            var wsz = Kopie(); razemTxt.Inlines.Clear(); razemTxt.Inlines.Add(Tr("Wszystkie kopie: ")); razemTxt.Inlines.Add(new System.Windows.Documents.Run(wsz.Count == 0 ? "0 MB" : Mb(wsz.Sum(x => x.Length))) { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Jasna });
            razemTxt.Inlines.Add(" · " + Ile(wsz.Count, Tr("plik"), Tr("pliki"), Tr("plików")));
            kopieRows.Children.Clear(); var l = wsz.Take(60).ToList();
            if (l.All(f => f.FullName != wybrana)) wybrana = l.FirstOrDefault()?.FullName;
            bPrzywroc.IsEnabled = wybrana != null;
            if (l.Count == 0) kopieRows.Children.Add(T(Tr("W folderze ") + KopieDir + Tr(" nie ma jeszcze kopii."), 14, Dim));
            foreach (var f in l)
            {
                var ff = f.FullName; bool pelna = !Przyrost(f.Name);
                var d = new DockPanel { Height = 40 };
                var kolko = new System.Windows.Shapes.Ellipse { Width = 20, Height = 20, Stroke = Dim, StrokeThickness = 2, Margin = new Thickness(0, 0, 14, 0) }; d.Children.Add(kolko);
                var roz = T(Mb(f.Length), 14, Dim); roz.Width = 80; roz.TextAlignment = TextAlignment.Right; var rodz = T(pelna ? Tr("pełna") : Tr("przyrostowa"), 14, pelna ? Fg : Dim, pelna ? FontWeights.SemiBold : FontWeights.Normal); rodz.Width = 110;
                foreach (var x in new[] { roz, rodz }) { x.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); }
                var op = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; op.Children.Add(T(f.LastWriteTime.ToString("dd.MM.yyyy HH:mm"), 15, Fg, FontWeights.SemiBold)); op.Children.Add(T(f.LastWriteTime.ToString("dddd", Kult), 12.5, Dim)); d.Children.Add(op);
                var rb = new RadioButton { Content = d, GroupName = "dni", Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 0, 4), Template = Szablon(typeof(RadioButton), Brushes.Transparent, Line, Najechane, 10, new Thickness(12, 3, 12, 3), HorizontalAlignment.Stretch, Wybrane, Jasna) };
                rb.Checked += (s, e) => { wybrana = ff; kolko.Fill = Jasna; }; rb.Unchecked += (s, e) => kolko.Fill = null;
                kopieRows.Children.Add(rb); rb.IsChecked = ff == wybrana;
            }
            OdswiezPlan();
        }
        static string Ile(int n, string jeden, string kilka, string wiele) => n + " " + (n == 1 ? jeden : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? kilka : wiele);

        // ---------- usuwanie starych kopii: zostaje najnowsza - przyrostowa razem z pełną i przyrostami, z których się składa ----------
        static List<FileInfo> Stare(List<FileInfo> kopie)
        {
            int pelna = kopie.FindIndex(x => !Przyrost(x.Name));   // od najnowszej; bez żadnej pełnej nie wiadomo, z czego składa się najnowsza - nic do usunięcia
            return pelna < 0 ? new List<FileInfo>() : kopie.Skip(pelna + 1).ToList();
        }
        void UsunStare()
        {
            if (trwa) return;
            var l = Kopie(); var stare = Stare(l);
            if (stare.Count == 0) { Stan(l.Count == 0 ? Tr("Jeszcze nie ma żadnej kopii") : Tr("Nie ma starych kopii do usunięcia."), Fg); return; }
            if (!Pytanie(l.Take(l.Count - stare.Count).ToList(), stare) || trwa) return;   // w czasie pytania mogła zacząć się kopia sama
            trwa = true; bar.Visibility = Visibility.Visible; bAuto.IsEnabled = bPelna.IsEnabled = bStare.IsEnabled = false; Stan(Tr("Usuwam stare kopie…"), Fg);
            Task.Run(() =>
            {
                int n = 0; long zwolnione = 0; string blad = null;
                foreach (var x in Enumerable.Reverse(stare)) try { long d = x.Length; x.Delete(); n++; zwolnione += d; } catch (Exception ex) { blad = ex.Message; }
                return (n, zwolnione, blad);
            }).ContinueWith(t => win.Dispatcher.BeginInvoke(new Action(() =>
            {
                trwa = false; bar.Visibility = Visibility.Collapsed; bAuto.IsEnabled = bPelna.IsEnabled = bStare.IsEnabled = true; var w = t.Result;
                Stan(Tr("Usunięte: ") + Ile(w.n, Tr("plik"), Tr("pliki"), Tr("plików")) + " · " + Tr("zwolnione ") + (w.n == 0 ? "0 MB" : Mb(w.zwolnione)) + (w.blad == null ? "" : " · " + Tr("nie wszystkie: ") + w.blad), w.blad == null ? Ok : Hot);
                OdswiezKopie();
            })));
        }
        bool Pytanie(List<FileInfo> zostaje, List<FileInfo> stare)
        {
            var o = new Window { Title = Tr("Velivo Kopia"), Owner = win, Icon = win.Icon, Width = Math.Min(720, SystemParameters.WorkArea.Width - 20), Height = Math.Min(405, SystemParameters.WorkArea.Height - 20), ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Win, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var g = Siatka(80, -1, 90); g.Width = 704; g.Height = 366; var naj = zostaje[0];
            var ty = T(Tr("Usunąć stare kopie?"), 24, Fg, FontWeights.SemiBold); ty.Margin = new Thickness(30, 0, 30, 0); ty.VerticalAlignment = VerticalAlignment.Center; Dodaj(g, ty, 0);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(T(Tr("Zostaje najnowsza:"), 17, Ok, FontWeights.SemiBold)); sp.Children.Add(T(naj.LastWriteTime.ToString("dd.MM.yyyy HH:mm") + " · " + (Przyrost(naj.Name) ? Tr("przyrostowa") : Tr("pełna")) + " · " + Mb(naj.Length), 17));
            if (zostaje.Count > 1) sp.Children.Add(T(Tr("razem z kopiami, z których się składa: ") + Ile(zostaje.Count - 1, Tr("plik"), Tr("pliki"), Tr("plików")) + " · " + Mb(zostaje.Skip(1).Sum(x => x.Length)), 15, Dim));
            var us = T(Tr("Usunięte na stałe:"), 17, Warn, FontWeights.SemiBold); us.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(us);
            sp.Children.Add(T(Ile(stare.Count, Tr("starszy plik"), Tr("starsze pliki"), Tr("starszych plików")) + " · " + Tr("zwolni się ") + Mb(stare.Sum(x => x.Length)), 17));
            var k = Karta(sp); k.Margin = new Thickness(30, 0, 30, 0); Dodaj(g, k, 1);
            var anuluj = Btn(Tr("Anuluj"), () => o.Close(), true); anuluj.IsCancel = true; var usun = Btn(Tr("Usuń stare kopie"), () => o.DialogResult = true, true, false, true); usun.Margin = new Thickness(0);
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 30, 0) }; r.Children.Add(anuluj); r.Children.Add(usun); Dodaj(g, r, 2);
            o.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; anuluj.Focus(); return o.ShowDialog() == true;
        }
        // zamknięcie wszystkich programów Velivo (Procesor z uprawnieniami - przez jego zadanie), potem przywracanie przez silnik Velivo
        static readonly string[] Procesy = { "Velivo", "VelivoOdtwarzacz", "VelivoPrzegladarka", "VelivoKlawiatura", "VelivoSerwer", "VelivoKomunikator", "VelivoAudioBalance", "VelivoMonitor", "VelivoKursory", "VelivoProcesor", "VelivoFirewall", "VelivoCentrum", "VelivoSchowek", "VelivoEchoSync" };
        void Przywroc(string zip)
        {
            if (Silnik() == null) { Uruchom("", win); return; }
            if (MessageBox.Show(win, Tr("Zamknąć wszystkie programy Velivo i przywrócić kopię\n") + Path.GetFileName(zip) + Tr("?\n\nVelivo zapyta jeszcze o potwierdzenie i – dla kopii z innego komputera – o hasło albo klucz przeniesienia. Po przywróceniu najlepiej uruchomić komputer ponownie."), Tr("Velivo Kopia"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Stan(Tr("Zamykam programy Velivo…"), Fg);
            Task.Run(() =>
            {
                foreach (var z in new[] { "Velivo Procesor", "Velivo Firewall" })   // programy z uprawnieniami - przez ich zadanie
                    try { using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/end /tn \"" + z + "\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(5000); } catch (Exception) { }
                foreach (var n in Procesy)
                    foreach (var p in Process.GetProcessesByName(n))
                        try { if (!p.CloseMainWindow() || !p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); } } catch (Exception) { } finally { p.Dispose(); }
            }).ContinueWith(t => win.Dispatcher.BeginInvoke(new Action(() =>
            {
                var zostaly = Procesy.Where(n => { var ps = Process.GetProcessesByName(n); foreach (var x in ps) x.Dispose(); return ps.Length > 0; }).ToList();
                Stan(zostaly.Count > 0 ? Tr("⚠ Nie zamknęły się: ") + string.Join(", ", zostaly) + Tr(" – ich ustawienia mogą się nie przywrócić") : Tr("Przywraca Velivo – odpowiedz na jego pytania"), zostaly.Count > 0 ? Warn : Fg);
                Uruchom("--przywroc \"" + zip + "\"", win);
            })));
        }
    }
}
