// Velivo Echo Sync – okno główne (WPF budowane kodem, zatwierdzona makieta dokumentacja/makieta-echosync.html, wariant B).
// Ten plik: układ okna, lista zadań, edytor zadania. Praca (harmonogram, obserwacja, synchronizacja) – Okno.Praca.cs,
// podgląd zmian – Okno.Podglad.cs, okna dialogowe – Okno.Dialogi.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MojSync
{
    public partial class Okno : Window
    {
        Config cfg;
        readonly Engine engine = new Engine();
        bool loading, busy;
        readonly bool autoMode, startHidden;
        readonly string autoTaskName;
        int exitCode;

        SyncTask editing;   // zadanie wczytane do edytora
        bool dirty;         // edytor ma niezapisane zmiany
        int kier;           // kierunek w edytorze (SyncDirection)

        // ---------- elementy okna
        Image logo; TextBlock tAuto, pustaLista;
        Border panelDecyzji; TextBlock lblDecyzji;
        TextBox txtSearchTasks; ListBox lstTasks; Button btnDecyzjeLista, btnDuplikuj, btnUsunZadanie, btnTaskUp, btnTaskDown;
        Border kartaFoldery, kartaUstawienia;
        TextBlock lblLewyTytul, lblLewyOpis, lblPrawyTytul, lblPrawyOpis, lblDirMode, lblTarget;
        TextBox txtLeft, txtRight; Strzalka arrow;
        StackPanel celeLewe, celePrawe; Button btnDodajCel; TextBlock gwiazdaL, gwiazdaP;
        Wykres[] wykresy;
        TextBlock lblStatusBar, tUstawienia, lblInfo, linkStalaDecyzja;
        TextBox txtName, txtExcl, txtTylko, numInterval;
        CheckBox chkEnabled, chkSubFolder, chkMirror, chkWersje, chkInterval, chkWatch, chkAutomation, chkAutostart;
        Wybor cmbDelete, cmbWatchDelay;
        Button btnSave, btnDiscard, btnPreview, btnSync, btnRunAll, btnCancel;
        Postep progress; TextBlock lblStatus, lblSpeed;
        Button zakPodglad, zakDziennik; Grid strPodglad; ListBox txtLog;

        const string RunName = "VelivoEchoSync";   // dawny samodzielny Echo Sync: „MojSynchronizator” - usuwany przy przeniesieniu (Config.PrzeniesZeStarego)
        internal static readonly List<string> StartLog = new List<string>();   // wpisy sprzed otwarcia okna (przeniesienie ze starego Echo Sync)
        static readonly string WersjaProgramu = typeof(Okno).Assembly.GetName().Version.Major + "." + typeof(Okno).Assembly.GetName().Version.Minor.ToString("00");   // „1.24”

        // Ile ciszy musi minąć po ostatniej zmianie, zanim ruszy synchronizacja.
        static readonly int[] CZASY_CISZY = { 5, 30, 60, 180, 300 };
        static readonly string[] NAZWY_CISZY = { Tr("5 sekund"), Tr("30 sekund"), Tr("1 minuta"), Tr("3 minuty"), Tr("5 minut") };
        static readonly string[] NAZWY_KIERUNKU = { Tr("Lewy  →  Prawy"), Tr("Prawy  →  Lewy"), Tr("Dwukierunkowo  ⇄") };

        public Okno(bool auto, string taskName, bool hidden)
        {
            autoMode = auto; autoTaskName = taskName; startHidden = hidden;
            cfg = Config.Load();
            if (!cfg.AutomationEnabled) { foreach (var t0 in cfg.Tasks) t0.AutoOn = false; cfg.AutomationEnabled = true; }   // dawna wspólna „wstrzymana” -> każde zadanie osobno

            Title = "Velivo Echo Sync";
            Velivo.VelivoTlo.Podpis(this);   // ✍ podpis autora
            S.Okno(this);
            var wa = SystemParameters.WorkArea;   // okno od razu tak duże, żeby wszystko było widać (ale nie większe niż ekran)
            Width = Math.Min(1380, wa.Width); Height = Math.Min(900, wa.Height); MinWidth = 980; MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (auto) { ShowInTaskbar = false; WindowState = WindowState.Minimized; }

            Content = Zbuduj();
            UstawPodglad(true);
            BuildTray();
            RefreshTaskList(0);
            Closing += OnClosing;
            StateChanged += delegate { if (WindowState == WindowState.Minimized && !autoMode) HideToTray(); };
            logTimer.Tick += delegate { FlushLog(); }; logTimer.Start();
            scheduler.Tick += delegate { SchedulerTick(); };
        }

        // start: okno, ikona przy zegarze albo tryb /auto (bez okna)
        internal void Uruchom()
        {
            if (autoMode) { Show(); RunAuto(); return; }   // okno zminimalizowane, bez paska zadań - zamknięcie kończy program z kodem wyniku
            if (!startHidden) Show();
            scheduler.Start();
            foreach (var w in StartLog) AppendLog(w);
            AppendLog(Tr("Program uruchomiony. Automatyka włączona w zadaniach: ") + cfg.Tasks.Count(x => x.AutoOn && !x.Unsaved) + " z " + cfg.Tasks.Count(x => !x.Unsaved));
        }

        // ================================================================== układ okna

        UIElement Zbuduj()
        {
            var root = new DockPanel();

            // nagłówek: logo (kręci się w trakcie pracy), nazwa, wersja, stan automatyki
            var glowa = new DockPanel { Margin = new Thickness(16, 12, 16, 10) };
            logo = new Image { Width = 46, Height = 46, Source = LogoKlatka(0, false), Margin = new Thickness(0, 0, 14, 0) };
            DockPanel.SetDock(logo, Dock.Left); glowa.Children.Add(logo);
            tAuto = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 13 }; DockPanel.SetDock(tAuto, Dock.Right); glowa.Children.Add(tAuto);
            var tyt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            tyt.Children.Add(S.Txt("Velivo Echo Sync", 22, S.Tekst, true));
            tyt.Children.Add(S.Txt(Tr("synchronizacja i kopie lustrzane – dyski lokalne i sieciowe · ") + WersjaProgramu, 12, S.Szary));
            glowa.Children.Add(tyt);
            var glowaB = new Border { BorderBrush = S.Kreska, BorderThickness = new Thickness(0, 0, 0, 1), Child = glowa };
            DockPanel.SetDock(glowaB, Dock.Top); root.Children.Add(glowaB);

            // pasek decyzji: widoczny tak długo, jak coś czeka (wsuwa się zamiast pojawiać skokowo)
            lblDecyzji = S.Txt("", 13, S.Uwaga, true, true);
            var bDec = S.Btn(Tr("Zdecyduj teraz"), OtworzDecyzje, Tr("Po drugiej stronie coś skasowano. Kliknij, żeby zdecydować: przywrócić czy usunąć też u siebie."), true);
            var pd = new DockPanel { Margin = new Thickness(14, 8, 14, 8) }; DockPanel.SetDock(bDec, Dock.Right); pd.Children.Add(bDec); pd.Children.Add(lblDecyzji);
            panelDecyzji = new Border { Background = S.Bursztyn, BorderBrush = S.Uwaga, BorderThickness = new Thickness(0, 0, 0, 1), Child = pd, Height = 0, ClipToBounds = true };
            DockPanel.SetDock(panelDecyzji, Dock.Top); root.Children.Add(panelDecyzji);

            var uklad = new Grid { Margin = new Thickness(10) };
            uklad.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            uklad.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var lewa = ListaZadan(); lewa.Margin = new Thickness(0, 0, 10, 0); uklad.Children.Add(lewa);
            var prawa = Prawa(); Grid.SetColumn(prawa, 1); uklad.Children.Add(prawa);
            root.Children.Add(uklad);
            return root;
        }

        FrameworkElement ListaZadan()
        {
            var dp = new DockPanel();
            var nag = S.Txt(Tr("Zadania"), 13, S.Szary, true); nag.Margin = new Thickness(2, 0, 0, 6); DockPanel.SetDock(nag, Dock.Top); dp.Children.Add(nag);
            txtSearchTasks = S.Pole_("", Tr("Szukaj zadania po nazwie. Enter = następne dopasowanie.")); txtSearchTasks.Margin = new Thickness(0, 0, 0, 8);
            var szuk = Podpowiedz(txtSearchTasks, Tr("🔍 Szukaj zadania…")); DockPanel.SetDock(szuk, Dock.Top); dp.Children.Add(szuk);
            txtSearchTasks.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; FindNextTask(); } };
            txtSearchTasks.TextChanged += delegate { taskSearchDirty = true; RefreshTaskList(Math.Max(0, cfg.Tasks.IndexOf(Current))); };

            var dol = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom);
            var r1 = new WrapPanel();
            foreach (var b in new[] { S.Btn(Tr("➕ Nowe"), () => AddTask(new SyncTask { SubFolder = true }), Tr("Nowe zadanie synchronizacji"), true),
                                      btnDuplikuj = S.Btn(Tr("Duplikuj"), DuplicateTask, Tr("Kopia zaznaczonego zadania z tymi samymi ustawieniami")),
                                      btnUsunZadanie = S.Btn(Tr("Usuń"), DeleteTask, Tr("Usuwa zadanie z listy (foldery na dysku zostają, chyba że wybierzesz inaczej)")),
                                      btnTaskUp = S.Btn("▲", () => MoveTask(-1), Tr("Przesuń zadanie wyżej")),
                                      btnTaskDown = S.Btn("▼", () => MoveTask(1), Tr("Przesuń zadanie niżej")) })
            { b.Margin = new Thickness(0, 0, 6, 6); r1.Children.Add(b); }
            dol.Children.Add(r1);
            var bArch = S.Btn(Tr("🗂 Archiwum kopii"), OtworzArchiwum, Tr("Pokazuje, co leży w _SyncArchive i ile zajmuje.\nStąd czyścisz je ręcznie albo ustawiasz, po ilu dniach stare kopie mają znikać same."));
            bArch.HorizontalAlignment = HorizontalAlignment.Left; dol.Children.Add(bArch);
            btnDecyzjeLista = S.Btn(Tr("❗ Decyzje do podjęcia"), OtworzDecyzje, Tr("Po drugiej stronie coś skasowano. Kliknij, żeby zdecydować: przywrócić czy usunąć też u siebie."));
            btnDecyzjeLista.Foreground = S.Uwaga; btnDecyzjeLista.Margin = new Thickness(0, 6, 0, 0); btnDecyzjeLista.HorizontalAlignment = HorizontalAlignment.Left; btnDecyzjeLista.Visibility = Visibility.Collapsed;
            dol.Children.Add(btnDecyzjeLista);
            dp.Children.Add(dol);

            lstTasks = S.Lista(); ScrollViewer.SetHorizontalScrollBarVisibility(lstTasks, ScrollBarVisibility.Disabled);
            lstTasks.SelectionChanged += delegate { TaskSelectionChanged(); };
            // pusta lista mówi, co zrobić (zamiast pustego pola)
            pustaLista = S.Txt(Tr("Nie masz jeszcze zadań.\n\nKliknij „Nowe”, wybierz folder źródłowy i docelowy, potem „💾 Zapisz” i „▶ Synchronizuj”."), 12.5, S.Szary, false, true);
            pustaLista.VerticalAlignment = VerticalAlignment.Top; pustaLista.Margin = new Thickness(4, 6, 4, 0);
            var gl = new Grid(); gl.Children.Add(lstTasks); gl.Children.Add(pustaLista);
            dp.Children.Add(gl);
            return S.KartaB(dp);
        }

        // pole z szarą podpowiedzią, gdy puste
        static UIElement Podpowiedz(TextBox tb, string tekst)
        {
            var g = new Grid(); g.Children.Add(tb);
            var p = new TextBlock { Text = tekst, Foreground = S.Szary, IsHitTestVisible = false, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            p.SetBinding(MarginProperty, new System.Windows.Data.Binding("Margin") { Source = tb, Converter = new PrzesuniecieMarginesu() });
            g.Children.Add(p);
            Action ustaw = () => p.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            tb.TextChanged += delegate { ustaw(); }; ustaw();
            return g;
        }
        sealed class PrzesuniecieMarginesu : System.Windows.Data.IValueConverter
        {
            public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { var m = (Thickness)v; return new Thickness(m.Left + 9, m.Top, 0, m.Bottom); }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
        }

        UIElement Prawa()
        {
            var dp = new DockPanel();
            var gora = new StackPanel(); DockPanel.SetDock(gora, Dock.Top); dp.Children.Add(gora);
            gora.Children.Add(kartaFoldery = S.KartaB(Foldery()));
            kartaUstawienia = S.KartaB(Ustawienia()); kartaUstawienia.Margin = new Thickness(0, 10, 0, 0); gora.Children.Add(kartaUstawienia);

            // przyciski uruchamiania
            var rz = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            btnPreview = S.Btn(Tr("🔍 Analizuj"), () => StartSelected(false), Tr("Czysta analiza – skanuje oba foldery i pokazuje, co zostanie skopiowane lub usunięte.\nNiczego nie zmienia na dysku."));
            btnSync = S.Btn(Tr("▶ Synchronizuj"), () => StartSelected(true), Tr("Synchronizuje TYLKO zaznaczone zadanie – zgodnie z jego ustawieniami (wszystkie jego cele)."), true);
            btnRunAll = S.Btn(Tr("▶▶ Uruchom wszystkie włączone"), () => StartWork(cfg.Tasks.Where(x => x.Enabled && !x.Unsaved).ToList(), true, true, false), Tr("Synchronizuje po kolei wszystkie włączone zadania"));
            btnCancel = S.Btn(Tr("■ Przerwij"), () => { engine.Cancel = true; SetStatus("Przerywanie..."); }, Tr("Przerywa bieżącą synchronizację")); btnCancel.IsEnabled = false;
            var bRobo = S.Btn(Tr("📦 Kopiuj / Przenieś"), OpenRobo, Tr("Jednorazowe kopiowanie lub przenoszenie folderów (robocopy)"));
            foreach (var b in new[] { btnPreview, btnSync, btnRunAll, btnCancel, bRobo }) { b.Margin = new Thickness(0, 0, 8, 6); rz.Children.Add(b); }
            chkAutomation = S.Chk(Tr("Automatyka tego zadania"), Tr("Automatyka zaznaczonego zadania: synchronizacja co N minut i po wykryciu zmian.\nWyłączona – to zadanie tylko ręcznie (Synchronizuj). Inne zadania działają dalej."));
            chkAutomation.Margin = new Thickness(8, 0, 14, 6);
            chkAutomation.Click += delegate
            {
                var t = Current;
                if (loading || t == null || t.AutoOn == (chkAutomation.IsChecked == true)) return;
                t.AutoOn = chkAutomation.IsChecked == true;   // od razu, bez „Zapisz”
                SaveConfig(); watchersDirty = true; lastEdit = DateTime.MinValue;
                AppendLog("„" + t.Name + Tr("”: automatyka ") + (t.AutoOn ? Tr("włączona") : Tr("wstrzymana")));
                OdswiezListeZadan();
            };
            chkAutostart = S.Chk(Tr("Uruchamiaj z Windows"), Tr("Echo Sync startuje razem z Windows jako ikona przy zegarze i pilnuje zadań w tle."));
            chkAutostart.Margin = new Thickness(0, 0, 0, 6); chkAutostart.IsChecked = Velivo.StartZWindows.Wlaczony(RunName);
            chkAutostart.Click += delegate
            {
                bool chce = chkAutostart.IsChecked == true;
                try { Velivo.StartZWindows.Ustaw(RunName, chce ? "\"" + Program.ExePath + "\" /tray" : null); }
                catch (Exception ex) { Dlg.Info(this, Tr("Nie udało się zmienić startu z Windows: ") + ex.Message); }
                chkAutostart.IsChecked = Velivo.StartZWindows.Wlaczony(RunName);   // stan z Windows, nie z kliknięcia
                if (chce && chkAutostart.IsChecked != true)
                    Dlg.Info(this, Tr("Windows nie pozwolił włączyć startu z Windows – start jest wyłączony w ustawieniach systemu.\n\nWłącz go tam: Ustawienia → Aplikacje → Autostart → Velivo Echo Sync."));
            };
            rz.Children.Add(chkAutomation); rz.Children.Add(chkAutostart);
            DockPanel.SetDock(rz, Dock.Top); dp.Children.Add(rz);

            // postęp i stan
            var ps = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            progress = new Postep(); ps.Children.Add(progress);
            var st = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            lblSpeed = S.Txt("", 12.5, S.Nieb); DockPanel.SetDock(lblSpeed, Dock.Right); st.Children.Add(lblSpeed);
            lblStatus = S.Txt(Tr("Gotowy."), 12.5, S.Szary); st.Children.Add(lblStatus);
            ps.Children.Add(st);
            DockPanel.SetDock(ps, Dock.Top); dp.Children.Add(ps);

            // zakładki: Podgląd zmian / Dziennik
            var zak = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            zakPodglad = Zakladka(Tr("Podgląd zmian"), () => UstawPodglad(true)); zakDziennik = Zakladka(Tr("Dziennik"), () => UstawPodglad(false));
            zak.Children.Add(zakPodglad); zak.Children.Add(zakDziennik);
            DockPanel.SetDock(zak, Dock.Top); dp.Children.Add(zak);
            var tresc = new Grid();
            tresc.Children.Add(strPodglad = Podglad());
            txtLog = Dziennik(); tresc.Children.Add(txtLog);
            dp.Children.Add(new Border { Background = S.Pole, BorderBrush = S.KartaRamka, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(0, 8, 8, 8), Padding = new Thickness(8), Child = tresc });
            return dp;
        }

        static Button Zakladka(string t, Action a)
        {
            var b = S.Btn(t, a); b.BorderThickness = new Thickness(1, 1, 1, 0); b.Margin = new Thickness(0, 0, 2, 0); b.Padding = new Thickness(14, 6, 14, 6);
            b.Template = ZakladkaSzablon; return b;
        }
        static readonly ControlTemplate ZakladkaSzablon = ZakTpl();
        static ControlTemplate ZakTpl()
        {
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7, 7, 0, 0));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 0));
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); t.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, S.Najechane, "bd")); t.Triggers.Add(h);
            return t;
        }

        void UstawPodglad(bool podglad)
        {
            strPodglad.Visibility = podglad ? Visibility.Visible : Visibility.Collapsed;
            txtLog.Visibility = podglad ? Visibility.Collapsed : Visibility.Visible;
            foreach (var (b, on) in new[] { (zakPodglad, podglad), (zakDziennik, !podglad) })
            { b.Background = on ? S.Pole : Brushes.Transparent; b.BorderBrush = on ? S.KartaRamka : Brushes.Transparent; b.Foreground = on ? S.Tekst : S.Szary; }
        }

        // ---------- karta folderów (makieta B): źródło | strzałka | cele (główny ★ + dodatkowe z ✕, „➕ Dodaj cel…”), wykresy, pasek ostatniej synchronizacji
        UIElement Foldery()
        {
            var sp = new StackPanel();
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            txtLeft = S.Pole_("", Tr("Folder lewy – lokalny albo sieciowy (\\\\serwer\\udział)")); txtRight = S.Pole_("", Tr("Folder prawy – lokalny albo sieciowy (\\\\serwer\\udział)"));
            celeLewe = new StackPanel(); celePrawe = new StackPanel();
            g.Children.Add(StronaFolderu(txtLeft, celeLewe, out lblLewyTytul, out lblLewyOpis, out gwiazdaL));
            var srodek = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 22, 10, 0) };
            arrow = new Strzalka(); arrow.Klik += () => { kier = (kier + 1) % 3; KierunekZmieniony(); };
            srodek.Children.Add(arrow);
            lblDirMode = new TextBlock { Foreground = S.Szary, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0), Cursor = Cursors.Hand, ToolTip = Tr("Wybierz kierunek synchronizacji") };
            lblDirMode.MouseLeftButtonUp += delegate
            {
                var m = new ContextMenu { PlacementTarget = lblDirMode };
                for (int i = 0; i < 3; i++) { int k = i; var mi = new MenuItem { Header = (i == kier ? "✓  " : "     ") + NAZWY_KIERUNKU[i] }; mi.Click += delegate { if (kier != k) { kier = k; KierunekZmieniony(); } }; m.Items.Add(mi); }
                m.IsOpen = true;
            };
            srodek.Children.Add(lblDirMode);
            var swap = new TextBlock { Text = Tr("Zamień miejscami"), Foreground = S.Nieb, FontSize = 12, TextDecorations = TextDecorations.Underline, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0), Cursor = Cursors.Hand, ToolTip = Tr("Zamienia foldery lewy i prawy (kierunek zostaje)") };
            swap.MouseLeftButtonUp += delegate { string sw = txtLeft.Text; txtLeft.Text = txtRight.Text; txtRight.Text = sw; };
            srodek.Children.Add(swap);
            Grid.SetColumn(srodek, 1); g.Children.Add(srodek);
            var pr = StronaFolderu(txtRight, celePrawe, out lblPrawyTytul, out lblPrawyOpis, out gwiazdaP); Grid.SetColumn(pr, 2); g.Children.Add(pr);
            sp.Children.Add(g);

            btnDodajCel = S.Btn(Tr("➕ Dodaj cel…"), DodajCel, Tr("Kolejny folder docelowy: dostaje to samo co główny cel, z tymi samymi ustawieniami.\nTylko synchronizacja w jedną stronę."));
            btnDodajCel.Padding = new Thickness(10, 3, 10, 3); btnDodajCel.HorizontalAlignment = HorizontalAlignment.Left;
            lblTarget = S.Txt("", 11.5, S.Szary); lblTarget.Margin = new Thickness(0, 4, 0, 0);

            var wyk = new Grid { Margin = new Thickness(-3, 10, -3, 0) };
            wykresy = new[] { new Wykres(RodzajWykresu.Procesor), new Wykres(RodzajWykresu.Dysk), new Wykres(RodzajWykresu.Siec) };
            for (int i = 0; i < 3; i++) { wyk.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(wykresy[i], i); wyk.Children.Add(wykresy[i]); }
            sp.Children.Add(wyk);

            lblStatusBar = new TextBlock { Foreground = S.Tekst, FontWeight = FontWeights.SemiBold, FontSize = 12.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            sp.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(0x59, 0x6A, 0x3B, 0xE0)), BorderBrush = S.RamkaZazn, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 8, 0, 0), Child = lblStatusBar });
            return sp;
        }

        UIElement StronaFolderu(TextBox tb, StackPanel cele, out TextBlock tytul, out TextBlock opis, out TextBlock gwiazda)
        {
            var dp = new DockPanel();
            var ik = new TextBlock { Text = "📁", FontSize = 30, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(ik, Dock.Left); dp.Children.Add(ik);
            var sp = new StackPanel();
            var nag = new DockPanel();
            var spr = S.Btn(Tr("Sprawdź"), () => TestPath(tb.Text), Tr("Sprawdza, czy folder jest dostępny i czy wolno w nim zapisywać")); spr.Padding = new Thickness(9, 2, 9, 2); spr.Margin = new Thickness(6, 0, 0, 0);
            var wyb = S.Btn("📂", () => Browse(tb), Tr("Wybierz folder")); wyb.Padding = new Thickness(7, 2, 7, 2); wyb.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(wyb, Dock.Right); DockPanel.SetDock(spr, Dock.Right); nag.Children.Add(wyb); nag.Children.Add(spr);
            var tp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tytul = new TextBlock { FontWeight = FontWeights.Bold, Foreground = S.Tekst }; opis = new TextBlock { Foreground = S.Szary, TextTrimming = TextTrimming.CharacterEllipsis };
            tp.Children.Add(tytul); tp.Children.Add(opis);
            nag.Children.Add(tp);
            sp.Children.Add(nag);
            // ★ przed głównym celem, gdy celów jest kilka (makieta B)
            gwiazda = new TextBlock { Text = "★", Foreground = S.Uwaga, FontSize = 15, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, ToolTip = Tr("Główny cel – dodatkowe cele niżej dostają to samo") };
            var pole = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; DockPanel.SetDock(gwiazda, Dock.Left); pole.Children.Add(gwiazda); pole.Children.Add(tb);
            sp.Children.Add(pole);
            cele.Margin = new Thickness(0, 5, 0, 0); sp.Children.Add(cele);
            dp.Children.Add(sp);
            tb.TextChanged += delegate { EditorChanged(); };
            return dp;
        }

        // ---------- karta ustawień zadania (wiersze jak w makiecie: etykieta | pole | dodatek)
        UIElement Ustawienia()
        {
            var sp = new StackPanel();
            var nag = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            tUstawienia = S.Txt(Tr("Ustawienia zadania"), 13, S.Szary, true); nag.Children.Add(tUstawienia);
            sp.Children.Add(nag);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            int row = 0;
            void Wiersz(string etykieta, UIElement srodek, UIElement prawy = null)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = S.Txt(etykieta, 13, S.Szary); Grid.SetRow(l, row); g.Children.Add(l);
                if (srodek is FrameworkElement fe) fe.Margin = new Thickness(0, 3, 8, 3);
                Grid.SetRow(srodek, row); Grid.SetColumn(srodek, 1); if (prawy == null) Grid.SetColumnSpan(srodek, 2); g.Children.Add(srodek);
                if (prawy != null) { Grid.SetRow(prawy, row); Grid.SetColumn(prawy, 2); g.Children.Add(prawy); }
                row++;
            }
            txtName = S.Pole_();
            chkEnabled = S.Chk(Tr("Włączone"), Tr("Wyłączone zadanie nie bierze udziału w „Uruchom wszystkie” ani w automatyce"));
            Wiersz(Tr("Nazwa:"), txtName, chkEnabled);
            chkSubFolder = S.Chk(Tr("Twórz podfolder źródła w celu"), Tr("Tworzy w folderze docelowym podfolder o nazwie folderu źródłowego."));
            Wiersz(Tr("Podfolder:"), chkSubFolder);
            chkMirror = S.Chk(Tr("Kopia lustrzana (usuwa z celu elementy nieobecne w źródle)"), Tr("Cel staje się dokładną kopią źródła: usuwa elementy nieobecne w źródle i może nadpisać nowsze pliki w celu."));
            Wiersz(Tr("Tryb:"), chkMirror);
            cmbDelete = new Wybor(new[] { Tr("Archiwum _SyncArchive"), Tr("Kosz Windows"), Tr("Usuń trwale") }, 210) { ToolTip = Tr("Co się dzieje z plikami usuwanymi w celu – działa tylko przy kopii lustrzanej\n(bez lustra Echo Sync niczego w celu nie usuwa). Archiwum działa także na dyskach sieciowych; Kosz Windows może tam usuwać trwale.") };
            chkWersje = S.Chk(Tr("Zachowuj poprzednie wersje nadpisanych plików"), Tr("Zanim plik zostanie nadpisany, jego poprzednia wersja trafia do _SyncArchive.\nDzięki temu da się cofnąć skutki pomyłki (np. zły kierunek synchronizacji).\nDziała tylko przy usuwaniu do _SyncArchive. Kosztem jest miejsce na dysku."));
            chkWersje.Margin = new Thickness(14, 0, 0, 0);
            var uw = new WrapPanel(); uw.Children.Add(cmbDelete); uw.Children.Add(chkWersje);
            Wiersz(Tr("Usuwane pliki:"), uw);
            txtExcl = S.Pole_("", Tr("Pliki i foldery pomijane przy synchronizacji, oddzielone średnikiem.\nGwiazdka = dowolny ciąg znaków, np. *.tmp;cache\\*"));
            Wiersz(Tr("Wykluczenia:"), txtExcl, S.Txt(Tr("np. *.tmp;cache\\*"), 12, S.Szary));
            txtTylko = S.Pole_("", Tr("Synchronizowane są tylko pliki, których NAZWA zawiera którąś z fraz (wielkość liter bez znaczenia).\nKilka fraz oddziel średnikiem, np. faktura;2024. Puste pole = wszystkie pliki. Wykluczenia działają dalej."));
            Wiersz(Tr("Tylko pliki z:"), Podpowiedz(txtTylko, Tr("(puste = wszystkie pliki)")), S.Txt(Tr("np. faktura;2024"), 12, S.Szary));
            chkInterval = S.Chk(Tr("Co"), Tr("Synchronizacja co określoną liczbę minut"));
            numInterval = new TextBox { Width = 58, MinHeight = 28, Margin = new Thickness(6, 0, 6, 0), HorizontalContentAlignment = HorizontalAlignment.Right, ToolTip = Tr("Od 1 minuty do 7 dni (10080 minut)") };
            numInterval.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
            DataObject.AddPastingHandler(numInterval, (s, e) => { if (!(e.DataObject.GetData(typeof(string)) as string ?? "").All(char.IsDigit)) e.CancelCommand(); });
            chkWatch = S.Chk(Tr("Po zmianach w źródle, po ciszy"), Tr("Synchronizuje po wykryciu zmian, gdy przez wybrany czas nie nadejdzie kolejna zmiana."));
            chkWatch.Margin = new Thickness(18, 0, 6, 0);
            cmbWatchDelay = new Wybor(NAZWY_CISZY, 120) { ToolTip = Tr("Ile ciszy po ostatniej zmianie, zanim ruszy synchronizacja.\nW folderze, w którym ciągle coś się dzieje, synchronizacja i tak ruszy po trzykrotności tego czasu.") };
            var au = new WrapPanel(); au.Children.Add(chkInterval); au.Children.Add(numInterval); au.Children.Add(S.Txt(Tr("minut"), 13, S.Szary)); au.Children.Add(chkWatch); au.Children.Add(cmbWatchDelay);
            Wiersz(Tr("Automatycznie:"), au);
            sp.Children.Add(g);

            var dol = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            btnSave = S.Btn(Tr("💾 Zapisz"), () => SaveEditor(), null, true); btnSave.Margin = new Thickness(0, 0, 8, 0);
            btnDiscard = S.Btn(Tr("Odrzuć zmiany"), DiscardEditor); btnDiscard.Margin = new Thickness(0, 0, 12, 0);
            lblInfo = S.Txt("", 12, S.Szary);
            linkStalaDecyzja = new TextBlock { Foreground = S.Uwaga, FontSize = 12, TextDecorations = TextDecorations.Underline, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Visibility = Visibility.Collapsed, ToolTip = Tr("Kliknij, aby program znowu pytał, gdy coś zniknie po drugiej stronie") };
            linkStalaDecyzja.MouseLeftButtonUp += delegate { WycofajStalaDecyzje(); };
            dol.Children.Add(btnSave); dol.Children.Add(btnDiscard); dol.Children.Add(lblInfo); dol.Children.Add(linkStalaDecyzja);
            sp.Children.Add(dol);

            // zmiany w edytorze -> model (do zadania trafiają dopiero po „Zapisz”)
            foreach (var tb in new[] { txtName, txtExcl, txtTylko, numInterval }) tb.TextChanged += delegate { EditorChanged(); };
            foreach (var c in new[] { chkEnabled, chkSubFolder, chkMirror, chkWersje, chkInterval, chkWatch }) c.Click += delegate { EditorChanged(); };
            cmbDelete.Zmiana += EditorChanged; cmbWatchDelay.Zmiana += EditorChanged;
            return sp;
        }

        // ---------- logo w nagłówku i przy zegarze (klatki z Logo.Draw: strzałki obrócone o fazę)
        static readonly Dictionary<int, BitmapSource> klatkiLogo = new Dictionary<int, BitmapSource>();
        static BitmapSource LogoKlatka(int i, bool praca)
        {
            int k = praca ? i : -1;
            if (klatkiLogo.TryGetValue(k, out var b)) return b;
            using (var bmp = Logo.Draw(92, praca ? i * 15f : 0f, praca))
            {
                var h = bmp.GetHbitmap();
                try { b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); }
                finally { Program.DeleteObject(h); }
            }
            return klatkiLogo[k] = b;
        }
        readonly DispatcherTimer logoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        int logoFaza;
        void StartHeaderAnim()
        {
            if (logoTimer.Tag == null) { logoTimer.Tag = 1; logoTimer.Tick += delegate { if (!IsVisible || WindowState == WindowState.Minimized) return; logoFaza = (logoFaza + 1) % 24; logo.Source = LogoKlatka(logoFaza, true); }; }
            logoTimer.Start();
        }
        void StopHeaderAnim() { logoTimer.Stop(); logoFaza = 0; logo.Source = LogoKlatka(0, false); }

        void OdswiezNaglowek()
        {
            int wl = cfg.Tasks.Count(x => x.AutoOn && x.Enabled && !x.Unsaved), wsz = cfg.Tasks.Count(x => !x.Unsaved);
            tAuto.Inlines.Clear();
            tAuto.Inlines.Add(new System.Windows.Documents.Run(Tr("Automatyka: ")) { Foreground = S.Szary });
            if (wsz == 0) { tAuto.Inlines.Add(new System.Windows.Documents.Run(Tr("brak zadań")) { Foreground = S.Szary, FontWeight = FontWeights.Bold, FontSize = 15 }); return; }   // nie „wstrzymana”, gdy nie ma czego wstrzymywać
            tAuto.Inlines.Add(new System.Windows.Documents.Run(wl > 0 ? Tr("włączona") : Tr("wstrzymana")) { Foreground = wl > 0 ? S.Ok : S.Uwaga, FontWeight = FontWeights.Bold, FontSize = 15 });
            if (wl > 0) tAuto.Inlines.Add(new System.Windows.Documents.Run(" w " + wl + " z " + wsz + Tr(" zadań")) { Foreground = S.Szary });
        }

        // ================================================================== lista zadań

        sealed class WierszZadania { public ListBoxItem It; public Ellipse Kropka; public TextBlock Nazwa, Znaczek; public Border Tlo; }
        readonly Dictionary<SyncTask, WierszZadania> wiersze = new Dictionary<SyncTask, WierszZadania>();
        int taskSearchIndex = -1; bool taskSearchDirty = true;

        SyncTask Current => (lstTasks.SelectedItem as ListBoxItem)?.Tag as SyncTask;

        WierszZadania Wiersz(SyncTask t)
        {
            if (wiersze.TryGetValue(t, out var w)) return w;
            w = new WierszZadania { Kropka = new Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }, Nazwa = S.Txt(""), Znaczek = S.Txt("", 11.5, S.Szary) };
            w.Znaczek.Margin = new Thickness(6, 0, 0, 0);
            var dp = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(w.Kropka, Dock.Left); DockPanel.SetDock(w.Znaczek, Dock.Right);
            dp.Children.Add(w.Kropka); dp.Children.Add(w.Znaczek); dp.Children.Add(w.Nazwa);
            w.Tlo = new Border { Child = dp, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Colors.Transparent), Margin = new Thickness(-4, -2, -4, -2), Padding = new Thickness(4, 2, 4, 2) };
            w.It = new ListBoxItem { Content = w.Tlo, Tag = t };
            return wiersze[t] = w;
        }

        void OdswiezWiersz(SyncTask t)
        {
            var w = Wiersz(t);
            w.Kropka.Fill = StatusDotColor(t);
            w.Nazwa.Text = (t.Unsaved ? "✱ " : "") + (t.Enabled ? "" : Tr("[wył.] ")) + (t.AutoOn ? "" : Tr("[ręcznie] ")) + t.Name + (t.CzekaDecyzji > 0 ? "  ❗" + t.CzekaDecyzji : "");
            w.Nazwa.Foreground = t.Enabled ? S.Tekst : S.Szary;
            w.Znaczek.Text = (t.IntervalMinutes > 0 ? "⏱" + (t.IntervalMinutes >= 60 && t.IntervalMinutes % 60 == 0 ? t.IntervalMinutes / 60 + "h" : t.IntervalMinutes + "m") : "") +
                             (t.WatchChanges ? (t.IntervalMinutes > 0 ? " " : "") + "⚡" + (t.WatchDelaySeconds >= 60 ? (t.WatchDelaySeconds / 60) + "m" : t.WatchDelaySeconds + "s") : "") +
                             (!t.Unsaved && !t.AutoArmed && (t.IntervalMinutes > 0 || t.WatchChanges) ? " ⏸" : "");
            w.It.ToolTip = !t.Unsaved && !t.AutoArmed && (t.IntervalMinutes > 0 || t.WatchChanges) ? Tr("⏸ Automatyka czeka – kliknij „Synchronizuj”, aby ją uruchomić") : t.LastSyncResult?.Length > 0 ? Tr("Ostatni wynik: ") + WynikTr(t.LastSyncResult) : null;
        }

        void OdswiezListeZadan() { foreach (var t in cfg.Tasks) OdswiezWiersz(t); OdswiezNaglowek(); }

        Brush StatusDotColor(SyncTask t)
        {
            if (running.Contains(t)) return S.Nieb;
            if (t.CzekaDecyzji > 0) return S.Uwaga;
            if (t.Unsaved || !t.Enabled) return S.Szary;
            if (!string.IsNullOrEmpty(t.LastSyncResult) && (t.LastSyncResult.StartsWith("BŁĄD") || t.LastSyncResult.IndexOf("błędów", StringComparison.Ordinal) >= 0)) return S.Zle;
            if (t.LastSuccessAt == DateTime.MinValue) return S.Szary;
            return S.Ok;
        }

        // chwilowe podświetlenie wiersza po synchronizacji w tle
        void OznaczMigniecie(SyncTask t)
        {
            var w = Wiersz(t);
            var br = new SolidColorBrush(Color.FromArgb(0xCC, 0x2D, 0xD4, 0xBF)); w.Tlo.Background = br;
            br.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(0, 0x2D, 0xD4, 0xBF), TimeSpan.FromMilliseconds(1400)));
        }

        void RefreshTaskList(int select)
        {
            // filtr z pola szukania: lista pokazuje tylko pasujące zadania, puste pole = wszystkie; zaznaczenie po obiekcie, nie po indeksie
            string filtr = txtSearchTasks.Text.Trim();
            var chciane = cfg.Tasks.Count > 0 ? cfg.Tasks[Math.Max(0, Math.Min(select, cfg.Tasks.Count - 1))] : null;
            foreach (var k in wiersze.Keys.Where(k => !cfg.Tasks.Contains(k)).ToList()) wiersze.Remove(k);
            loading = true;
            lstTasks.Items.Clear();
            foreach (var t in cfg.Tasks)
                if (filtr.Length == 0 || t.Name.IndexOf(filtr, StringComparison.OrdinalIgnoreCase) >= 0) { OdswiezWiersz(t); lstTasks.Items.Add(Wiersz(t).It); }
            loading = false;
            OdswiezNaglowek();
            pustaLista.Visibility = cfg.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (chciane != null && lstTasks.Items.Contains(Wiersz(chciane).It)) lstTasks.SelectedItem = Wiersz(chciane).It;
            else if (lstTasks.Items.Count > 0) lstTasks.SelectedIndex = 0;
            else if (cfg.Tasks.Count == 0) LoadEditor();   // filtr schował wszystko - edytor (i niezapisane zmiany) zostaje
            if (lstTasks.SelectedItem != null) lstTasks.ScrollIntoView(lstTasks.SelectedItem);
        }

        void Zaznacz(SyncTask t)
        {
            if (t == null) return;
            loading = true;
            if (!lstTasks.Items.Contains(Wiersz(t).It)) { loading = false; RefreshTaskList(Math.Max(0, cfg.Tasks.IndexOf(t))); return; }
            lstTasks.SelectedItem = Wiersz(t).It; loading = false;
        }

        void FindNextTask()
        {
            string term = txtSearchTasks.Text.Trim();
            if (term.Length == 0) return;
            if (taskSearchDirty) { taskSearchIndex = -1; taskSearchDirty = false; }
            int count = lstTasks.Items.Count;
            for (int step = 1; step <= count; step++)
            {
                int idx = (taskSearchIndex + step) % count;
                if ((lstTasks.Items[idx] as ListBoxItem)?.Tag is SyncTask task && task.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                { taskSearchIndex = idx; lstTasks.SelectedIndex = idx; lstTasks.ScrollIntoView(lstTasks.Items[idx]); return; }
            }
        }

        void TaskSelectionChanged()
        {
            if (loading) return;
            var target = Current;
            if (target != null && target == editing) return;   // to samo zadanie (np. odświeżenie listy przy szukaniu) - bez przeładowania edytora, zmiany zostają
            if (editing != null && target != editing && dirty)
            {
                bool wasUnsaved = editing.Unsaved;
                if (!ConfirmLeave()) { Zaznacz(editing); return; }
                if (wasUnsaved && !cfg.Tasks.Contains(editing)) { editing = null; RefreshTaskList(Math.Max(0, cfg.Tasks.IndexOf(target))); return; }
            }
            LoadEditor();
        }

        // true = można przejść dalej (zapisano lub odrzucono)
        bool ConfirmLeave()
        {
            if (!dirty || editing == null) return true;
            int r = Dlg.Pytaj(this, Tr("Zadanie „") + (txtName.Text.Length > 0 ? txtName.Text : editing.Name) + Tr("” ma niezapisane zmiany.\n\nZapisać je?"), Tr("Niezapisane zmiany"), new[] { Tr("💾 Zapisz"), Tr("Nie zapisuj"), Tr("Anuluj") }, 0, 2);
            if (r == 2) return false;
            if (r == 0) return SaveEditor();
            if (editing.Unsaved) cfg.Tasks.Remove(editing);
            dirty = false;
            return true;
        }

        // ================================================================== edytor zadania

        bool SaveEditor()
        {
            var t = editing;
            if (t == null) return true;
            if (txtName.Text.Trim().Length == 0) { Dlg.Info(this, Tr("Podaj nazwę zadania.")); txtName.Focus(); return false; }
            if (txtLeft.Text.Trim().Length == 0 || txtRight.Text.Trim().Length == 0) { Dlg.Info(this, Tr("Podaj oba foldery (lewy i prawy).")); return false; }
            if (cfg.Tasks.Any(x => x != t && x.Name.Equals(txtName.Text.Trim(), StringComparison.OrdinalIgnoreCase))) { Dlg.Info(this, Tr("Zadanie o tej nazwie już istnieje.")); return false; }
            int minut = Interwal();
            if (chkInterval.IsChecked == true && minut <= 0) { Dlg.Info(this, Tr("Podaj, co ile minut synchronizować (od 1 do 10080).")); numInterval.Focus(); return false; }
            // zmiana tego, CO i GDZIE jest synchronizowane → automatyka czeka na ręczną synchronizację
            var newDir = (SyncDirection)kier;
            if (t.Unsaved || t.Left != txtLeft.Text.Trim() || t.Right != txtRight.Text.Trim() || t.Direction != newDir ||
                t.Mirror != (chkMirror.IsChecked == true) || t.SubFolder != (chkSubFolder.IsChecked == true) || t.Excludes != txtExcl.Text ||
                (t.TylkoZawierajace ?? "") != txtTylko.Text.Trim() || (t.Cele ?? "") != CeleZapis())
            {
                t.AutoArmed = false;
                // Migawka opisuje stan POPRZEDNIEJ pary folderów - po zmianie byłaby nieprawdą i kazałaby kasować rzeczy bez powodu.
                foreach (var c in t.PoCelach()) Migawki.Skasuj(c.KluczStanu);
            }
            if (t.Name != txtName.Text.Trim()) foreach (var c in t.PoCelach()) Migawki.Skasuj(c.KluczStanu);   // migawki leżą pod starą nazwą
            t.Name = txtName.Text.Trim();
            t.Left = txtLeft.Text.Trim();
            t.Right = txtRight.Text.Trim();
            t.Excludes = txtExcl.Text;
            t.TylkoZawierajace = txtTylko.Text.Trim();
            t.Cele = CeleZapis();
            t.Direction = newDir;
            t.DeleteMode = (DeleteMode)Math.Max(0, cmbDelete.Indeks);
            t.Mirror = chkMirror.IsChecked == true;
            t.Enabled = chkEnabled.IsChecked == true;
            t.IntervalMinutes = chkInterval.IsChecked == true ? minut : 0;
            t.WatchChanges = chkWatch.IsChecked == true;
            t.ZachowajPoprzednieWersje = chkWersje.IsChecked == true;
            t.WatchDelaySeconds = CZASY_CISZY[Math.Max(0, Math.Min(CZASY_CISZY.Length - 1, cmbWatchDelay.Indeks))];
            t.SubFolder = chkSubFolder.IsChecked == true;
            if (t.CreatedAt == DateTime.MinValue) t.CreatedAt = DateTime.Now;
            bool wasNew = t.Unsaved;
            t.Unsaved = false;
            dirty = false;

            var rt = Rt(t);
            rt.NextRun = DateTime.MinValue;
            rt.WatchKey = "?force";          // wymuś ponowne podłączenie obserwatora
            watchersDirty = true;
            lastEdit = DateTime.MinValue;
            SaveConfig();
            OdswiezWiersz(t);
            Zaznacz(t);
            UpdateEditorState();
            AppendLog((wasNew ? Tr("Dodano zadanie \"") : Tr("Zapisano zadanie \"")) + t.Name + "\"" + (t.Enabled && (t.IntervalMinutes > 0 || t.WatchChanges) ? Tr(" – automatyka aktywna") : ""));
            SetStatus(Tr("Zapisano zadanie \"") + t.Name + "\".");
            return true;
        }

        int Interwal() => int.TryParse(numInterval.Text.Trim(), out int m) && m >= 1 ? Math.Min(10080, m) : 0;

        void DiscardEditor()
        {
            if (editing == null) return;
            if (editing.Unsaved)
            {
                int i = cfg.Tasks.IndexOf(editing);
                cfg.Tasks.Remove(editing);
                dirty = false; editing = null;
                RefreshTaskList(Math.Max(0, i - 1));
            }
            else { dirty = false; LoadEditor(); }
        }

        void UpdateEditorState()
        {
            btnSave.IsEnabled = dirty;
            btnDiscard.IsEnabled = dirty;
            tUstawienia.Text = editing == null ? Tr("Ustawienia zadania – dodaj zadanie przyciskiem „Nowe”")
                : Tr("Ustawienia zadania") + (editing.Unsaved ? Tr(" – NOWE (kliknij Zapisz, aby aktywować)") : dirty ? Tr(" – niezapisane zmiany") : "");
            tUstawienia.Foreground = dirty ? S.Uwaga : S.Szary;
            UpdateInfo();
        }

        void UpdateInfo()
        {
            var t = editing;
            if (t == null) { lblInfo.Text = ""; lblStatusBar.Text = Tr("Zaznacz zadanie na liście albo dodaj nowe"); return; }
            string s = Tr("Utworzono: ") + (t.CreatedAt == DateTime.MinValue ? (t.Unsaved ? "(niezapisane)" : "—") : t.CreatedAt.ToString("dd.MM.yyyy HH:mm"));
            if (!string.IsNullOrEmpty(t.LastSyncResult)) s += Tr("   ·   Wynik: ") + WynikTr(t.LastSyncResult);
            lblStatusBar.Text = Tr("Ostatnia pomyślna synchronizacja: ") + (t.LastSuccessAt != DateTime.MinValue ? Kiedy(t.LastSuccessAt)
                                    : t.LastSyncAt != DateTime.MinValue && (t.LastSyncResult ?? "").StartsWith("OK") ? Kiedy(t.LastSyncAt) : Tr("nigdy")) +
                                Tr("   ·   Ostatnia próba: ") + (t.LastSyncAt == DateTime.MinValue ? Tr("nigdy") : Kiedy(t.LastSyncAt));
            if (!t.Unsaved && !t.AutoArmed && (t.IntervalMinutes > 0 || t.WatchChanges))
                s += Tr("   ·   ⏸ Automatyka czeka – kliknij „Synchronizuj”, aby ją uruchomić");
            else if (!t.Unsaved && t.Enabled && t.AutoOn && t.IntervalMinutes > 0 && runtimes.TryGetValue(t, out var rt) && rt.NextRun != DateTime.MinValue)
                s += Tr("   ·   Następna: ") + rt.NextRun.ToString("HH:mm");
            lblInfo.Text = s;
        }

        static string Kiedy(DateTime d) => d.Date == DateTime.Today ? Tr("dziś ") + d.ToString("HH:mm") : d.Date == DateTime.Today.AddDays(-1) ? Tr("wczoraj ") + d.ToString("HH:mm") : d.ToString("dd.MM.yyyy HH:mm");

        void LoadEditor()
        {
            if (loading) return;
            var t = Current;
            editing = t; dirty = false; loading = true;
            kartaFoldery.IsEnabled = kartaUstawienia.IsEnabled = t != null && (!busy || backgroundBusy);
            chkAutomation.IsEnabled = t != null;
            btnPreview.IsEnabled = btnSync.IsEnabled = t != null && !busy;
            btnDuplikuj.IsEnabled = btnUsunZadanie.IsEnabled = btnTaskUp.IsEnabled = btnTaskDown.IsEnabled = t != null;
            if (t != null)
            {
                txtName.Text = t.Name; txtLeft.Text = t.Left; txtRight.Text = t.Right; txtExcl.Text = t.Excludes; txtTylko.Text = t.TylkoZawierajace ?? "";
                cele = SyncTask.Lista(t.Cele);
                kier = (int)t.Direction;
                cmbDelete.Indeks = (int)t.DeleteMode;
                chkMirror.IsChecked = t.Mirror; chkEnabled.IsChecked = t.Enabled; chkAutomation.IsChecked = t.AutoOn;
                chkInterval.IsChecked = t.IntervalMinutes > 0;
                numInterval.Text = (t.IntervalMinutes > 0 ? Math.Min(10080, t.IntervalMinutes) : 15).ToString();
                chkWatch.IsChecked = t.WatchChanges; chkWersje.IsChecked = t.ZachowajPoprzednieWersje;
                int ci = Array.IndexOf(CZASY_CISZY, CiszaSekund(t)); cmbWatchDelay.Indeks = ci >= 0 ? ci : 0;
                chkSubFolder.IsChecked = t.SubFolder;
            }
            else
            {
                txtName.Text = txtLeft.Text = txtRight.Text = txtExcl.Text = txtTylko.Text = ""; numInterval.Text = "15";
                cele = new List<string>(); kier = 0; cmbDelete.Indeks = 0; cmbWatchDelay.Indeks = 0;
                foreach (var c in new[] { chkMirror, chkEnabled, chkAutomation, chkInterval, chkWatch, chkWersje, chkSubFolder }) c.IsChecked = false;
            }
            UkladCeli();   // lista celów i tytuły folderów (woła UpdateModeControls)
            OdswiezLinkStalejDecyzji();
            loading = false;
            UpdateEditorState();
            if (!busy) ShowHistory(t);
        }

        // link „Stała decyzja: …” obok Zapisz - widoczny tylko, gdy zadanie ma zapamiętaną decyzję o znikniętych; kliknięcie ją wycofuje
        void OdswiezLinkStalejDecyzji()
        {
            var t = editing;
            bool jest = t != null && t.StalaDecyzjaZnikniete.Length > 0;
            linkStalaDecyzja.Visibility = jest ? Visibility.Visible : Visibility.Collapsed;
            if (jest) linkStalaDecyzja.Text = Tr("Stała decyzja: ") + (t.StalaDecyzjaZnikniete == "przywroc" ? Tr("PRZYWRACAJ zniknięte") : Tr("USUWAJ także po drugiej stronie")) + Tr("  (kliknij, aby wycofać)");
        }

        void WycofajStalaDecyzje()
        {
            var z = editing;
            if (z == null || z.StalaDecyzjaZnikniete.Length == 0) return;
            if (Dlg.Pytaj(this, Tr("Wycofać stałą decyzję dla zadania „") + z.Name + Tr("”?\n\nProgram znowu będzie pytał, gdy coś zniknie po drugiej stronie."), "Velivo Echo Sync", new[] { Tr("Wycofaj"), Tr("Anuluj") }, 1, 1) != 0) return;
            z.StalaDecyzjaZnikniete = "";
            SaveConfig();
            OdswiezLinkStalejDecyzji();
            AppendLog(Tr("Zadanie \"") + z.Name + Tr("\": wycofano stałą decyzję – program znowu będzie pytał."));
        }

        void KierunekZmieniony() { if (loading) return; UkladCeli(); EditorChanged(); }

        void UpdateModeControls()
        {
            bool twoWay = kier == (int)SyncDirection.TwoWay;
            chkMirror.IsEnabled = !twoWay;
            cmbDelete.IsEnabled = !twoWay && chkMirror.IsChecked == true;
            chkMirror.Foreground = chkMirror.IsChecked == true && !twoWay ? S.Zle : S.Tekst;
            numInterval.IsEnabled = chkInterval.IsChecked == true;
            cmbWatchDelay.IsEnabled = chkWatch.IsChecked == true;
            arrow.Mode = kier;
            lblDirMode.Text = NAZWY_KIERUNKU[kier] + " ▾";
            // LEWY to źródło, PRAWY to cel - przy „Prawy → Lewy” role się odwracają („Zamień miejscami” nie zmienia kierunku)
            int n = cele.Count + 1;
            string Cel(string strona) => n > 1 && !twoWay ? " – " + n + (n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 10 || n % 100 >= 20) ? " foldery" : Tr(" folderów")) : Tr(" – folder ") + strona;
            lblLewyTytul.Text = kier == 0 ? Tr("ŹRÓDŁO") : kier == 1 ? (n > 1 ? Tr("CELE") : Tr("CEL")) : Tr("Folder LEWY");
            lblLewyOpis.Text = kier == 0 ? Tr(" – folder lewy") : kier == 1 ? Cel("lewy") : "";
            lblPrawyTytul.Text = kier == 0 ? (n > 1 ? Tr("CELE") : Tr("CEL")) : kier == 1 ? Tr("ŹRÓDŁO") : Tr("Folder PRAWY");
            lblPrawyOpis.Text = kier == 0 ? Cel("prawy") : kier == 1 ? Tr(" – folder prawy") : "";
            UpdateTargetLabel();
        }

        void UpdateTargetLabel()
        {
            var tmp = new SyncTask { Left = txtLeft.Text, Right = txtRight.Text, SubFolder = chkSubFolder.IsChecked == true, Direction = (SyncDirection)kier }.Resolved();
            string target = tmp.Direction == SyncDirection.RightToLeft ? tmp.Left : tmp.Right;
            lblTarget.Text = target.Trim().Length > 0 && chkSubFolder.IsChecked == true ? Tr("Pliki trafią do:  ") + target : "";
            lblTarget.ToolTip = lblTarget.Text.Length > 0 ? lblTarget.Text : null;
        }

        void EditorChanged()
        {
            if (loading) return;
            UpdateModeControls();
            if (editing == null) return;
            dirty = true;   // zmiany trafiają do zadania dopiero po kliknięciu „Zapisz”
            UpdateEditorState();
        }

        void SaveConfig()
        {
            watchersDirty = true;
            OdswiezNaglowek();   // „Automatyka: włączona w X z Y zadań”
            try { cfg.Save(); }
            catch (Exception ex) { SetStatus(Tr("Nie można zapisać konfiguracji: ") + ex.Message); }
        }

        void AddTask(SyncTask t)
        {
            if (!ConfirmLeave()) return;
            txtSearchTasks.Text = "";   // nowe zadanie ma być widać mimo filtra
            t.Unsaved = true;
            cfg.Tasks.Add(t);
            dirty = false; editing = null;
            RefreshTaskList(cfg.Tasks.Count - 1);
            dirty = true;                 // nowe zadanie czeka na „Zapisz”
            UpdateEditorState();
            txtName.Focus(); txtName.SelectAll();
        }

        // 🎯 cele (makieta B): pod folderem docelowym główny cel (★ w podpowiedzi pola) i każdy dodatkowy w osobnym wierszu z ✕, na końcu „➕ Dodaj cel…”;
        // przy dwukierunkowej - tylko jeden cel (dodatkowe nie mają tam sensu)
        List<string> cele = new List<string>();

        void UkladCeli()
        {
            bool jeden = kier == (int)SyncDirection.TwoWay;
            var gdzie = kier == (int)SyncDirection.RightToLeft ? celeLewe : celePrawe;
            foreach (var p in new[] { celeLewe, celePrawe }) p.Children.Clear();
            if (!jeden)
            {
                for (int i = 0; i < cele.Count; i++) gdzie.Children.Add(WierszCelu(i));
                gdzie.Children.Add(btnDodajCel);
            }
            gdzie.Children.Add(lblTarget);
            var glowny = kier == (int)SyncDirection.RightToLeft ? txtLeft : txtRight; var zrodlo = glowny == txtLeft ? txtRight : txtLeft;
            glowny.BorderBrush = !jeden && cele.Count > 0 ? S.AkcentJasny : S.Linia;
            gwiazdaL.Visibility = glowny == txtLeft && !jeden && cele.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            gwiazdaP.Visibility = glowny == txtRight && !jeden && cele.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            glowny.ToolTip = !jeden && cele.Count > 0 ? Tr("★ Główny cel – tu trafiają pliki jako pierwsze; dodatkowe cele niżej dostają to samo") : Tr("Folder docelowy – lokalny albo sieciowy (\\\\serwer\\udział)");
            zrodlo.BorderBrush = S.Linia; zrodlo.ToolTip = jeden ? Tr("Folder – lokalny albo sieciowy (\\\\serwer\\udział)") : Tr("Folder źródłowy – lokalny albo sieciowy (\\\\serwer\\udział)");
            UpdateModeControls();
        }

        string CeleZapis() => string.Join(";", cele.Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));

        UIElement WierszCelu(int i)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var x = S.Btn("✕", null, Tr("Usuń ten cel z zadania (pliki w folderze zostają)")); x.Padding = new Thickness(8, 2, 8, 2); x.Margin = new Thickness(6, 0, 0, 0);
            x.Click += delegate { if (i < cele.Count) { cele.RemoveAt(i); Dispatcher.BeginInvoke(new Action(() => { UkladCeli(); EditorChanged(); })); } };
            var spr = S.Btn(Tr("Sprawdź"), null, Tr("Sprawdza, czy folder jest dostępny i czy wolno w nim zapisywać")); spr.Padding = new Thickness(8, 2, 8, 2); spr.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(x, Dock.Right); DockPanel.SetDock(spr, Dock.Right); dp.Children.Add(x); dp.Children.Add(spr);
            var tb = S.Pole_(cele[i], Tr("Dodatkowy cel – dostaje to samo co główny cel, z tymi samymi ustawieniami (lustro, podfolder, wykluczenia, archiwum)"));
            spr.Click += delegate { TestPath(tb.Text); };
            tb.TextChanged += delegate { if (i < cele.Count) { cele[i] = tb.Text.Trim(); EditorChanged(); } };
            dp.Children.Add(tb);
            return dp;
        }

        void DodajCel()
        {
            string p = WybierzFolder(Tr("Dodatkowy folder docelowy – dostaje to samo co główny cel"), null);
            if (p == null || cele.Any(x => x.Equals(p, StringComparison.OrdinalIgnoreCase))) return;
            cele.Add(p); UkladCeli(); EditorChanged();
        }

        void DuplicateTask()
        {
            var c = editing;
            if (c == null || c.Unsaved) return;
            AddTask(new SyncTask
            {
                Name = c.Name + Tr(" (kopia)"), Left = c.Left, Right = c.Right, Direction = c.Direction,
                Mirror = c.Mirror, DeleteMode = c.DeleteMode, Excludes = c.Excludes, TylkoZawierajace = c.TylkoZawierajace, Cele = c.Cele, Enabled = c.Enabled,
                IntervalMinutes = c.IntervalMinutes, WatchChanges = c.WatchChanges, WatchDelaySeconds = c.WatchDelaySeconds, SubFolder = c.SubFolder,
                ZachowajPoprzednieWersje = c.ZachowajPoprzednieWersje, ArchiwumDni = c.ArchiwumDni
            });
        }

        void MoveTask(int delta)
        {
            var cur = Current; if (cur == null) return;
            int i = cfg.Tasks.IndexOf(cur), j = i + delta;
            if (i < 0 || j < 0 || j >= cfg.Tasks.Count) return;
            if (!ConfirmLeave()) return;
            if (!cfg.Tasks.Contains(cur)) { editing = null; RefreshTaskList(i); return; }
            cfg.Tasks.RemoveAt(i); cfg.Tasks.Insert(j, cur);
            SaveConfig();
            RefreshTaskList(j);
        }

        sealed class Uchwyt : System.Windows.Forms.IWin32Window { public IntPtr Handle { get; set; } }

        string WybierzFolder(string opis, string start)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = opis, ShowNewFolderButton = true })
            {
                try { if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) dlg.SelectedPath = start; } catch (Exception) { }
                return dlg.ShowDialog(new Uchwyt { Handle = new System.Windows.Interop.WindowInteropHelper(this).Handle }) == System.Windows.Forms.DialogResult.OK ? dlg.SelectedPath : null;
            }
        }

        void Browse(TextBox target)
        {
            var p = WybierzFolder(Tr("Wybierz folder (dyski sieciowe: rozwiń „Sieć” lub wpisz ścieżkę \\\\serwer\\udział ręcznie)"), target.Text);
            if (p != null) target.Text = p;
        }

        void TestPath(string path)
        {
            SetStatus(Tr("Sprawdzanie dostępu do: ") + path + " ...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg;
                try
                {
                    string p = Engine.Norm(path);
                    if (p.Length == 0) msg = Tr("Nie podano ścieżki.");
                    else if (!Directory.Exists(p)) msg = Tr("❌ Folder niedostępny lub nie istnieje: ") + p;
                    else
                    {
                        int n = new DirectoryInfo(p).GetFileSystemInfos().Length;
                        string probe = System.IO.Path.Combine(p, ".synctest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                        string write;
                        try { File.WriteAllText(probe, "test"); File.Delete(probe); write = Tr("zapis OK"); }
                        catch (Exception ex) { write = Tr("BRAK prawa zapisu (") + ex.Message + ")"; }
                        msg = Tr("✔ Folder dostępny: ") + p + " – " + n + Tr(" elementów, ") + write;
                    }
                }
                catch (Exception ex) { msg = "❌ " + ex.Message; }
                Ui(() => SetStatus(msg));
            });
        }

        void SetStatus(string s) { pendingStatus = null; lblStatus.Text = s; lblStatus.ToolTip = s.Length > 80 ? s : null; }

        void Ui(Action a) { try { Dispatcher.BeginInvoke(a); } catch (Exception) { } }
    }
}
