using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Velivo;
using static VelivoSaveVault.K;

namespace VelivoSaveVault
{
    // jedna zakładka okna; ta sama nazwa z dwóch części programu (Ustawienia) = jedna zakładka z wyborem części
    sealed class Zakladka { internal string Nazwa, Ikona, Czesc; internal UIElement Widok, Stopka; internal Action Po, Pokaz; internal bool NaKoncu, Widac; internal RadioButton Wybor; internal Viewbox Znak; internal Klepsydra Praca; bool pracuje;
        internal bool Pracuje { set { if (pracuje == value) return; pracuje = value; Znak.Visibility = value ? Visibility.Collapsed : Visibility.Visible; Praca.Visibility = value ? Visibility.Visible : Visibility.Collapsed; } } }

    // 🪟 Rama okna wspólna dla Save Vault, RAM-dysku i Gaming Machine (oba razem): okno 16:9, zakładki, dziennik, ikona przy zegarze, start z Windows.
    // Część programu dokłada swoje zakładki i pozycje menu; Czesc = null, gdy program ma tylko jedną część.
    sealed class Rama
    {
        internal const string IkLog = "M5,4 H19 V20 H5 Z M8,8 H16 M8,12 H16 M8,16 H13", IkUst = "M4,7 H13 M17,7 H20 M4,17 H7 M11,17 H20 M15,5 A2,2 0 1 1 15,9 A2,2 0 1 1 15,5 M9,15 A2,2 0 1 1 9,19 A2,2 0 1 1 9,15";
        internal readonly string Pid, Nazwa; internal readonly Window Win; internal readonly System.Windows.Forms.NotifyIcon Tray; internal string Czesc; internal readonly Dispatcher Watek = Dispatcher.CurrentDispatcher;
        internal event Action Rusza, OtwieraMenu, Pokazane; internal event Action<bool> Konczy;   // Konczy: prawda = przekierowania mogą zostać (Windows się wyłącza albo pracę przejmuje Gaming Machine)
        readonly string tytul, podtytul; readonly List<Zakladka> zakladki = new List<Zakladka>(); readonly List<RadioButton> karty = new List<RadioButton>(); readonly List<Action> odswiezStart = new List<Action>(); readonly List<Button> przyciskiLog = new List<Button>();
        readonly System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip { Renderer = new CiemneMenu(), ShowImageMargin = true }; StackPanel logRows; ScrollViewer logSv;
        internal System.Windows.Forms.ToolStripItemCollection Menu => menu.Items;

        internal Rama(string pid, string nazwa, string tytul, string podtytul, string ikona)
        {
            Pid = pid; Nazwa = nazwa; this.tytul = tytul; this.podtytul = podtytul; var ico = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ikona);
            Win = new Window { Title = nazwa, Width = Math.Min(1120, SystemParameters.WorkArea.Width - 20), Height = Math.Min(630, SystemParameters.WorkArea.Height - 20), MinWidth = 800, MinHeight = 450, Background = K.Win, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { Win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(ico)); } catch (Exception) { }
            Win.Closing += (s, e) => { e.Cancel = true; Win.Hide(); };   // zamknięcie okna = program zostaje przy zegarze i pracuje dalej; całkiem - menu ikony
            Tray = new System.Windows.Forms.NotifyIcon { Text = tytul.StartsWith("Velivo") ? tytul : "Velivo " + tytul, ContextMenuStrip = menu }; try { Tray.Icon = new System.Drawing.Icon(ico); } catch (Exception) { Tray.Icon = System.Drawing.SystemIcons.Application; }
        }

        // ---------- części programu ----------
        internal Zakladka Zakladka(string nazwa, string ikona, UIElement widok, UIElement stopka, Action po = null, bool naKoncu = false) { var z = new Zakladka { Nazwa = nazwa, Ikona = ikona, Widok = widok, Stopka = stopka, Po = po, NaKoncu = naKoncu, Czesc = Czesc }; zakladki.Add(z); return z; }
        internal void PrzyciskDziennika(string t, Action a) => przyciskiLog.Add(Btn(Czesc == null ? t : t + " (" + Czesc + ")", a));
        // pozycje menu ikony: gdy program ma kilka części, każda w swoim podmenu
        internal System.Windows.Forms.ToolStripItemCollection MenuCzesci()
        {
            if (Czesc == null) return menu.Items; var p = Pozycja(menu.Items, Czesc, null); p.DropDown = new System.Windows.Forms.ToolStripDropDownMenu { Renderer = new CiemneMenu(), ShowImageMargin = true }; return p.DropDown.Items;
        }
        internal static System.Windows.Forms.ToolStripMenuItem Pozycja(System.Windows.Forms.ToolStripItemCollection m, string t, Action a) { var x = new System.Windows.Forms.ToolStripMenuItem(t); if (a != null) x.Click += (o, e) => a(); m.Add(x); return x; }
        internal static void Linia(System.Windows.Forms.ToolStripItemCollection m) => m.Add(new System.Windows.Forms.ToolStripSeparator());

        // ---------- start z Windows (w stopce ustawień i w menu) ----------
        void UstawStart(bool on) { StartZWindows.Ustaw(Pid, on ? "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --zasobnik" : null); OdswiezStart(); }
        internal void OdswiezStart() { foreach (var a in odswiezStart) a(); }
        internal UIElement StartWindows()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; var cWin = Ptaszek(T(Tr("Startuj z Windows"), 15, Fg, FontWeights.SemiBold), false, UstawStart); var cMini = Ptaszek(T(Tr("Uruchamiaj zminimalizowany"), 15, Fg, FontWeights.SemiBold), true, on => StartZWindows.UstawZminimalizowany(Pid, on)); cMini.ToolTip = Tr("Przy starcie Windows program czeka przy zegarze, bez okna.");
            foreach (var c in new[] { cWin, cMini }) { c.Height = 32; c.Margin = new Thickness(0, 0, 18, 0); sp.Children.Add(c); }
            odswiezStart.Add(() => { Zaznacz(cWin, StartZWindows.Wlaczony(Pid)); Zaznacz(cMini, StartZWindows.Zminimalizowany(Pid)); cMini.IsEnabled = cWin.IsChecked == true; }); return sp;
        }

        // ---------- złożenie okna ----------
        internal void Gotowe(bool ukryte)
        {
            Czesc = null; Zakladka(Tr("Dziennik"), IkLog, WidokLog(), StopkaLog(), null, true); var g = Siatka(62, -1, 72); g.Width = 1104; g.Height = 591;
            var head = new DockPanel { Margin = new Thickness(18, 0, 18, 0) }; var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(WPrawo(tabs));
            head.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Grad, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "V", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            head.Children.Add(Dwa(tytul, podtytul, 19, new Thickness(12, 0, 0, 0))); Dodaj(g, head, 0);
            var grupy = zakladki.OrderBy(z => z.NaKoncu).GroupBy(z => z.Nazwa).Select(x => x.ToList()).ToList(); bool ciasno = grupy.Count > 4; foreach (var z in grupy) Karta(tabs, g, z, ciasno);
            Win.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; VelivoTlo.Podpis(Win); karty[0].IsChecked = true;
            Linia(menu.Items); var mWin = Pozycja(menu.Items, Tr("Startuj z Windows"), () => UstawStart(!StartZWindows.Wlaczony(Pid))); var mMini = Pozycja(menu.Items, Tr("Uruchamiaj zminimalizowany"), () => { StartZWindows.UstawZminimalizowany(Pid, !StartZWindows.Zminimalizowany(Pid)); OdswiezStart(); }); Linia(menu.Items); Pozycja(menu.Items, Tr("Zakończ"), () => Zakoncz(false));
            menu.Opening += (s, e) => { OtwieraMenu?.Invoke(); mWin.Checked = StartZWindows.Wlaczony(Pid); mMini.Checked = StartZWindows.Zminimalizowany(Pid); mMini.Enabled = mWin.Checked; };
            Tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); }; Tray.Visible = true; CentrumZasobnik.Podlacz(Tray); OdswiezStart(); Rusza?.Invoke(); if (!ukryte) Pokaz();
        }
        void Karta(Panel tabs, Grid g, List<Zakladka> cz, bool ciasno)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal }; var ik = Ikona(cz[0].Ikona, ciasno ? 17 : 19); ik.Margin = new Thickness(0, 0, ciasno ? 7 : 9, 0); r.Children.Add(ik); cz[0].Znak = ik; cz[0].Praca = new Klepsydra(ik.Width) { Margin = ik.Margin, Visibility = Visibility.Collapsed }; r.Children.Add(cz[0].Praca); r.Children.Add(T(cz[0].Nazwa, ciasno ? 14 : 15, Fg, FontWeights.SemiBold)); int teraz = 0;
            var b = new RadioButton { Content = r, GroupName = "zakladki", Cursor = Cursors.Hand, Margin = new Thickness(karty.Count == 0 ? 0 : ciasno ? 7 : 12, 0, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x40, 0xFF, 0xFF, 0xFF), Najechane, 12, new Thickness(ciasno ? 12 : 16, 9, ciasno ? 12 : 16, 10), HorizontalAlignment.Center, Wybrane, Jasna) }; karty.Add(b); tabs.Children.Add(b);
            void Rysuj() { for (int i = 0; i < cz.Count; i++) { bool on = b.IsChecked == true && i == teraz; cz[i].Widac = on; cz[i].Widok.Visibility = cz[i].Stopka.Visibility = on ? Visibility.Visible : Visibility.Collapsed; } if (b.IsChecked == true) cz[teraz].Po?.Invoke(); }
            UIElement w = cz[0].Widok; RadioButton[] wybor = null;
            if (cz.Count > 1)
            {   // jedna zakładka, kilka części: na górze wybór, pod nim ustawienia wybranej części
                var pas = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top }; wybor = new RadioButton[cz.Count]; var srodek = new Grid { Width = 1104, Height = 457 };
                for (int i = 0; i < cz.Count; i++) { int n = i; wybor[i] = new RadioButton { GroupName = "czesc" + karty.Count, Cursor = Cursors.Hand, Height = 32, Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0), Content = T(cz[i].Czesc, 14, Fg, FontWeights.SemiBold), IsChecked = i == 0, Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 16, new Thickness(18, 0, 18, 1), HorizontalAlignment.Center, Wybrane, Jasna) }; wybor[i].Checked += (s, e) => { teraz = n; Rysuj(); }; pas.Children.Add(wybor[i]); srodek.Children.Add(cz[i].Widok); }
                var calosc = Siatka(40, -1); Dodaj(calosc, pas, 0); Dodaj(calosc, new Viewbox { Stretch = Stretch.Uniform, Child = srodek }, 1); calosc.Visibility = Visibility.Collapsed; w = calosc; b.Checked += (s, e) => calosc.Visibility = Visibility.Visible; b.Unchecked += (s, e) => calosc.Visibility = Visibility.Collapsed;
            }
            for (int i = 0; i < cz.Count; i++) { int n = i; cz[i].Wybor = b; cz[i].Pokaz = () => { if (wybor != null) wybor[n].IsChecked = true; b.IsChecked = true; }; cz[i].Widok.Visibility = cz[i].Stopka.Visibility = Visibility.Collapsed; Dodaj(g, cz[i].Stopka, 2); }
            Dodaj(g, w, 1); b.Checked += (s, e) => Rysuj(); b.Unchecked += (s, e) => Rysuj();
        }
        internal void Pokaz() { Win.Show(); if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal; Win.Activate(); Pokazane?.Invoke(); }
        internal void Zakoncz(bool zostaw) { Konczy?.Invoke(zostaw); Tray.Visible = false; Application.Current.Shutdown(); }

        // ---------- dziennik ----------
        UIElement WidokLog() { logRows = new StackPanel(); logSv = Przewijane(logRows); var k = K.Karta(logSv); k.Margin = new Thickness(18, 0, 18, 0); return k; }
        UIElement StopkaLog()
        {
            var d = Stopka(); d.LastChildFill = false; foreach (var b in przyciskiLog) { b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b); } var c = WPrawo(Btn(Tr("Wyczyść okno"), () => logRows.Children.Clear())); c.Margin = new Thickness(0); d.Children.Add(c); return d;
        }
        internal void Dziennik(string t, Brush kolor)
        {
            if (!Watek.CheckAccess()) { Watek.BeginInvoke(new Action(() => Dziennik(t, kolor))); return; } if (logRows == null) return; bool dol = logSv.VerticalOffset >= logSv.ScrollableHeight - 4;
            var d = new DockPanel { Margin = new Thickness(0, 1, 6, 1) }; var g = T(DateTime.Now.ToString("HH:mm:ss"), 13, Dim); g.Width = 66; d.Children.Add(g); d.Children.Add(T(t, 13.5, kolor)); logRows.Children.Add(d); if (logRows.Children.Count > 500) logRows.Children.RemoveAt(0); if (dol) logSv.ScrollToEnd();
        }

        // ---------- uruchomienie: jeden egzemplarz; Gaming Machine przejmuje pracę osobnych programów (te same ustawienia, więc nigdy dwa naraz) ----------
        static void Sygnal(string n) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\" + n)) ev.Set(); } catch (Exception) { } }
        void Sluchaj(string n, Action a) { var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + n); new Thread(() => { while (true) { ev.WaitOne(); Watek.BeginInvoke(a); } }) { IsBackground = true, Name = n }.Start(); }
        static Mutex Przejmij(string znak, string proces)
        {
            for (int i = 0; ; i++)
            {
                var m = new Mutex(true, @"Local\" + znak, out bool wolny); if (wolny) return m; m.Dispose(); if (i >= 60) return null; if (i == 0) Sygnal(znak + ".Zamknij");
                if (i == 30) foreach (var p in Process.GetProcessesByName(proces)) using (p) try { if (p.SessionId == Process.GetCurrentProcess().SessionId) p.Kill(); } catch (Exception) { }   // starsza wersja nie zna prośby o zamknięcie; kopie i ustawienia zapisuje całe pliki naraz, więc nic się nie urywa
                Thread.Sleep(200);
            }
        }
        internal static void Uruchom(string[] a, string znak, string pid, Func<bool, Rama> zbuduj, params string[] czesci)
        {
            using (var one = new Mutex(true, @"Local\" + znak, out bool first))
            {
                bool zWindows = a.Contains("--zasobnik") || StartZWindows.ZAutostartu(); if (!first) { if (!zWindows) Sygnal(znak + ".Pokaz"); return; }   // drugie uruchomienie (skrót) pokazuje okno działającego
                var zajete = czesci.Select(c => Przejmij("Velivo." + c, "Velivo" + c)).ToList(); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; bool ukryte = zWindows && StartZWindows.Zminimalizowany(pid);
                app.Startup += (s, e) => { var r = zbuduj(ukryte); r.Sluchaj(znak + ".Pokaz", r.Pokaz); r.Sluchaj(znak + ".Zamknij", () => r.Zakoncz(true)); foreach (var c in czesci) r.Sluchaj("Velivo." + c + ".Pokaz", r.Pokaz); app.SessionEnding += (o, x) => r.Konczy?.Invoke(StartZWindows.Wlaczony(pid)); };
                app.Run(); foreach (var m in zajete) m?.Dispose();
            }
        }
    }
}
