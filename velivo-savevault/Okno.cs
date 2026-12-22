using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Velivo;
using static VelivoSaveVault.K;

namespace VelivoSaveVault
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            using (var one = new Mutex(true, @"Local\Velivo.SaveVault", out bool first))
            {
                if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\Velivo.SaveVault.Pokaz")) ev.Set(); } catch (Exception) { } return; }   // drugie uruchomienie (skrót) - pokaż okno działającego
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var o = new Okno(); bool ukryte = args.Contains("--zasobnik") && StartZWindows.Zminimalizowany(Okno.Pid);
                app.Startup += (s, e) => o.Start(ukryte);
                app.Run();
            }
        }
    }

    // 🎮 Velivo Gaming Machine – Save Vault (makieta: dokumentacja/makieta-save-vault.html)
    sealed partial class Okno : IEkran
    {
        internal const string Pid = "VelivoSaveVault"; const string Nazwa = "Velivo Gaming Machine – Save Vault";
        const string IkGra = "M7,8 H17 A5,5 0 0 1 21.6,15 L20.8,17 A2.2,2.2 0 0 1 17,17.5 L15.5,15 H8.5 L7,17.5 A2.2,2.2 0 0 1 3.2,17 L2.4,15 A5,5 0 0 1 7,8 Z M8,10 V13 M6.5,11.5 H9.5", IkPlus = "M12,5 V19 M5,12 H19", IkUst = "M4,7 H13 M17,7 H20 M4,17 H7 M11,17 H20 M15,5 A2,2 0 1 1 15,9 A2,2 0 1 1 15,5 M9,15 A2,2 0 1 1 9,19 A2,2 0 1 1 9,15",
            IkLog = "M5,4 H19 V20 H5 Z M8,8 H16 M8,12 H16 M8,16 H13", IkFolder = "M3,6 H9 L11,8 H21 V19 H3 Z", IkOko = "M2,12 C5,7 8,5 12,5 C16,5 19,7 22,12 C19,17 16,19 12,19 C8,19 5,17 2,12 Z M12,9 A3,3 0 1 1 12,15 A3,3 0 1 1 12,9", IkZegar = "M12,3.5 A8.5,8.5 0 1 1 12,20.5 A8.5,8.5 0 1 1 12,3.5 M12,7 V12 L15.5,14",
            IkKosz = "M5,7 H19 M9,7 V4 H15 V7 M7,7 L8,20 H16 L17,7", IkTarcza = "M12,3 L20,6 V12 C20,17 16.5,20 12,21 C7.5,20 4,17 4,12 V6 Z M8.5,12 L11,14.5 L15.500,9.5", IkPc = "M3,5 H21 V16 H3 Z M9,20 H15 M12,16 V20", IkZip = "M5,4 H19 V20 H5 Z M12,4 V7 M12,9 V11 M12,13 V16";
        static readonly Brush[] Kolory = { B(0xB4, 0x53, 0x09), B(0xA1, 0x62, 0x07), B(0x15, 0x80, 0x3D), B(0x03, 0x69, 0xA1), B(0x7C, 0x3A, 0xED), B(0xB4, 0x45, 0x7A), B(0x0E, 0x74, 0x90) };
        static readonly System.Globalization.CultureInfo Kult = System.Globalization.CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL");

        readonly Silnik silnik; Window win; System.Windows.Forms.NotifyIcon tray; Dispatcher watek;
        public Okno() { silnik = new Silnik(this); }

        internal void Start(bool ukryte)
        {
            watek = Dispatcher.CurrentDispatcher; Zbuduj();
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Velivo.SaveVault.Pokaz");
            new Thread(() => { while (true) { ev.WaitOne(); watek.BeginInvoke(new Action(Pokaz)); } }) { IsBackground = true, Name = "pokaz" }.Start();
            var m = new System.Windows.Forms.ContextMenuStrip { Renderer = new CiemneMenu(), ShowImageMargin = true };
            // szybki dostęp: stan słowami, kopia, przywracanie, zakładki okna, start z Windows
            System.Windows.Forms.ToolStripMenuItem Poz(string t, Action a) { var x = new System.Windows.Forms.ToolStripMenuItem(t); x.Click += (o, e) => a(); m.Items.Add(x); return x; }
            void Linia() => m.Items.Add(new System.Windows.Forms.ToolStripSeparator()); Action Zak(int n) => () => { Pokaz(); zakladki[n].IsChecked = true; };
            var stanM = Poz("", () => { }); stanM.Enabled = false; var mPrz = Poz("", () => silnik.Przerwane = !silnik.Przerwane && silnik.Postep != null); var mStop = Poz(Tr("Zatrzymaj"), () => silnik.Zatrzymaj()); Linia();
            Poz(Tr("Otwórz"), Zak(0)); Poz(Tr("Skopiuj wszystko teraz"), Skopiuj); Poz(Tr("Przywróć wszystko na miejsca…"), silnik.PrzywrocWszystko); Poz(Tr("Otwórz folder kopii"), () => Okna.Folder(silnik.VaultRoot)); Linia();
            Poz(Tr("Dodaj grę albo folder…"), Zak(1)); Poz(Tr("Ustawienia"), Zak(2)); Poz(Tr("Dziennik"), Zak(3)); Linia();
            var mWin = Poz(Tr("Startuj z Windows"), () => { UstawStart(!StartZWindows.Wlaczony(Pid)); OdswiezUstawienia(); }); var mMini = Poz(Tr("Uruchamiaj zminimalizowany"), () => { StartZWindows.UstawZminimalizowany(Pid, !StartZWindows.Zminimalizowany(Pid)); OdswiezUstawienia(); }); Linia();
            Poz(Tr("Zakończ"), () => { silnik.Stop(); tray.Visible = false; Application.Current.Shutdown(); });
            m.Opening += (s, e) => { var p = silnik.Postep; stanM.Text = p != null ? PracaTekst(p) : Tr("Ostatnia kopia: ") + silnik.LastSync; mPrz.Visible = mStop.Visible = p != null; mPrz.Text = silnik.Przerwane ? Tr("Wznów") : Tr("Przerwij"); mWin.Checked = StartZWindows.Wlaczony(Pid); mMini.Checked = StartZWindows.Zminimalizowany(Pid); mMini.Enabled = mWin.Checked; };
            tray = new System.Windows.Forms.NotifyIcon { Text = "Velivo Save Vault", ContextMenuStrip = m, Visible = true };
            try { tray.Icon = new System.Drawing.Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "savevault.ico")); } catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            CentrumZasobnik.Podlacz(tray);
            silnik.Start(); if (!ukryte) Pokaz();
        }
        static void UstawStart(bool on) => StartZWindows.Ustaw(Pid, on ? "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --zasobnik" : null);
        void Pokaz() { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); Odswiez(); }

        // ---------- okno 16:9, całość widoczna; większe okno = większe napisy ----------
        readonly List<RadioButton> zakladki = new List<RadioButton>(); readonly List<UIElement> widoki = new List<UIElement>(); readonly List<UIElement> stopki = new List<UIElement>();
        void Zbuduj()
        {
            win = new Window { Title = Nazwa, Width = Math.Min(1120, SystemParameters.WorkArea.Width - 20), Height = Math.Min(630, SystemParameters.WorkArea.Height - 20), MinWidth = 800, MinHeight = 450, Background = Win, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "savevault.ico"))); } catch (Exception) { }
            win.Closing += (s, e) => { e.Cancel = true; win.Hide(); };   // zamknięcie okna = zostaje przy zegarze (kopie robią się dalej); całkiem - menu ikony
            var g = Siatka(62, -1, 72); g.Width = 1104; g.Height = 591;
            var head = new DockPanel { Margin = new Thickness(18, 0, 18, 0) }; var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(tabs, Dock.Right); head.Children.Add(tabs);
            head.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Grad, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "V", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            head.Children.Add(Dwa("Save Vault", "Velivo Gaming Machine", 19, new Thickness(12, 0, 0, 0))); Dodaj(g, head, 0);
            Widok(tabs, g, Tr("Moje zapisy"), IkGra, WidokGry(), StopkaGry(), Odswiez); Widok(tabs, g, Tr("Dodaj"), IkPlus, WidokDodaj(), StopkaDodaj(), OdswiezReczne);
            Widok(tabs, g, Tr("Ustawienia"), IkUst, WidokUstawienia(), StopkaUstawienia(), OdswiezUstawienia); Widok(tabs, g, Tr("Dziennik"), IkLog, WidokDziennik(), StopkaDziennik(), null);
            win.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; VelivoTlo.Podpis(win); zakladki[0].IsChecked = true;
        }
        void Widok(Panel tabs, Grid g, string nazwa, string ikona, UIElement w, UIElement stopka, Action po)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal }; var ik = Ikona(ikona, 19); ik.Margin = new Thickness(0, 0, 9, 0); r.Children.Add(ik); r.Children.Add(T(nazwa, 15, Fg, FontWeights.SemiBold)); int n = widoki.Count;
            var b = new RadioButton { Content = r, GroupName = "zakladki", Cursor = Cursors.Hand, Margin = new Thickness(n == 0 ? 0 : 12, 0, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x40, 0xFF, 0xFF, 0xFF), Najechane, 12, new Thickness(16, 9, 16, 10), HorizontalAlignment.Center, Wybrane, Jasna) };
            b.Checked += (s, e) => { for (int i = 0; i < widoki.Count; i++) widoki[i].Visibility = stopki[i].Visibility = i == n ? Visibility.Visible : Visibility.Collapsed; po?.Invoke(); };
            w.Visibility = stopka.Visibility = Visibility.Collapsed; widoki.Add(w); stopki.Add(stopka); zakladki.Add(b); tabs.Children.Add(b); Dodaj(g, w, 1); Dodaj(g, stopka, 2);
        }
        static StackPanel Dwa(string gora, string dol, double size = 15, Thickness? m = null, Brush kolor = null) { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = m ?? new Thickness() }; sp.Children.Add(Linijka(gora, size, kolor ?? Fg, FontWeights.SemiBold)); var d = Linijka(dol, 12.5, Dim); d.ToolTip = dol; sp.Children.Add(d); return sp; }
        static Border Kolo(string ikona, Brush kolor, double d = 32) => new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), Background = kolor, Child = Ikona(ikona, d * 0.58), VerticalAlignment = VerticalAlignment.Center };
        static Button Maly(string t, Action a, bool glowny = false) { var b = Btn(t, a, false, glowny); b.VerticalAlignment = VerticalAlignment.Center; ((TextBlock)b.Content).FontSize = 13; return b; }
        static Grid Kolumny(params UIElement[] el) { var g = new Grid { Margin = new Thickness(18, 0, 18, 0) }; for (int i = 0; i < el.Length; i++) { if (i > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(g, el[i], 0, i * 2); } return g; }
        static DockPanel Stopka() => new DockPanel { Margin = new Thickness(18, 0, 18, 8) };
        static T1 WPrawo<T1>(T1 e) where T1 : FrameworkElement { DockPanel.SetDock(e, Dock.Right); e.VerticalAlignment = VerticalAlignment.Center; return e; }
        static string Kiedy(DateTime d) => d == DateTime.MinValue ? "" : (d.Date == DateTime.Today ? Tr("dziś ") : d.Date == DateTime.Today.AddDays(-1) ? Tr("wczoraj ") : d.ToString("d.MM.yyyy, ")) + d.ToString("H:mm");
        static string Mb(long b) => b < 100L << 10 ? "< " + 0.1.ToString(Kult) + " MB" : b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", Kult) + " GB" : (b / 1048576.0).ToString(b < 10L << 20 ? "0.0" : "0", Kult) + " MB";
        static string TypNazwa(string t) => t == "work" ? Tr("praca") : t == "user" ? Tr("obserwowane") : Tr("gra");

        // ---------- 1. moje zapisy ----------
        Border pasek, kolo, tor, wypelnienie; volatile bool widac; public bool Widac => widac; readonly Dictionary<string, RadioButton> wiersze = new Dictionary<string, RadioButton>(StringComparer.OrdinalIgnoreCase); TextBlock stanT, stanD, szukajT; Button bStan; StackPanel gryRows, plikiRows; TextBox szukaj; readonly RadioButton[] filtry = new RadioButton[4]; string filtr = "";
        Border ikonaGry; TextBlock nazwaGry, opisGry; Panel czynnosci; Button bZazn, bCala, bInny, bTeraz, bUsun, bFolder;
        List<Pozycja> gry = new List<Pozycja>(); Pozycja wybrana; List<Plik> pliki = new List<Plik>(); readonly HashSet<string> zaznaczone = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int odswN, plikN; bool policzone; Action stanCzyn;
        UIElement WidokGry()
        {
            stanT = Linijka(Tr("Szukam zapisów gier…"), 16, Fg, FontWeights.SemiBold); stanD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(stanT); st.Children.Add(stanD);
            wypelnienie = new Border { Background = Grad, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left }; tor = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Line, Margin = new Thickness(0, 4, 0, 0), Child = wypelnienie, Visibility = Visibility.Collapsed }; st.Children.Add(tor);
            var zeg = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; zeg.Tick += (s, e) => Ruch(); win.IsVisibleChanged += (s, e) => { widac = win.IsVisible; if (widac) zeg.Start(); else zeg.Stop(); };
            kolo = Kolo(IkTarcza, B(0x15, 0xA0, 0x6B)); bStan = WPrawo(Btn(Tr("Czego brakuje?"), () => stanCzyn())); bStan.Margin = new Thickness(0); var pd = new DockPanel(); pd.Children.Add(bStan);
            bPrzerwij = Btn(Tr("Przerwij"), () => { silnik.Przerwane = !silnik.Przerwane && silnik.Postep != null; Ruch(); }); var bZatrzymaj = Btn(Tr("Zatrzymaj"), () => silnik.Zatrzymaj()); bZatrzymaj.Margin = new Thickness(0); bPrzerwij.ToolTip = Tr("Czeka w tym miejscu, aż klikniesz Wznów."); bZatrzymaj.ToolTip = Tr("Kończy tę czynność. To, co już skopiowane, zostaje.");
            praca = WPrawo(new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed }); praca.Children.Add(bPrzerwij); praca.Children.Add(bZatrzymaj); pd.Children.Add(praca); pd.Children.Add(kolo); pd.Children.Add(st);
            pasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            var lewa = Siatka(38, -1); var gora = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
            szukaj = new TextBox { Width = 150, FontSize = 13.5, Foreground = Fg, CaretBrush = Fg, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }; szukajT = T(Tr("Szukaj…"), 13.5, Dim); szukajT.IsHitTestVisible = false; szukajT.VerticalAlignment = VerticalAlignment.Center; szukajT.Margin = new Thickness(3, 0, 0, 0);
            var sg = new Grid(); sg.Children.Add(szukaj); sg.Children.Add(szukajT); szukaj.TextChanged += (s, e) => { szukajT.Visibility = szukaj.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; RysujGry(); };
            gora.Children.Add(WPrawo(new Border { CornerRadius = new CornerRadius(15), BorderBrush = VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Height = 30, Padding = new Thickness(12, 0, 12, 0), Child = sg }));
            var fl = new StackPanel { Orientation = Orientation.Horizontal }; var typy = new[] { "", "game", "work", "user" };
            for (int i = 0; i < 4; i++) { var ty = typy[i]; var f = filtry[i] = new RadioButton { GroupName = "filtr", Cursor = Cursors.Hand, Height = 30, Margin = new Thickness(0, 0, 8, 0), Content = T("", 13.5, Fg, FontWeights.SemiBold), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 15, new Thickness(12, 0, 12, 1), HorizontalAlignment.Center, Wybrane, Jasna) }; f.IsChecked = i == 0; f.Checked += (s, e) => { filtr = ty; RysujGry(); }; fl.Children.Add(f); }
            gora.Children.Add(fl); Dodaj(lewa, gora, 0); gryRows = new StackPanel(); Dodaj(lewa, Przewijane(gryRows), 1);
            var prawa = Siatka(44, 22, -1, 112); ikonaGry = new Border(); nazwaGry = Linijka("", 17, Fg, FontWeights.SemiBold); nazwaGry.VerticalAlignment = VerticalAlignment.Center; var nd = new DockPanel(); nd.Children.Add(ikonaGry); nd.Children.Add(nazwaGry); Dodaj(prawa, nd, 0); opisGry = Linijka("", 12.5, Dim); Dodaj(prawa, opisGry, 1);
            plikiRows = new StackPanel(); Dodaj(prawa, Przewijane(plikiRows), 2);
            bZazn = Maly(Tr("Przywróć zaznaczone"), () => PrzywrocPliki(false, null), true); bCala = Maly(Tr("Całą grę"), () => PrzywrocPliki(true, null)); bInny = Maly(Tr("Do innego folderu…"), () => { var d = WybierzFolder(Tr("Gdzie zapisać pliki z kopii?"), null); if (d != null) PrzywrocPliki(false, d); }); bTeraz = Maly(Tr("Skopiuj teraz"), () => { silnik.Kopiuj(wybrana); });
            bUsun = Maly(Tr("Usuń…"), Usun); bFolder = Lista(new[] { Tr("Otwórz folder"), Tr("Zapisy w grze"), Tr("Kopie"), Tr("Starsze wersje") }, 0, i => { ((TextBlock)bFolder.Content).Text = Tr("Otwórz folder") + " ▾"; if (wybrana != null && i > 0) Okna.Folder(i == 1 ? wybrana.Zrodlo ?? "" : i == 2 ? wybrana.Kopia : wybrana.Starsze); });
            ((MenuItem)bFolder.ContextMenu.Items[0]).Visibility = Visibility.Collapsed; ((TextBlock)bFolder.Content).FontSize = 13;
            czynnosci = new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom }; foreach (var b in new[] { bZazn, bCala, bInny, bTeraz, bFolder, bUsun }) { b.Margin = new Thickness(0, 6, 7, 0); czynnosci.Children.Add(b); } Dodaj(prawa, czynnosci, 3);
            var dwie = new Grid { Margin = new Thickness(18, 0, 18, 0) }; dwie.ColumnDefinitions.Add(new ColumnDefinition()); dwie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); dwie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) }); Dodaj(dwie, Karta(lewa), 0); Dodaj(dwie, Karta(prawa), 0, 2);
            var g = Siatka(71, -1); Dodaj(g, pasek, 0); Dodaj(g, dwie, 1); PokazGre(); return g;
        }
        UIElement StopkaGry()
        {
            var d = Stopka(); var b = Btn(Tr("Skopiuj wszystko teraz"), Skopiuj, true, true); b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b);
            var o = WPrawo(Btn(Tr("Otwórz folder kopii"), () => Okna.Folder(silnik.VaultRoot))); o.Margin = new Thickness(0); d.Children.Add(o); d.Children.Add(WPrawo(Btn(Tr("Przywróć wszystko na miejsca…"), () => silnik.PrzywrocWszystko())));
            var t = T(Tr("Wybrane gry kopiują się same, gdy zapiszą postęp."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return d;
        }
        static void Napis(TextBlock t, string s) { t.Text = s; t.ToolTip = s; }

        // lista liczona poza wątkiem okna; liczy się tylko, gdy okno widać
        public void Odswiez()
        {
            if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Odswiez)); return; }
            if (win == null || !win.IsVisible || zakladki[0].IsChecked != true) { return; }
            int nr = ++odswN;
            Task.Run(() => silnik.Lista()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                if (nr != odswN) return; if (t.IsFaulted) { Dziennik(t.Exception.GetBaseException().Message, Waga.Blad); return; }
                var baza = wybrana?.Baza; gry = t.Result; policzone = true; wybrana = gry.FirstOrDefault(x => x.Baza == baza) ?? gry.FirstOrDefault(); if (wybrana?.Baza != baza) zaznaczone.Clear();
                RysujGry(); PokazGre(); Stan();
            })));
        }
        void RysujGry()
        {
            if (gryRows == null) return; var typy = new[] { "", "game", "work", "user" }; var nazwy = new[] { Tr("Wszystko "), Tr("Gry "), Tr("Praca "), Tr("Obserwowane ") };
            for (int i = 0; i < 4; i++) ((TextBlock)filtry[i].Content).Text = nazwy[i] + gry.Count(x => i == 0 || x.Typ == typy[i]);
            wiersze.Clear(); gryRows.Children.Clear(); var l = gry.Where(x => (filtr == "" || x.Typ == filtr) && x.Nazwa.IndexOf(szukaj.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            if (l.Count == 0) { var p = T(!policzone || (gry.Count == 0 && !silnik.Przeszukane) ? Tr("Szukam zapisów gier…") : gry.Count == 0 ? Tr("Nie znalazłem jeszcze żadnych zapisów. Dodaj grę w zakładce Dodaj.") : Tr("Nic tu nie pasuje."), 14, Dim); p.Margin = new Thickness(4, 10, 0, 0); gryRows.Children.Add(p); return; }
            foreach (var x in l)
            {
                var rb = new RadioButton { Content = Wiersz(x, silnik.Przeszukane), GroupName = "gry", Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0), Height = 51, ToolTip = x.Zrodlo, Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 10, new Thickness(10, 0, 10, 0), HorizontalAlignment.Stretch, Wybrane, Jasna) };
                var baza = x.Baza; wiersze[baza] = rb; rb.IsChecked = x == wybrana; rb.Checked += (o, e) => { wybrana = gry.FirstOrDefault(y => y.Baza.Equals(baza, StringComparison.OrdinalIgnoreCase)); zaznaczone.Clear(); PokazGre(); }; gryRows.Children.Add(rb);
            }
        }
        static DockPanel Wiersz(Pozycja p, bool przeszukane)
        {
            var d = new DockPanel(); d.Children.Add(Literka(p, 36));
            string s; Brush k; if (p.Nowa) { s = Tr("czeka na wybór"); k = Warn; } else if (p.Plikow == 0) { s = Tr("czeka na kopię"); k = Warn; } else if (p.Czeka > 0) { s = Tr("do skopiowania: ") + p.Czeka; k = Warn; } else if (p.Wlasny) { s = Tr("to nie gra"); k = Warn; } else if (!p.Pilnowana) { s = przeszukane ? Tr("tylko w kopii") : Tr("sprawdzam…"); k = Dim; } else if (!p.JestZrodlo) { s = Tr("brak zapisów w grze"); k = Dim; } else { s = Tr("✓ kopia aktualna"); k = Ok; }
            var st = WPrawo(T(s, 13.5, k)); st.Width = 145; st.TextAlignment = TextAlignment.Right; st.Margin = new Thickness(12, 0, 0, 0); d.Children.Add(st); if (p.Plikow > 0) d.Children.Add(WPrawo(T(Tr("wersje: ") + p.Wersji, 13.5, Dim)));
            d.Children.Add(Dwa(p.Nazwa, TypNazwa(p.Typ) + (p.Plikow > 0 ? " · " + Kiedy(p.Ostatnia) + " · " + Mb(p.Rozmiar) : ""), 15, new Thickness(12, 0, 10, 0)));
            return d;
        }
        static string PracaTekst(Silnik.Praca p) => p.Co + (p.Ile > 1 ? ": " + p.Nr + Tr(" z ") + p.Ile + " · " + (int)(100L * (p.Nr - 1) / p.Ile) + "%" : "…");
        // postęp: czytany z silnika 5 razy na sekundę, tylko gdy widać okno; krótka praca (poniżej pół sekundy) nie miga
        bool pokazujePrace; double faza; int ostatniStan = -1; StackPanel praca; Button bPrzerwij;
        void Ruch()
        {
            while (silnik.Gotowe.TryDequeue(out var g))
            {
                int i = gry.FindIndex(x => x.Baza.Equals(g.Baza, StringComparison.OrdinalIgnoreCase)); if (i < 0) continue; bool ta = wybrana == gry[i]; gry[i] = g;
                if (wiersze.TryGetValue(g.Baza, out var rb)) rb.Content = Wiersz(g, silnik.Przeszukane); if (ta) { wybrana = g; PokazGre(); }
            }
            var p = silnik.Postep; bool szuka = p == null && !silnik.Przeszukane && silnik.Szuka;
            if (!szuka && (p == null || (DateTime.UtcNow - p.Od).TotalMilliseconds < 500)) { if (pokazujePrace) { pokazujePrace = false; tor.Visibility = praca.Visibility = Visibility.Collapsed; Stan(); } return; }
            if (!pokazujePrace) { Stan(); pokazujePrace = true; tor.Visibility = Visibility.Visible; bStan.Visibility = Visibility.Collapsed; ostatniStan = -1; }
            int st = szuka ? 0 : silnik.Przerwane ? 2 : 1;
            if (st != ostatniStan)
            {   // przyciski i kolor tylko przy zmianie stanu
                ostatniStan = st; bool pauza = st == 2; praca.Visibility = st == 0 ? Visibility.Collapsed : Visibility.Visible; ((TextBlock)bPrzerwij.Content).Text = pauza ? Tr("Wznów") : Tr("Przerwij");
                pasek.Background = pauza ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); pasek.BorderBrush = pauza ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4); kolo.Background = pauza ? B(0xB4, 0x7A, 0x12) : B(0x0E, 0x9F, 0xB5);
            }
            double w = tor.ActualWidth;
            bool nieznane = szuka || p.Ile < 2; if (nieznane) { faza = (faza + 0.03) % 1; wypelnienie.Width = w * 0.2; wypelnienie.Margin = new Thickness(w * 0.8 * (1 - Math.Abs(2 * faza - 1)), 0, 0, 0); }
            else { wypelnienie.Margin = new Thickness(0); wypelnienie.Width = w * Math.Max(0.01, (p.Nr - 1.0) / p.Ile); }
            stanT.Text = szuka ? Tr("Szukam zapisów gier…") : (silnik.Przerwane ? Tr("Przerwane – ") : "") + PracaTekst(p);
            Napis(stanD, szuka ? Tr("Za pierwszym razem trwa to chwilę.") : p.Nazwa + (p.Plik == null ? "" : " · " + p.Plik) + " · " + Tr("plików: ") + p.Plikow + " · " + Mb(p.Bajtow));
        }
        static Border Literka(Pozycja p, double d) { int h = 0; foreach (var c in p.Nazwa) h = (h * 31 + c) & 0xFFFF; var z = p.Nazwa.FirstOrDefault(char.IsLetterOrDigit); return new Border { Width = d, Height = d, CornerRadius = new CornerRadius(10), Background = Kolory[h % Kolory.Length], VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = z == 0 ? "•" : char.ToUpper(z).ToString(), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; }
        void PokazGre()
        {
            int nr = ++plikN; var p = wybrana; czynnosci.IsEnabled = p != null; czynnosci.Opacity = p == null ? 0.45 : 1; if (p == null) { ikonaGry.Child = null; nazwaGry.Text = opisGry.Text = ""; plikiRows.Children.Clear(); pliki.Clear(); return; }
            ikonaGry.Child = Literka(p, 36); nazwaGry.Text = p.Nazwa; nazwaGry.ToolTip = p.Nazwa; nazwaGry.Margin = new Thickness(12, 0, 0, 0); Napis(opisGry, p.Wlasny ? Tr("To dane programów Velivo, nie gra. Usuń tę kopię.") : p.Zrodlo ?? Tr("Nie wiem, skąd są te zapisy – użyj „Do innego folderu…”"));
            bTeraz.IsEnabled = p.JestZrodlo && p.Pilnowana; Guziki();
            Task.Run(() => Silnik.Pliki(p)).ContinueWith(t => watek.BeginInvoke(new Action(() => { if (nr != plikN || t.IsFaulted) return; pliki = t.Result; RysujPliki(); })));
        }
        void Guziki() { bool jest = wybrana != null && wybrana.Plikow > 0; bool miejsce = jest && wybrana.Zrodlo != null && !wybrana.Wlasny; bZazn.IsEnabled = miejsce && zaznaczone.Count > 0; bCala.IsEnabled = miejsce; bInny.IsEnabled = jest; }
        const int NajPlikow = 200;
        void RysujPliki()
        {
            plikiRows.Children.Clear(); zaznaczone.IntersectWith(pliki.Select(x => x.Rel)); Guziki();
            foreach (var x in pliki.Take(NajPlikow))
            {
                var f = x; var w = new DockPanel { Height = 46 }; var b = WPrawo(Maly(Tr("Wersje: ") + f.Wersji, () => OknoWersji(wybrana, f))); b.Margin = new Thickness(6, 0, 4, 0); b.IsEnabled = f.Wersji > 1; w.Children.Add(b);
                var op = Dwa(f.Rel, Kiedy(f.Data) + " · " + Mb(f.Rozmiar), 14); op.ToolTip = f.Rel; w.Children.Add(Ptaszek(op, zaznaczone.Contains(f.Rel), on => { if (on) zaznaczone.Add(f.Rel); else zaznaczone.Remove(f.Rel); Guziki(); }));
                plikiRows.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w });
            }
            if (pliki.Count > NajPlikow) plikiRows.Children.Add(T(Tr("Starszych plików nie pokazuję, jest ich jeszcze: ") + (pliki.Count - NajPlikow) + Tr(". „Całą grę” przywraca wszystkie."), 13, Dim));
            if (pliki.Count == 0) plikiRows.Children.Add(T(Tr("Ta gra nie ma jeszcze kopii."), 14, Dim));
        }
        void PrzywrocPliki(bool wszystkie, string cel)
        {
            var p = wybrana; if (p == null) return; var l = pliki.Where(x => wszystkie || zaznaczone.Contains(x.Rel) || (cel != null && zaznaczone.Count == 0)).ToList(); bool swoj = cel == null; cel = cel ?? p.Zrodlo; if (l.Count == 0 || cel == null) return;
            if (!swoj || Zapytaj(Tr("Przywrócić zapisy?"), p.Nazwa + " · " + Tr("plików: ") + l.Count + "\n" + cel + "\n\n" + Tr("Obecne pliki trafią do starszych wersji, więc da się do nich wrócić. Najlepiej, gdy gra jest zamknięta."), Tr("Przywróć")))
                silnik.Przywroc(p, l.Select(x => new KeyValuePair<string, string>(x.Rel, x.Pelna)).ToList(), cel);
        }
        void Usun()
        {
            var p = wybrana; if (p == null) return;
            if (p.Wlasny) { if (Zapytaj(Tr("Usunąć kopię?"), Tr("To dane programów Velivo, które trafiły tu przez pomyłkę. Zniknie tylko ta kopia, same programy i ich dane zostają."), Tr("Usuń kopię"), true)) silnik.Usun(p, true, false); return; }
            int w = Wybor(Tr("Co usunąć?"), p.Nazwa, new[] { (Tr("Tylko kopię"), Tr("Zapisy w grze zostają. Ten folder nie będzie już kopiowany.")), (Tr("Tylko zapisy w grze"), Tr("Kopia zostaje i można ją przywrócić.")), (Tr("Kopię i zapisy w grze"), Tr("Postęp zniknie na stałe. Tego nie da się cofnąć.")) }, Tr("Dalej"));
            if (w < 0 || (w > 0 && !Zapytaj(Tr("Na pewno usunąć?"), p.Nazwa + "\n" + (p.Zrodlo ?? "") + "\n\n" + (w == 1 ? Tr("Zapisy znikną z gry, kopia zostaje.") : Tr("Znikną zapisy w grze i cała kopia ze starszymi wersjami.")), Tr("Usuń"), true))) return;
            silnik.Usun(p, w != 1, w != 0);
        }

        // pasek stanu: słowami, zawsze z czynnością naprawy
        public void Stan()
        {
            if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Stan)); return; }
            if (pasek == null || pokazujePrace) return;   // w trakcie pracy pasek pokazuje postęp
            string t, d; bool dobrze = false; string b = Tr("Czego brakuje?"); Action c = Braki;
            int czeka = gry.Count(x => !x.Nowa && (x.Czeka > 0 || x.Plikow == 0)), nowe = silnik.NoweIle;
            if (silnik.StaryDziala) { t = Tr("Kopie robi teraz stary Gaming Machine"); d = Tr("Wyłącz w nim moduł Save'y, a ten program przejmie kopie sam."); b = null; }
            else if (!silnik.MiejsceWybrane) { t = Tr("Wybierz miejsce na kopie"); d = Tr("Bez tego kopie nie powstaną."); b = Tr("Wybierz…"); c = () => { var m = GdzieKopie(Path.GetDirectoryName(silnik.VaultRoot)); if (m != null) silnik.Enqueue(() => silnik.UstawMiejsce(m)); }; }
            else if (!silnik.KopieDostepne) { t = Tr("Dysk z kopiami jest niedostępny"); d = Tr("Podłącz dysk ") + Path.GetPathRoot(silnik.VaultRoot) + Tr(" albo wybierz inne miejsce."); b = Tr("Zmień miejsce"); c = () => zakladki[2].IsChecked = true; }
            else if (!policzone || (!silnik.Przeszukane && gry.Count == 0)) { t = Tr("Szukam zapisów gier…"); d = Tr("Za pierwszym razem trwa to chwilę."); b = null; }
            else if (nowe > 0) { t = Tr("Znalezione foldery z zapisami: ") + nowe + Tr(" – wybierz, co kopiować"); d = Tr("Bez Twojej zgody niczego z nich nie kopiuję."); b = Tr("Wybierz…"); c = WybierzNowe; }
            else if (gry.Count == 0) { t = Tr("Nie znalazłem jeszcze zapisów gier"); d = Tr("Zagraj w grę albo dodaj ją sam."); b = Tr("Dodaj"); c = () => zakladki[1].IsChecked = true; }
            else
            {
                dobrze = czeka == 0; if (!dobrze && silnik.Zostalo > 0) { b = Tr("Wznów"); c = silnik.KopiujWszystko; }
                t = !dobrze && silnik.Zostalo > 0 ? Tr("Kopiowanie zatrzymane, czeka gier: ") + czeka : dobrze ? Tr("Wszystkie zapisy mają aktualną kopię") : Tr("Gry z nowymi zapisami do skopiowania: ") + czeka;
                d = Tr("Gry i foldery: ") + gry.Count + " · " + Tr("ostatnia zmiana w kopii ") + Kiedy(gry.Max(x => x.Ostatnia)) + " · " + Mb(gry.Sum(x => x.Rozmiar + x.Historia)) + " · " + Path.GetPathRoot(silnik.VaultRoot);
            }
            stanT.Text = t; Napis(stanD, d); bStan.Visibility = b == null ? Visibility.Collapsed : Visibility.Visible; if (b != null) ((TextBlock)bStan.Content).Text = b; stanCzyn = c;
            pasek.Background = dobrze ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12); pasek.BorderBrush = dobrze ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D); kolo.Background = dobrze ? B(0x15, 0xA0, 0x6B) : B(0xB4, 0x7A, 0x12);
        }
        // bez wybranych gier przycisk najpierw pyta, co kopiować
        void Skopiuj() { if (silnik.GamesCount == 0 && silnik.NoweIle > 0) { Pokaz(); WybierzNowe(); } else silnik.KopiujWszystko(); }
        void WybierzNowe()
        {
            win.Cursor = Cursors.Wait; Napis(stanD, Tr("Liczę rozmiary…"));
            Task.Run(() => silnik.DoWyboru()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; Stan(); if (t.IsFaulted || t.Result.Count == 0) return;
                var l = WybierzGry(Tr("Co kopiować?"), t.Result, Tr("Kopiuj zaznaczone"), Tr("Odznacz to, co nie jest grą. Odznaczone będą pomijane. Największe są na górze."), true); if (l == null) return;
                silnik.Wybrane(l, t.Result.Except(l).ToList());
            })));
        }
        void Braki()
        {
            var l = silnik.Braki; if (l.Count == 0) { Komunikat(Tr("Czego brakuje?"), silnik.Przeszukane ? Tr("Niczego. Każdy folder, który wygląda na zapisy gry, ma kopię.") : Tr("Jeszcze szukam. Zajrzyj tu za chwilę.")); return; }
            var w = Pytanie(Tr("Czego brakuje?"), Tr("Te foldery wyglądają na zapisy, ale nie mają kopii. Jeśli to gra, dodaj folder."), l.Select(x => x.Key + "  (" + x.Value + ")").ToList(), Tr("Dodaj folder"), null, Tr("Zamknij")); if (w == "Yes") zakladki[1].IsChecked = true;
        }

        // ---------- 2. dodaj ----------
        StackPanel reczneRows;
        UIElement WidokDodaj()
        {
            Border Kaf(string ik, Brush k, string t, string o, string b, Action a) { var g = Siatka(50, 30, -1, 40); var c = Kolo(ik, k, 44); c.HorizontalAlignment = HorizontalAlignment.Left; Dodaj(g, c, 0); var tt = T(t, 17, Fg, FontWeights.SemiBold); tt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, tt, 1); var op = T(o, 14, Dim); op.Margin = new Thickness(0, 5, 0, 0); Dodaj(g, op, 2); var bt = Btn(b, a); bt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, bt, 3); return Karta(g); }
            var kaf = Kolumny(Kaf(IkGra, B(0x7C, 0x3A, 0xED), Tr("Gra albo program"), Tr("Wskaż skrót lub plik .exe. Folder z zapisami znajdę sam."), Tr("Wybierz skrót…"), DodajSkrot), Kaf(IkFolder, B(0x0E, 0x9F, 0xB5), Tr("Folder z zapisami"), Tr("Gdy wiesz, gdzie gra trzyma zapisy."), Tr("Wybierz folder…"), () => DodajFolder(false)), Kaf(IkOko, B(0x15, 0xA0, 0x6B), Tr("Dowolny folder do pilnowania"), Tr("Na przykład projekty muzyczne albo dokumenty."), Tr("Wybierz folder…"), () => DodajFolder(true)));
            var lis = Siatka(34, -1, 42); Dodaj(lis, Tytul(Tr("Dodane ręcznie i pomijane")), 0); reczneRows = new StackPanel(); Dodaj(lis, Przewijane(reczneRows), 1); var bp = Btn(Tr("Pomijaj folder…"), () => { var d = WybierzFolder(Tr("Którego folderu nie kopiować?"), null); if (d != null) { silnik.Pomijaj(d); OdswiezReczne(); } }); bp.VerticalAlignment = VerticalAlignment.Bottom; bp.ToolTip = Tr("Istniejąca kopia zostaje, nowe zapisy z tego folderu nie będą kopiowane."); Dodaj(lis, bp, 2);
            var k2 = Karta(lis); k2.Margin = new Thickness(18, 14, 18, 0); var s = Siatka(205, -1); Dodaj(s, kaf, 0); Dodaj(s, k2, 1); return s;
        }
        UIElement StopkaDodaj()
        {
            var d = Stopka(); var b = WPrawo(Btn(Tr("Przeszukaj dyski teraz"), () => { silnik.Przeszukaj(); zakladki[0].IsChecked = true; })); b.Margin = new Thickness(0); d.Children.Add(b);
            d.Children.Add(autoGry = Ptaszek(Dwa(Tr("Rozpoznawaj gry samo"), Tr("Program na pełnym ekranie to gra. Zapisów szukam dopiero po wyjściu z niej, więc gra nie zwalnia.")), silnik.AutoDetectGames, on => { silnik.AutoDetectGames = on; silnik.Ustaw("AutoDetectGames", on); })); return d;
        }
        CheckBox autoGry;
        void OdswiezReczne()
        {
            Zaznacz(autoGry, silnik.AutoDetectGames); reczneRows.Children.Clear(); var l = silnik.Reczne(); if (l.Count == 0) reczneRows.Children.Add(T(Tr("Nic. Gry z typowych miejsc znajduję sam."), 14, Dim));
            foreach (var x in l)
            {
                var y = x; var w = new DockPanel { Height = 44 }; var b = WPrawo(Maly(Tr("Usuń z listy"), () => { silnik.UsunZListy(y.Key, y.Value); OdswiezReczne(); })); b.Margin = new Thickness(12, 0, 4, 0); w.Children.Add(b); bool gl = y.Key.EndsWith("RootDirs");
                w.Children.Add(WPrawo(T(y.Key == "ExcludedDirs" ? Tr("pomijany") : TypNazwa(y.Key.StartsWith("Work") ? "work" : y.Key.StartsWith("User") ? "user" : "game") + (gl ? Tr(" · każdy podfolder osobno") : ""), 14, y.Key == "ExcludedDirs" ? Warn : Dim))); w.Children.Add(Dwa(Path.GetFileName(y.Value.TrimEnd('\\')), y.Value)); reczneRows.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w });
            }
        }
        void DodajSkrot()
        {
            var o = new Microsoft.Win32.OpenFileDialog { Title = Tr("Wybierz skrót albo program"), Filter = Tr("Skróty i programy") + "|*.lnk;*.exe", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop), DereferenceLinks = false }; if (o.ShowDialog(win) != true) return;
            var exe = o.FileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Okna.CelSkrotu(o.FileName) : o.FileName; if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { Komunikat(Tr("Dodaj grę"), Tr("Ten skrót nie prowadzi do programu. Wskaż plik .exe gry albo folder z zapisami.")); return; }
            win.Cursor = Cursors.Wait;
            Task.Run(() => silnik.SzukajZapisow(exe)).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; var l = t.IsFaulted ? new List<string>() : t.Result; var n = l.Where(x => !silnik.Objety(x)).ToList();
                if (l.Count == 0) { Komunikat(Tr("Dodaj grę"), Tr("Nie znalazłem folderu z zapisami. Wskaż go przyciskiem „Folder z zapisami”.")); return; }
                if (n.Count == 0) { Komunikat(Tr("Dodaj grę"), Tr("Zapisy tej gry mają już kopię.")); return; }
                int w = Wybor(Tr("Co to jest?"), string.Join("\n", n), new[] { (Tr("Gra"), Tr("Kopia trafi do gier.")), (Tr("Program do pracy"), Tr("Kopia trafi do folderu Praca.")) }, Tr("Dodaj")); if (w < 0) return;
                int ok = n.Count(x => silnik.Dodaj(x, w == 1 ? "work" : "game", false)); OdswiezReczne(); Komunikat(Tr("Dodaj grę"), ok == n.Count ? Tr("Dodane. Pierwsza kopia zrobi się za chwilę.") : Tr("Nie udało się zapisać listy gier. Powód jest w Dzienniku."));
            })));
        }
        void DodajFolder(bool pilnowany)
        {
            var d = WybierzFolder(pilnowany ? Tr("Którego folderu pilnować?") : Tr("Gdzie gra trzyma zapisy?"), null); if (d == null) return; string typ = "user";
            if (Silnik.WKopii(silnik, d)) { Komunikat(Tr("Dodaj folder"), Tr("To jest folder kopii. Wybierz folder z zapisami.")); return; }
            if (!pilnowany) { int t = Wybor(Tr("Co to jest?"), d, new[] { (Tr("Gra"), Tr("Kopia trafi do gier.")), (Tr("Program do pracy"), Tr("Kopia trafi do folderu Praca.")) }, Tr("Dalej")); if (t < 0) return; typ = t == 1 ? "work" : "game"; }
            var pod = FileX.SafeDirs(d); int g = pod.Length == 0 ? 0 : Wybor(Tr("Co jest w środku?"), d, new[] { (Tr("Jedna gra albo jeden projekt"), Tr("Cały folder to jedna kopia.")), (Tr("Wiele, każdy w swoim podfolderze"), Tr("Podfoldery: ") + pod.Length + Tr(". Nowe dojdą same.")) }, Tr("Dodaj")); if (g < 0) return;
            if (g == 1 ? silnik.Glowny(d, typ) : silnik.Objety(d)) { Komunikat(Tr("Dodaj folder"), Tr("Ten folder ma już kopię.")); return; }
            bool ok = silnik.Dodaj(d, typ, g == 1); OdswiezReczne(); Komunikat(Tr("Dodaj folder"), ok ? Tr("Dodane. Pierwsza kopia zrobi się za chwilę.") : Tr("Nie udało się zapisać listy gier. Powód jest w Dzienniku."));
        }

        // ---------- 3. ustawienia (działają od razu) ----------
        RadioButton[] rTryb, rUsun; CheckBox cMuzyka, cUsun, cPraca, cObs, cDruga, cZip, cWin, cMini; TextBlock tGry, tPraca, tObs, tDruga; Button bDruga; readonly List<Action> liczby = new List<Action>(); bool wczytuje;
        static RadioButton Kropka(string grupa, string t, string o, Action a)
        {
            var kr = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = Brushes.White }; var k = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 10, 0), Child = kr, VerticalAlignment = VerticalAlignment.Center };
            var d = new DockPanel(); d.Children.Add(k); if (o == null) { var x = T(t, 14.5); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); } else { var x = Dwa(t, o, 14.5); ((TextBlock)x.Children[0]).FontWeight = FontWeights.Normal; ((TextBlock)x.Children[1]).TextWrapping = TextWrapping.Wrap; d.Children.Add(x); }
            var r = new RadioButton { Content = d, GroupName = grupa, Cursor = Cursors.Hand, MinHeight = 28, Margin = new Thickness(0, 2, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 8, new Thickness(4, 1, 4, 1), HorizontalAlignment.Stretch) };
            void Rys() { bool on = r.IsChecked == true; kr.Visibility = on ? Visibility.Visible : Visibility.Hidden; k.Background = on ? B(0x0E, 0x9F, 0xB5) : Brushes.Transparent; k.BorderBrush = on ? Turkus : B(0x8F, 0x9A, 0xC4); }
            r.Checked += (s, e) => { Rys(); a?.Invoke(); }; r.Unchecked += (s, e) => Rys(); Rys(); return r;
        }
        static void Zaznacz(CheckBox c, bool on) { if (c.IsChecked == on) return; c.IsChecked = on; }
        UIElement WidokUstawienia()
        {
            StackPanel Sp(UIElement tyt, params UIElement[] e) { var s = new StackPanel(); s.Children.Add(tyt); foreach (var x in e) s.Children.Add(x); return s; }
            Action Raz(Action a) => () => { if (!wczytuje) a(); };
            RadioButton Tryb(string v, string t, string o) => Kropka("tryb", t, o, Raz(() => { silnik.SyncMode = v; silnik.Ustaw("SyncMode", v); })); RadioButton Pol(string v, string t) => Kropka("usun", t, null, Raz(() => { silnik.DeletionPolicy = v; silnik.Ustaw("DeletionPolicy", v); }));
            rTryb = new[] { Tryb("onchange", Tr("Od razu po zmianie"), "…"), Tryb("1min", Tr("Co 1 minutę"), null), Tryb("5min", Tr("Co 5 minut"), null) }; rUsun = new[] { Pol("keep", Tr("Zostaw w kopii")), Pol("mirror", Tr("Usuń też z kopii")), Pol("ask", Tr("Zapytaj mnie")) };
            cUsun = Ptaszek(T(Tr("Zauważaj usunięte pliki"), 14.5), true, on => { silnik.SyncDeletions = on; silnik.Ustaw("SyncDeletions", on); foreach (var r in rUsun) r.IsEnabled = on; }); cUsun.Height = 29;
            cMuzyka = Ptaszek(T(Tr("Także projekty muzyczne"), 14.5), false, silnik.UstawMuzyke); cMuzyka.Height = 29; cMuzyka.ToolTip = Tr("Projekty Cubase, Ableton, FL Studio i innych programów oraz nagrania zapisane, gdy taki program działa. Trafiają do folderu Praca.");
            FrameworkElement Miejsce(UIElement lewo, TextBlock sciezka, string typ) { var w = new DockPanel { Height = 47 }; var b = WPrawo(Maly(Tr("Zmień…"), () => ZmienMiejsce(typ, sciezka.Text))); b.Margin = new Thickness(6, 0, 0, 0); w.Children.Add(b); w.Children.Add(lewo); return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w }; }
            UIElement Napisy(string t, out TextBlock s) { var x = Dwa(t, "", 14.5); s = (TextBlock)x.Children[1]; return x; }
            var cGry = Ptaszek(Napisy(Tr("Gry"), out tGry), true, on => { }); cGry.IsHitTestVisible = cGry.Focusable = false; ((Border)((DockPanel)cGry.Content).Children[0]).Opacity = 0.5;
            cPraca = Ptaszek(Napisy(Tr("Praca"), out tPraca), true, on => { silnik.VaultEnabled["work"] = on; silnik.Ustaw("VaultWorkEnabled", on); silnik.Przeszukaj(); }); cObs = Ptaszek(Napisy(Tr("Obserwowane"), out tObs), true, on => { silnik.VaultEnabled["user"] = on; silnik.Ustaw("VaultUserEnabled", on); silnik.Przeszukaj(); });
            cPraca.ToolTip = cObs.ToolTip = Tr("Wyłączenie zatrzymuje nowe kopie. Istniejące zostają.");
            tDruga = Linijka("", 13, Dim); tDruga.Margin = new Thickness(4, 5, 0, 7); bDruga = Maly(Tr("Zmień…"), () => { var f = WybierzFolder(Tr("Folder drugiej kopii, np. na innym komputerze"), silnik.NucPath); if (f != null) { silnik.NucPath = f; silnik.Ustaw("NucPath", f); UstawDruga(true); } });
            cDruga = Ptaszek(T(Tr("Także na innym komputerze"), 14.5), false, on => { if (on && silnik.NucPath.Length == 0) { var f = WybierzFolder(Tr("Folder drugiej kopii, np. na innym komputerze"), null); if (f == null) { UstawDruga(false); return; } silnik.NucPath = f; silnik.Ustaw("NucPath", f); } UstawDruga(on); }); cDruga.Height = 29; cDruga.ToolTip = Tr("Kopie gier trafiają też tam – tylko nowe i nowsze pliki, nic nie jest usuwane.");
            UIElement Liczba(string t, int[] w, string jedn, Func<int> czytaj, Action<int> pisz)
            {
                var d = new DockPanel { Height = 36 }; string N(int v) => v + jedn; var b = Lista(w.Select(N).ToArray(), 0, i => pisz(w[i])); b.Margin = new Thickness(0); d.Children.Add(WPrawo(b)); var x = T(t, 14); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); liczby.Add(() => ((TextBlock)b.Content).Text = N(czytaj()) + " ▾"); return d;
            }
            var lim = Sp(Tytul(Tr("Limity"), IkUst, B(0xCA, 0x8A, 0x04)), Liczba(Tr("Wersji każdego pliku"), new[] { 3, 5, 10, 20, 50, 100 }, "", () => silnik.KeepVersions, v => { silnik.KeepVersions = v; silnik.Ustaw("KeepVersions", v); }), Liczba(Tr("Największy plik – gry"), new[] { 50, 100, 200, 500, 1000, 2000 }, " MB", () => silnik.MaxFileMB, v => { silnik.MaxFileMB = v; silnik.Ustaw("MaxFileMB", v); }), Liczba(Tr("Największy plik – praca"), new[] { 200, 500, 1000, 2048, 4096, 8192 }, " MB", () => silnik.MaxFileMBWork, v => { silnik.MaxFileMBWork = v; silnik.Ustaw("MaxFileMBWork", v); }),
                Liczba(Tr("Pełne sprawdzenie co"), new[] { 15, 30, 60, 120, 240 }, " min", () => silnik.PollEverySec / 60, v => { silnik.PollEverySec = v * 60; silnik.Ustaw("PollEverySec", v * 60); }), Liczba(Tr("Szukanie nowych gier co"), new[] { 15, 30, 60, 120, 240 }, " min", () => silnik.RediscoverMin, v => { silnik.RediscoverMin = v; silnik.Ustaw("RediscoverMin", v); }));
            var zb = new StackPanel { Orientation = Orientation.Horizontal }; zb.Children.Add(Btn(Tr("Zapisz do ZIP…"), ZapiszZip)); zb.Children.Add(Btn(Tr("Wczytaj ZIP…"), WczytajZip)); cZip = Ptaszek(T(Tr("Razem ze starszymi wersjami"), 14.5), false, on => { }); cZip.Height = 32;
            Grid Kol(double h, UIElement a, UIElement b) { var g = Siatka(h, -1); Dodaj(g, Karta(a), 0); Dodaj(g, Karta(b, 12), 1); return g; }
            return Kolumny(Kol(208, Sp(Tytul(Tr("Kiedy kopiować"), IkZegar, B(0x7C, 0x3A, 0xED)), rTryb.Cast<UIElement>().Concat(new[] { cMuzyka }).ToArray()), Sp(Tytul(Tr("Gdy usuniesz zapis w grze"), IkKosz, B(0xB4, 0x45, 0x7A)), new UIElement[] { cUsun }.Concat(rUsun).ToArray())),
                Kol(210, Sp(Tytul(Tr("Gdzie leżą kopie"), IkFolder, B(0x0E, 0x9F, 0xB5)), Miejsce(cGry, tGry, "game"), Miejsce(cPraca, tPraca, "work"), Miejsce(cObs, tObs, "user")), Sp(Tytul(Tr("Druga kopia"), IkPc, B(0x15, 0xA0, 0x6B)), cDruga, tDruga, bDruga)), Kol(245, lim, Sp(Tytul(Tr("Na inny komputer"), IkZip, B(0x7C, 0x3A, 0xED)), zb, cZip)));
        }
        void UstawDruga(bool on) { silnik.MirrorToNuc = on; silnik.Ustaw("MirrorToNuc", on); OdswiezUstawienia(); }
        UIElement StopkaUstawienia()
        {
            var d = Stopka(); d.Children.Add(WPrawo(T(Tr("Zmiany działają od razu"), 13, Dim)));
            cWin = Ptaszek(T(Tr("Startuj z Windows"), 15, Fg, FontWeights.SemiBold), false, on => { UstawStart(on); OdswiezUstawienia(); }); cMini = Ptaszek(T(Tr("Uruchamiaj zminimalizowany"), 15, Fg, FontWeights.SemiBold), true, on => StartZWindows.UstawZminimalizowany(Pid, on)); cMini.ToolTip = Tr("Przy starcie Windows program czeka przy zegarze, bez okna.");
            foreach (var c in new[] { cWin, cMini }) { c.Height = 32; c.Margin = new Thickness(0, 0, 18, 0); d.Children.Add(c); } d.LastChildFill = false; return d;
        }
        void OdswiezUstawienia()
        {
            wczytuje = true;
            rTryb[silnik.SyncMode == "1min" ? 1 : silnik.SyncMode == "5min" ? 2 : 0].IsChecked = true; rUsun[silnik.DeletionPolicy == "mirror" ? 1 : silnik.DeletionPolicy == "ask" ? 2 : 0].IsChecked = true; Zaznacz(cUsun, silnik.SyncDeletions); foreach (var r in rUsun) r.IsEnabled = silnik.SyncDeletions;
            ((TextBlock)((StackPanel)((DockPanel)rTryb[0].Content).Children[1]).Children[1]).Text = Tr("najwyżej raz na ") + (silnik.OnChangeMinIntervalSec < 60 ? silnik.OnChangeMinIntervalSec + " s" : silnik.OnChangeMinIntervalSec / 60 + " min");
            Zaznacz(cMuzyka, silnik.ProjektyMuzyczne); Zaznacz(cPraca, silnik.VaultEnabled["work"]); Zaznacz(cObs, silnik.VaultEnabled["user"]); Napis(tGry, silnik.VaultRoot); Napis(tPraca, silnik.WorkVaultRoot); Napis(tObs, silnik.UserVaultRoot);
            Zaznacz(cDruga, silnik.MirrorToNuc); Napis(tDruga, silnik.NucPath.Length == 0 ? Tr("Folder nie jest wybrany") : silnik.NucPath); bDruga.IsEnabled = silnik.MirrorToNuc; foreach (var a in liczby) a();
            Zaznacz(cWin, StartZWindows.Wlaczony(Pid)); Zaznacz(cMini, StartZWindows.Zminimalizowany(Pid)); cMini.IsEnabled = cWin.IsChecked == true; wczytuje = false;
        }
        void ZmienMiejsce(string typ, string teraz)
        {
            var f = WybierzFolder(Tr("Gdzie trzymać kopie?"), teraz); if (f == null || f.Equals(teraz, StringComparison.OrdinalIgnoreCase)) return;
            if (!DobreMiejsce(f) || !Zapytaj(Tr("Zmienić miejsce kopii?"), f + "\n\n" + Tr("Dotychczasowe kopie zostają w starym folderze i nie są przenoszone. W nowym kopie zaczną się od początku."), Tr("Zmień"))) return;
            silnik.ZmienMiejsce(typ, f); OdswiezUstawienia();
        }
        bool DobreMiejsce(string f)
        {
            if (Silnik.RamDysk(f)) { Komunikat(Tr("Gdzie trzymać kopie?"), Tr("To jest dysk w pamięci RAM. Jego zawartość znika po wyłączeniu komputera, więc kopie by przepadły. Wybierz zwykły dysk.")); return false; }
            try { Directory.CreateDirectory(f); var p = Path.Combine(f, ".velivo-proba"); File.WriteAllText(p, ""); File.Delete(p); return true; } catch (Exception ex) { Komunikat(Tr("Gdzie trzymać kopie?"), Tr("W tym folderze nie da się zapisywać: ") + ex.Message); return false; }
        }
        void ZapiszZip()
        {
            Task.Run(() => silnik.DoPaczki()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                if (t.IsFaulted || t.Result.Count == 0) { Komunikat("ZIP", Tr("Nie ma jeszcze żadnej kopii.")); return; }
                var l = WybierzGry(Tr("Które gry zapisać?"), t.Result, Tr("Dalej")); if (l == null || l.Count == 0) return;
                var o = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP|*.zip", FileName = "Save Vault " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".zip" }; if (o.ShowDialog(win) == true) silnik.ZapiszZip(l, o.FileName, cZip.IsChecked == true);
            })));
        }
        void WczytajZip()
        {
            var o = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" }; if (o.ShowDialog(win) != true) return; var tmp = Path.Combine(Path.GetTempPath(), "SaveVault-" + Guid.NewGuid().ToString("N")); win.Cursor = Cursors.Wait;
            Task.Run(() => silnik.OtworzZip(o.FileName, tmp)).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; List<Paczka> l = null;
                if (t.IsFaulted) Komunikat("ZIP", Tr("Nie udało się otworzyć: ") + t.Exception.GetBaseException().Message); else if (t.Result == null || t.Result.Count == 0) Komunikat("ZIP", Tr("W tym pliku nie ma kopii zapisów z Save Vault."));
                else { l = WybierzGry(Tr("Które gry wczytać?"), t.Result, Tr("Wczytaj")); if (l != null && l.Any(x => x.Jest) && !Zapytaj("ZIP", Tr("Gry, które mają już kopię: ") + l.Count(x => x.Jest) + "\n" + Tr("Obecna kopia trafi do starszych wersji."), Tr("Wczytaj"))) l = null; }
                if (l == null || l.Count == 0) Task.Run(() => FileX.DeleteTree(tmp)); else silnik.WczytajZip(l, tmp);
            })));
        }

        // ---------- 4. dziennik ----------
        StackPanel logRows; ScrollViewer logSv;
        UIElement WidokDziennik() { logRows = new StackPanel(); logSv = Przewijane(logRows); var k = Karta(logSv); k.Margin = new Thickness(18, 0, 18, 0); return k; }
        UIElement StopkaDziennik()
        {
            var d = Stopka(); d.LastChildFill = false; foreach (var b in new[] { Btn(Tr("Raport kopii"), () => silnik.Raport()), Btn(Tr("Otwórz plik dziennika"), () => Okna.Otworz(Silnik.LogFile)), Btn(Tr("Folder ustawień"), () => Okna.Folder(Silnik.Dane)) }) { b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b); }
            var c = WPrawo(Btn(Tr("Wyczyść okno"), () => logRows.Children.Clear())); c.Margin = new Thickness(0); d.Children.Add(c); return d;
        }
        public void Dziennik(string t, Waga w)
        {
            if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(() => Dziennik(t, w))); return; }
            if (logRows == null) return; bool dol = logSv.VerticalOffset >= logSv.ScrollableHeight - 4;
            var d = new DockPanel { Margin = new Thickness(0, 1, 6, 1) }; var g = T(DateTime.Now.ToString("HH:mm:ss"), 13, Dim); g.Width = 66; d.Children.Add(g); d.Children.Add(T(t, 13.5, w == Waga.Blad ? Hot : w == Waga.Uwaga ? Warn : w == Waga.Dobrze ? Ok : w == Waga.Cicho ? Dim : Fg));
            logRows.Children.Add(d); if (logRows.Children.Count > 500) logRows.Children.RemoveAt(0); if (dol) logSv.ScrollToEnd();
        }
    }
}
