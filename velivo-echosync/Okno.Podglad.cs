// Velivo Echo Sync – podgląd zmian (drzewo folderów i plików w tabeli), historia ostatniego przebiegu, dziennik.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Serialization;

namespace MojSync
{
    public partial class Okno
    {
        // wiersz tabeli „Podgląd zmian”
        public sealed class WierszAkcji
        {
            public ActionNode Node { get; set; }
            public string Akcja { get; set; }
            public string Nazwa { get; set; }
            public string Rozmiar { get; set; }
            public string Zrodlo { get; set; }
            public string Cel { get; set; }
            public string Powod { get; set; }
            public Brush Kolor { get; set; }
            public FontWeight Waga { get; set; }
        }

        ListView lvActions; TextBox txtSearchTree; TextBlock lblSearchInfo, lblSummary, lblSelection; CheckBox chkShowSame; Button btnDeleteFiles; Border pasekSummary;
        readonly DispatcherTimer selTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };

        Grid Podglad()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var nar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            btnDeleteFiles = S.Btn(Tr("🗑 Usuń wybrane pliki"), DeleteSelectedFiles, Tr("Usuwa pliki zaznaczone na liście (Ctrl/Shift + klik = wiele, Delete = usuń).\nDziała zgodnie z ustawieniem „Usuwane pliki” zadania.")); btnDeleteFiles.IsEnabled = false;
            DockPanel.SetDock(btnDeleteFiles, Dock.Right); nar.Children.Add(btnDeleteFiles);
            lblSelection = S.Txt("", 12, S.Szary); lblSelection.Margin = new Thickness(10, 0, 10, 0); DockPanel.SetDock(lblSelection, Dock.Right); nar.Children.Add(lblSelection);
            txtSearchTree = S.Pole_("", Tr("Szukaj pliku lub folderu po nazwie. Lista zawęża się z każdą literą,\nEnter = następne dopasowanie (rozwija foldery po drodze).")); txtSearchTree.Width = 220;
            var szuk = Podpowiedz(txtSearchTree, Tr("🔍 Szukaj pliku lub folderu…")); DockPanel.SetDock(szuk, Dock.Left); nar.Children.Add(szuk);
            var bZnajdz = S.Btn(Tr("Znajdź"), FindNextInTree, Tr("Następne dopasowanie")); bZnajdz.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(bZnajdz, Dock.Left); nar.Children.Add(bZnajdz);
            lblSearchInfo = S.Txt("", 12, S.Szary); lblSearchInfo.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(lblSearchInfo, Dock.Left); nar.Children.Add(lblSearchInfo);
            chkShowSame = S.Chk(Tr("Pokaż pliki bez zmian"), Tr("Pokazuje także pliki, które są już takie same po obu stronach")); chkShowSame.IsChecked = true; chkShowSame.Margin = new Thickness(14, 0, 0, 0);
            chkShowSame.Click += delegate { RerenderActions(); };
            DockPanel.SetDock(chkShowSame, Dock.Left); nar.Children.Add(chkShowSame);
            var bRoz = S.Btn(Tr("▼ Rozwiń"), ExpandAllFolders, Tr("Rozwiń wszystkie foldery")); bRoz.Margin = new Thickness(14, 0, 0, 0); bRoz.Padding = new Thickness(9, 4, 9, 4);
            var bZwi = S.Btn(Tr("▶ Zwiń"), CollapseAllFolders, Tr("Zwiń wszystkie foldery")); bZwi.Margin = new Thickness(6, 0, 0, 0); bZwi.Padding = new Thickness(9, 4, 9, 4);
            DockPanel.SetDock(bRoz, Dock.Left); DockPanel.SetDock(bZwi, Dock.Left); nar.Children.Add(bRoz); nar.Children.Add(bZwi);
            nar.Children.Add(new FrameworkElement());
            g.Children.Add(nar);

            lblSummary = S.Txt("", 12.5, S.Tekst, false, true);
            pasekSummary = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 0, 6), Child = lblSummary };
            Grid.SetRow(pasekSummary, 1); g.Children.Add(pasekSummary);

            lvActions = S.Tabela(); lvActions.SelectionMode = SelectionMode.Extended;
            VirtualizingPanel.SetIsVirtualizing(lvActions, true); VirtualizingPanel.SetVirtualizationMode(lvActions, VirtualizationMode.Recycling);
            var gv = new GridView();
            foreach (var k in new[] { S.Kolumna(Tr("Akcja"), "Akcja", 150), S.Kolumna(Tr("Ścieżka"), "Nazwa", 420), S.Kolumna(Tr("Rozmiar"), "Rozmiar", 90, true), S.Kolumna(Tr("Data w źródle"), "Zrodlo", 140), S.Kolumna(Tr("Data w celu"), "Cel", 140), S.Kolumna(Tr("Powód"), "Powod", 300) }) gv.Columns.Add(k);
            lvActions.View = gv;
            lvActions.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => { if (e.OriginalSource is GridViewColumnHeader h && h.Column != null) SortActions(gv.Columns.IndexOf(h.Column)); }));
            lvActions.ToolTip = Tr("Kliknij dwukrotnie folder, aby go zwinąć/rozwinąć, plik – aby pokazać go w Eksploratorze.\nMożna zaznaczyć cały folder i usunąć jego zawartość z dysku.");
            ToolTipService.SetInitialShowDelay(lvActions, 1500);
            lvActions.MouseDoubleClick += (s, e) =>
            {
                if (!((e.OriginalSource as DependencyObject) is DependencyObject d) || ItemsControl.ContainerFromElement(lvActions, d) == null) return;
                var node = (lvActions.SelectedItem as WierszAkcji)?.Node;
                if (node != null && node.IsFolder) ToggleFolder(node); else OpenSelectedInExplorer();
            };
            selTimer.Tick += delegate { selTimer.Stop(); UpdateSelectionInfo(); };
            lvActions.SelectionChanged += delegate { selTimer.Stop(); selTimer.Start(); };
            lvActions.KeyDown += (s, e) => { if (e.Key == Key.Delete && btnDeleteFiles.IsEnabled) { e.Handled = true; DeleteSelectedFiles(); } };
            var cm = new ContextMenu();
            foreach (var (t, a) in new (string, Action)[] { (Tr("📂 Pokaż w Eksploratorze"), OpenSelectedInExplorer), (Tr("▼ Rozwiń wszystkie foldery"), ExpandAllFolders), (Tr("▶ Zwiń wszystkie foldery"), CollapseAllFolders), (Tr("🗑 Usuń wybrane pliki…"), DeleteSelectedFiles) })
            { var mi = new MenuItem { Header = t }; mi.Click += delegate { a(); }; cm.Items.Add(mi); }
            lvActions.ContextMenu = cm;
            Grid.SetRow(lvActions, 2); g.Children.Add(lvActions);

            txtSearchTree.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; FindNextInTree(); } };
            txtSearchTree.TextChanged += delegate
            {
                searchDirty = true;
                treeFilter = txtSearchTree.Text.Trim();   // filtr na żywo (jak w Eksploratorze), Enter/„Znajdź” skacze po dopasowaniach
                RenderForest();
                lblSearchInfo.Text = treeFilter.Length == 0 ? "" : filterVisible == null || filterVisible.Count == 0 ? Tr("Brak wyników") : "";
            };
            return g;
        }

        // ---------- dziennik: najnowsze wpisy na górze, kolory wg rodzaju wpisu, kopiowanie zaznaczonych
        public sealed class WierszLogu { public string Czas { get; set; } public string Tresc { get; set; } public Brush Kolor { get; set; } public FontWeight Waga { get; set; } }
        readonly ObservableCollection<WierszLogu> log = new ObservableCollection<WierszLogu>();
        readonly ConcurrentQueue<string> logQueue = new ConcurrentQueue<string>();
        readonly DispatcherTimer logTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        volatile string pendingStatus;
        StreamWriter logFile; string logDzien;
        string ostatniPokazanyCzas = "";

        ListBox Dziennik()
        {
            var lb = new ListBox { Template = S.TLista, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = S.Tekst, FontFamily = S.Mono, FontSize = 12, SelectionMode = SelectionMode.Extended, ItemsSource = log };
            VirtualizingPanel.SetIsVirtualizing(lb, true); VirtualizingPanel.SetVirtualizationMode(lb, VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(lb, ScrollBarVisibility.Disabled);
            var dp = new FrameworkElementFactory(typeof(DockPanel));
            var cz = new FrameworkElementFactory(typeof(TextBlock)); cz.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Czas")); cz.SetValue(TextBlock.ForegroundProperty, S.Szary); cz.SetValue(FrameworkElement.WidthProperty, 70.0); cz.SetValue(DockPanel.DockProperty, Dock.Left);
            var tr = new FrameworkElementFactory(typeof(TextBlock)); tr.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Tresc")); tr.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Kolor")); tr.SetBinding(TextBlock.FontWeightProperty, new System.Windows.Data.Binding("Waga")); tr.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            dp.AppendChild(cz); dp.AppendChild(tr);
            lb.ItemTemplate = new DataTemplate { VisualTree = dp };
            // wiersz dziennika: bez odstępów listy zadań, ale z kolorami zaznaczenia Velivo
            var t = new ControlTemplate(typeof(ListBoxItem)); var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.PaddingProperty, new Thickness(4, 1, 4, 1)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); t.VisualTree = bd;
            var sel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; sel.Setters.Add(new Setter(Border.BackgroundProperty, S.Zaznaczone, "bd")); t.Triggers.Add(sel);
            var st = new Style(typeof(ListBoxItem)); st.Setters.Add(new Setter(Control.TemplateProperty, t)); lb.ItemContainerStyle = st;
            lb.KeyDown += (s, e) => { if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { KopiujLog(lb.SelectedItems.Cast<WierszLogu>()); e.Handled = true; } };
            var cm = new ContextMenu();
            var m1 = new MenuItem { Header = Tr("📋 Kopiuj zaznaczone") }; m1.Click += delegate { KopiujLog(lb.SelectedItems.Cast<WierszLogu>()); };
            var m2 = new MenuItem { Header = Tr("📋 Kopiuj cały dziennik z okna") }; m2.Click += delegate { KopiujLog(log); };
            var m3 = new MenuItem { Header = Tr("📂 Otwórz folder dzienników (pełna historia)") }; m3.Click += delegate { try { var d = Path.Combine(Config.AppDir, "logi"); Directory.CreateDirectory(d); Process.Start("explorer.exe", "\"" + d + "\""); } catch (Exception) { } };
            cm.Items.Add(m1); cm.Items.Add(m2); cm.Items.Add(m3); lb.ContextMenu = cm;
            return lb;
        }

        void KopiujLog(IEnumerable<WierszLogu> w)
        {
            var sb = new StringBuilder(); foreach (var x in w) sb.AppendLine((x.Czas + "  " + x.Tresc).TrimStart());
            if (sb.Length > 0) try { Clipboard.SetText(sb.ToString()); SetStatus(Tr("Skopiowano do schowka.")); } catch (Exception) { }
        }

        // bezpieczne z każdego wątku
        void AppendLog(string s) => logQueue.Enqueue(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s);
        void QueueStatus(string s) => pendingStatus = s;

        void FlushLog()
        {
            var st = pendingStatus;
            if (st != null) { pendingStatus = null; lblStatus.Text = st; }
            if (logQueue.IsEmpty) return;
            var wiersze = new List<string>(); var file = new StringBuilder();
            while (logQueue.TryDequeue(out var line)) { file.AppendLine(line); wiersze.Add(line.Substring(11)); }   // w oknie bez daty: „HH:mm:ss  wiadomość”
            int n = wiersze.Count, ile = Math.Min(n, 3000);
            if (n > ile) Wstaw("", "  ... (" + (n - ile) + Tr(" wpisów pominiętych w oknie – pełna lista w pliku dziennika)"));
            for (int k = n - ile; k < n; k++)
            {
                string czas = wiersze[k].Substring(0, 8), tresc = wiersze[k].Substring(8);
                if (tresc.TrimStart().StartsWith("===")) log.Insert(0, new WierszLogu { Czas = "", Tresc = "", Kolor = S.Tekst });   // odstęp przed nowym przebiegiem
                Wstaw(czas == ostatniPokazanyCzas ? "" : czas, tresc);
                ostatniPokazanyCzas = czas;
            }
            while (log.Count > 20000) log.RemoveAt(log.Count - 1);   // w oknie ostatnie wpisy - plik dziennika ma całość
            try
            {
                string dzien = DateTime.Now.ToString("yyyy-MM-dd");
                if (logFile == null || logDzien != dzien)
                {
                    logFile?.Dispose();
                    string dir = Path.Combine(Config.AppDir, "logi"); Directory.CreateDirectory(dir);
                    logFile = new StreamWriter(Path.Combine(dir, dzien + ".log"), true, Encoding.UTF8, 1 << 16); logDzien = dzien;
                }
                logFile.Write(file.ToString()); logFile.Flush();
            }
            catch (Exception) { }
        }

        void Wstaw(string czas, string tresc)
        {
            KolorWiersza(tresc, out var k, out bool bold);
            log.Insert(0, new WierszLogu { Czas = czas, Tresc = tresc.TrimStart(' '), Kolor = k, Waga = bold ? FontWeights.Bold : FontWeights.Normal });
        }

        // rodzaj wpisu -> kolor/pogrubienie, żeby dziennik dało się przeczesać wzrokiem (kolory czytelne na ciemnym tle)
        static readonly Brush KKopiujL = Zamroz(Color.FromRgb(0x86, 0xEF, 0xAC)), KZwykly = Zamroz(Color.FromRgb(0xD8, 0xD2, 0xFF));
        static Brush Zamroz(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static void KolorWiersza(string tresc, out Brush k, out bool bold)
        {
            bold = false; string m = tresc.TrimStart();
            if (m.StartsWith("===")) { bold = true; k = S.Nieb; return; }
            if (m.StartsWith("⚠")) { bold = true; k = S.Uwaga; return; }
            if (m.IndexOf(Tr("BŁĄD"), StringComparison.Ordinal) >= 0) { k = S.Zle; return; }
            if (m.StartsWith(Tr("Kopiuj →"))) { k = S.Nieb; return; }
            if (m.StartsWith(Tr("Kopiuj ←"))) { k = KKopiujL; return; }
            if (m.StartsWith(Tr("Usuń")) || m.StartsWith("URATOWANE")) { k = S.Zle; return; }
            if (m.StartsWith(Tr("Zakończono:"))) { bold = true; k = m.IndexOf(Tr("0 błędów"), StringComparison.Ordinal) >= 0 ? S.Ok : S.Uwaga; return; }
            if (m.StartsWith(Tr("Zaplanowano")) || m.StartsWith(Tr("Obserwuję zmiany")) || m.StartsWith(Tr("Zapisano zadanie")) || m.StartsWith(Tr("Automatyka")) || m.StartsWith(Tr("Program uruchomiony")) ||
                m.StartsWith(Tr("Skanowanie")) || m.StartsWith(Tr("Pominięto")) || m.StartsWith(Tr("Brak zmian")) || m.StartsWith(Tr("Do skopiowania")) || m.StartsWith(Tr("Lewy:")) || m.StartsWith("..."))
            { k = S.Szary; return; }
            k = KZwykly;
        }

        // ---------- formaty
        internal static string FmtSize(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024 * 1024) return (b / 1024.0).ToString("0.0") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString("0.0") + " MB";
            return (b / 1073741824.0).ToString("0.00") + " GB";
        }

        static string Summary(List<SyncAction> acts)
        {
            var copies = acts.Where(a => a.Type == ActionType.Copy).ToList();
            return Tr("Do skopiowania: ") + copies.Count + Tr(" plików (") + FmtSize(copies.Sum(a => a.Size)) + Tr("), nowych folderów: ") + acts.Count(a => a.Type == ActionType.CreateDir) +
                   Tr(", do usunięcia: ") + acts.Count(a => a.Type == ActionType.Delete) + Tr(", bez zmian: ") + acts.Count(a => a.Type == ActionType.Same);
        }

        static string FmtTime(DateTime? utc) => utc.HasValue ? utc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "";

        // ---------- historia ostatnich zmian zadania
        static string HistoryFile(string taskName)
        {
            string safe = new string(taskName.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray());
            return Path.Combine(Path.Combine(Config.AppDir, "historia"), safe + ".xml");
        }

        static void SaveHistory(string taskName, List<SyncAction> acts)
        {
            try
            {
                string f = HistoryFile(taskName);
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                using (var fs = File.Create(f)) new XmlSerializer(typeof(List<SyncAction>)).Serialize(fs, acts.Take(20000).ToList());
            }
            catch (Exception) { }
        }

        void WyczyscPodglad() { shown.Clear(); treeForest.Clear(); lvActions.ItemsSource = null; lblSummary.Text = ""; pasekSummary.Background = Brushes.Transparent; }

        void ShowHistory(SyncTask t)
        {
            WyczyscPodglad();
            if (t == null || t.Unsaved) return;
            string f = HistoryFile(t.Name);
            if (!File.Exists(f)) { lblSummary.Text = Tr("Brak zapisanych zmian dla tego zadania – kliknij „Analizuj”, aby zobaczyć, co zostanie zsynchronizowane."); return; }
            try
            {
                List<SyncAction> acts;
                using (var fs = File.OpenRead(f)) acts = (List<SyncAction>)new XmlSerializer(typeof(List<SyncAction>)).Deserialize(fs);
                ShowActions(t, acts, false);
                // zapis PRZESZŁOŚCI, nie bieżący stan folderów - wyraźny bursztynowy pasek i instrukcja wprost
                lblSummary.Text = Tr("HISTORIA – tak wyglądało OSTATNIE WYKONANIE (") + File.GetLastWriteTime(f).ToString("dd.MM.yyyy HH:mm:ss") + "): " + lblSummary.Text +
                                  Tr("   •   To NIE jest bieżący stan – kliknij „Analizuj”.   •   dwuklik = pokaż w Eksploratorze");
                pasekSummary.Background = S.Bursztyn;
            }
            catch (Exception ex) { lblSummary.Text = Tr("Nie można wczytać historii: ") + ex.Message; }
        }

        // ---------- drzewo podglądu
        int sortColumn = -1; bool sortDesc;
        readonly List<Tuple<SyncTask, List<SyncAction>, bool>> shown = new List<Tuple<SyncTask, List<SyncAction>, bool>>();   // do przełączania „pokaż pliki bez zmian”
        readonly List<ActionNode> treeForest = new List<ActionNode>();
        readonly HashSet<string> collapsedKeys = new HashSet<string>();        // zapamiętane zwinięte foldery (przetrwa odświeżenie)
        readonly HashSet<string> initializedFolders = new HashSet<string>();   // foldery, dla których już ustawiono stan domyślny (zwinięty)
        readonly List<ActionNode> searchMatches = new List<ActionNode>();
        int searchIndex = -1; bool searchDirty = true;
        string treeFilter = "";
        HashSet<ActionNode> filterVisible;   // null = filtr wyłączony
        List<WierszAkcji> widoczne = new List<WierszAkcji>();

        void SortActions(int col)
        {
            if (col < 0) return;
            if (col == sortColumn) sortDesc = !sortDesc;
            else { sortColumn = col; sortDesc = col == 2 || col == 3 || col == 4; }   // rozmiar i daty: od największych/najnowszych
            var gv = (GridView)lvActions.View;
            string[] nazwy = { Tr("Akcja"), Tr("Ścieżka"), Tr("Rozmiar"), Tr("Data w źródle"), Tr("Data w celu"), Tr("Powód") };
            for (int i = 0; i < gv.Columns.Count; i++) gv.Columns[i].Header = nazwy[i] + (i == col ? (sortDesc ? " ▼" : " ▲") : "");
            RenderForest();
        }

        // foldery zawsze przed plikami (jak w Eksploratorze); w ich obrębie - kolumna wybrana kliknięciem nagłówka
        int CompareNodes(ActionNode x, ActionNode y)
        {
            if (x.IsFolder != y.IsFolder) return x.IsFolder ? -1 : 1;
            if (sortColumn >= 0)
            {
                var a = x.EffectiveAction; var b = y.EffectiveAction; int r;
                switch (sortColumn)
                {
                    case 0: r = a != null && b != null ? a.Type.CompareTo(b.Type) : 0; break;
                    case 2: r = (a != null && a.Type >= ActionType.Copy ? a.Size : -1).CompareTo(b != null && b.Type >= ActionType.Copy ? b.Size : -1); break;
                    case 3: r = a != null && b != null ? Nullable.Compare(a.SrcTime, b.SrcTime) : 0; break;
                    case 4: r = a != null && b != null ? Nullable.Compare(a.DstTime, b.DstTime) : 0; break;
                    default: r = string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase); break;
                }
                if (r != 0) return sortDesc ? -r : r;
            }
            return string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        // filtr na żywo: dopasowane pozycje, ich przodkowie (żeby było widać, gdzie leżą) i cała zawartość dopasowanego folderu
        bool MarkFilterVisible(ActionNode n)
        {
            bool self = !n.IsTaskHeader && n.Name.IndexOf(treeFilter, StringComparison.OrdinalIgnoreCase) >= 0, any = self;
            if (n.Children != null) foreach (var c in n.Children) if (self) AddSubtree(c); else any |= MarkFilterVisible(c);
            if (any) filterVisible.Add(n);
            return any;
        }
        void AddSubtree(ActionNode n) { filterVisible.Add(n); if (n.Children != null) foreach (var c in n.Children) AddSubtree(c); }

        void FindNextInTree()
        {
            string term = txtSearchTree.Text.Trim();
            if (term.Length == 0) { lblSearchInfo.Text = ""; return; }
            if (searchDirty) { searchMatches.Clear(); foreach (var r in treeForest) CollectMatches(r, term, searchMatches); searchIndex = -1; searchDirty = false; }
            if (searchMatches.Count == 0) { lblSearchInfo.Text = Tr("Brak wyników"); return; }
            searchIndex = (searchIndex + 1) % searchMatches.Count;
            GoToNode(searchMatches[searchIndex]);
            lblSearchInfo.Text = (searchIndex + 1) + " / " + searchMatches.Count;
        }

        static void CollectMatches(ActionNode node, string term, List<ActionNode> outList)
        {
            if (!node.IsTaskHeader && node.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) outList.Add(node);
            if (node.Children != null) foreach (var c in node.Children) CollectMatches(c, term, outList);
        }

        void GoToNode(ActionNode node)
        {
            for (var p = node.Parent; p != null; p = p.Parent) collapsedKeys.Remove(p.Key);
            RenderForest();
            var w = widoczne.FirstOrDefault(x => ReferenceEquals(x.Node, node));
            if (w != null) { lvActions.SelectedItems.Clear(); lvActions.SelectedItem = w; lvActions.ScrollIntoView(w); }
        }

        void RerenderActions()
        {
            var copy = shown.ToList();
            shown.Clear(); treeForest.Clear(); lvActions.ItemsSource = null; lblSummary.Text = "";
            foreach (var s in copy) ShowActions(s.Item1, s.Item2, s.Item3);
        }

        void ToggleFolder(ActionNode node) { if (!node.IsFolder) return; if (!collapsedKeys.Remove(node.Key)) collapsedKeys.Add(node.Key); RenderForest(); }
        void CollapseAllFolders() { foreach (var r in treeForest) CollapseWalk(r); RenderForest(); }
        void ExpandAllFolders() { collapsedKeys.Clear(); RenderForest(); }
        void CollapseWalk(ActionNode n) { if (n.IsFolder) collapsedKeys.Add(n.Key); if (n.Children != null) foreach (var c in n.Children) CollapseWalk(c); }

        // nowy folder startuje zwinięty; raz ustawiony stan zapamiętujemy, żeby odświeżenia nie kasowały wyboru
        void DefaultCollapse(ActionNode node) { if (initializedFolders.Add(node.Key)) collapsedKeys.Add(node.Key); }

        ActionNode GetOrAddFolder(ActionNode parent, string name, string rel, SyncTask t)
        {
            if (!parent.ChildIndex.TryGetValue(name, out var node))
            {
                node = new ActionNode { Name = name, Rel = rel, IsFolder = true, Task = t, Key = t.Name + "\u0001" + rel, Parent = parent, Children = new List<ActionNode>(), ChildIndex = new Dictionary<string, ActionNode>(StringComparer.OrdinalIgnoreCase) };
                parent.ChildIndex[name] = node; parent.Children.Add(node);
                DefaultCollapse(node);
            }
            else if (node.ChildIndex == null)
            {
                // nazwa wpięta wcześniej jako PLIK (zmiana plik/folder) - awans na folder, inaczej wpinanie dzieci się wysypie
                node.IsFolder = true; node.Children = new List<ActionNode>(); node.ChildIndex = new Dictionary<string, ActionNode>(StringComparer.OrdinalIgnoreCase);
                DefaultCollapse(node);
            }
            return node;
        }

        void InsertAction(ActionNode root, SyncAction a, SyncTask t)
        {
            if (a == null || a.Rel == null) return;   // uszkodzony wpis (np. stara historia) - pomiń
            var parts = a.Rel.Split('\\');
            var cur = root; string relSoFar = "";
            for (int i = 0; i < parts.Length - 1; i++) { relSoFar = relSoFar.Length == 0 ? parts[i] : relSoFar + "\\" + parts[i]; cur = GetOrAddFolder(cur, parts[i], relSoFar, t); }
            string leaf = parts[parts.Length - 1];
            if (a.Type == ActionType.CreateDir) { GetOrAddFolder(cur, leaf, a.Rel, t).Action = a; return; }
            if (!cur.ChildIndex.TryGetValue(leaf, out var node))
            {
                node = new ActionNode { Name = leaf, Rel = a.Rel, IsFolder = false, Task = t, Key = t.Name + "\u0001" + a.Rel, Parent = cur };
                cur.ChildIndex[leaf] = node; cur.Children.Add(node);
            }
            node.Action = a;
        }

        static long ComputeSize(ActionNode node)
        {
            long total = !node.IsFolder && node.Action != null ? node.Action.Size : 0;
            if (node.Children != null) foreach (var c in node.Children) total += ComputeSize(c);
            node.Size = total;
            return total;
        }

        void RenderForest()
        {
            // widok i zaznaczenie zostają po zwinięciu/rozwinięciu folderu
            var selectedKeys = new HashSet<string>(lvActions.SelectedItems.Cast<WierszAkcji>().Select(w => w.Node.Key));
            WierszAkcji gora = null;
            var sv = Przewijanie(lvActions);
            if (sv != null && widoczne.Count > 0) { int i = (int)sv.VerticalOffset; if (i >= 0 && i < widoczne.Count) gora = widoczne[i]; }
            filterVisible = null;
            if (treeFilter.Length > 0) { filterVisible = new HashSet<ActionNode>(); foreach (var r in treeForest) MarkFilterVisible(r); }
            var lista = new List<WierszAkcji>();
            foreach (var root in treeForest)
            {
                if (root.IsTaskHeader) RenderNode(lista, root, 0);
                else { var ch = root.Children.ToList(); ch.Sort(CompareNodes); foreach (var c in ch) RenderNode(lista, c, 0); }   // korzeń pojedynczego zadania jest „wirtualny”
            }
            widoczne = lista;
            lvActions.ItemsSource = lista;
            if (selectedKeys.Count > 0) foreach (var w in lista) if (selectedKeys.Contains(w.Node.Key)) lvActions.SelectedItems.Add(w);
            if (gora != null)
            {
                var cel = lista.FirstOrDefault(w => w.Node.Key == gora.Node.Key);
                if (cel != null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { var s2 = Przewijanie(lvActions); if (s2 != null) s2.ScrollToVerticalOffset(lista.IndexOf(cel)); }));
            }
        }

        static ScrollViewer Przewijanie(DependencyObject d)
        {
            if (d is ScrollViewer s) return s;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var r = Przewijanie(VisualTreeHelper.GetChild(d, i)); if (r != null) return r; }
            return null;
        }

        void RenderNode(List<WierszAkcji> lista, ActionNode node, int depth)
        {
            if (filterVisible != null && !filterVisible.Contains(node)) return;
            lista.Add(MakeItem(node, depth));
            // przy aktywnym filtrze foldery są rozwinięte na siłę - inaczej dopasowań nie widać
            if (node.IsFolder && (filterVisible != null || !collapsedKeys.Contains(node.Key)))
            { var ch = node.Children.ToList(); ch.Sort(CompareNodes); foreach (var c in ch) RenderNode(lista, c, depth + 1); }
        }

        static readonly Brush KZadanie = Zamroz(Color.FromRgb(0xC4, 0xB5, 0xFD)), KFolderGlowny = Zamroz(Color.FromRgb(0xFC, 0xD3, 0x4D)), KFolder = Zamroz(Color.FromRgb(0x7D, 0xD3, 0xFC)), KInne = Zamroz(Color.FromRgb(0xFD, 0xBA, 0x74));

        WierszAkcji MakeItem(ActionNode node, int depth)
        {
            var a = node.EffectiveAction;
            var w = new WierszAkcji
            {
                Node = node,
                Akcja = node.Action != null ? node.Action.Describe() : node.IsTaskHeader ? Tr("📦 Zadanie") : "",
                Nazwa = new string(' ', depth * 4) + (node.IsFolder ? (filterVisible == null && collapsedKeys.Contains(node.Key) ? "▶ " : "▼ ") + "📁 " : "") + (node.IsTaskHeader ? "[" + node.Name + "]" : node.Name),
                Rozmiar = node.IsFolder ? (node.IsTaskHeader ? "" : FmtSize(node.Size)) : a != null && (a.Type == ActionType.Copy || a.Type == ActionType.Same) ? FmtSize(a.Size) : "",
                Zrodlo = a != null ? FmtTime(a.SrcTime) : "",
                Cel = a != null ? FmtTime(a.DstTime) : "",
                Powod = a != null ? a.Reason : "",
                Kolor = S.Tekst, Waga = FontWeights.Normal
            };
            // kolor odróżnia poziom: zadanie / folder główny / podfolder / plik (kolor pliku wg rodzaju akcji)
            if (node.IsTaskHeader) { w.Kolor = KZadanie; w.Waga = FontWeights.Bold; }
            else if (node.IsFolder) { w.Kolor = depth == 0 ? KFolderGlowny : KFolder; if (depth == 0) w.Waga = FontWeights.SemiBold; }
            else if (node.Action != null)
            {
                var t = node.Action.Type;
                w.Kolor = t == ActionType.Delete ? S.Zle : t == ActionType.CreateDir ? S.Nieb : t == ActionType.Copy ? (node.Action.ToRight ? S.Nieb : KKopiujL)
                        : (node.Action.Reason ?? "").StartsWith("identyczne") ? S.Szary : KInne;
            }
            return w;
        }

        void ShowActions(SyncTask t, List<SyncAction> acts, bool append)
        {
            const int MaxRows = 100000;
            if (!append) { shown.Clear(); treeForest.Clear(); }
            shown.Add(Tuple.Create(t, acts, append));
            bool showSame = chkShowSame.IsChecked == true;
            searchDirty = true;   // stare dopasowania wskazywały na węzły poprzedniego drzewa
            var root = append
                ? new ActionNode { Name = t.Name, Rel = "", IsFolder = true, IsTaskHeader = true, Task = t, Key = "TASK\u0001" + t.Name, Children = new List<ActionNode>(), ChildIndex = new Dictionary<string, ActionNode>(StringComparer.OrdinalIgnoreCase) }
                : new ActionNode { Name = "", Rel = "", IsFolder = true, Task = t, Key = "ROOT\u0001" + t.Name, Children = new List<ActionNode>(), ChildIndex = new Dictionary<string, ActionNode>(StringComparer.OrdinalIgnoreCase) };
            if (append) DefaultCollapse(root);
            treeForest.Add(root);
            int n = 0;
            foreach (var a in acts) { if (a.Type == ActionType.Same && !showSame) continue; if (n >= MaxRows) break; InsertAction(root, a, t); n++; }
            ComputeSize(root);
            RenderForest();
            string s = (append ? "[" + t.Name + "] " : "") + Summary(acts);
            if (acts.Count > MaxRows) s += Tr("   (pokazano pierwsze ") + MaxRows + Tr(" pozycji)");
            lblSummary.Text = s;
            pasekSummary.Background = Brushes.Transparent;   // świeża analiza/synchronizacja - bez bursztynowego paska historii
        }

        // ---------- zaznaczanie i usuwanie plików z listy
        List<SyncAction> SelectedActions() => lvActions.SelectedItems.Cast<WierszAkcji>().Select(w => w.Node.EffectiveAction).Where(a => a != null).ToList();
        static string LeftPathOf(SyncAction a) => a.ToRight ? a.SrcPath : a.DstPath;
        static string RightPathOf(SyncAction a) => a.ToRight ? a.DstPath : a.SrcPath;
        static bool PathExists(string p) => !string.IsNullOrEmpty(p) && (File.Exists(p) || Directory.Exists(p));
        static long SizeOf(string p) { try { return File.Exists(p) ? new FileInfo(p).Length : 0; } catch (Exception) { return 0; } }

        void UpdateSelectionInfo()
        {
            if (lvActions == null) return;
            int n = lvActions.SelectedItems.Count;
            btnDeleteFiles.IsEnabled = n > 0 && !busy && editing != null && !editing.Unsaved;
            btnDeleteFiles.Content = n > 0 ? Tr("🗑 Usuń wybrane pliki (") + n + ")" : Tr("🗑 Usuń wybrane pliki");
            lblSelection.Text = n == 0 ? "" : Tr("Zaznaczono: ") + n + (n == 1 ? " element" : n < 5 ? " elementy" : Tr(" elementów")) + "  ·  " + FmtSize(SelectedActions().Sum(a => a.Size));
        }

        void OpenSelectedInExplorer()
        {
            var a = (lvActions.SelectedItem as WierszAkcji)?.Node.EffectiveAction;
            if (a == null) return;
            foreach (var p in new[] { a.DstPath, a.SrcPath })
            {
                if (string.IsNullOrEmpty(p)) continue;
                try
                {
                    if (File.Exists(p) || Directory.Exists(p)) { Process.Start("explorer.exe", "/select,\"" + p + "\""); return; }
                    string dir = Path.GetDirectoryName(p);
                    if (Directory.Exists(dir)) { Process.Start("explorer.exe", "\"" + dir + "\""); return; }
                }
                catch (Exception) { }
            }
            SetStatus(Tr("Ten element już nie istnieje."));
        }

        void RunDeleteFiles(SyncTask t, List<SyncAction> acts, HashSet<string> chosen, string sideText)
        {
            // folder główny = pełna ścieżka minus ścieżka względna (archiwum trafia do _SyncArchive tego folderu)
            var jobs = new List<Tuple<string, string>>();
            foreach (var a in acts)
                foreach (var p in new[] { LeftPathOf(a), RightPathOf(a) })
                    if (p != null && chosen.Contains(p) && p.Length > a.Rel.Length && p.EndsWith(a.Rel, StringComparison.OrdinalIgnoreCase))
                        jobs.Add(Tuple.Create(p.Substring(0, p.Length - a.Rel.Length).TrimEnd('\\'), a.Rel));
            // zaznaczony folder - nie usuwaj osobno plików z jego wnętrza
            var dirs = jobs.Select(j => Path.Combine(j.Item1, j.Item2)).Where(Directory.Exists).ToList();
            jobs = jobs.Where(j => !dirs.Any(d => Path.Combine(j.Item1, j.Item2).StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase))).ToList();

            SetBusy(true, false);
            AppendLog(Tr("=== USUWANIE WYBRANYCH (") + jobs.Count + Tr(", strona: ") + sideText + "): " + t.Name);
            var mode = t.DeleteMode;
            new Thread(() =>
            {
                string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
                int okN = 0, errN = 0, i = 0;
                foreach (var j in jobs)
                {
                    i++; string full = Path.Combine(j.Item1, j.Item2); int idx = i;
                    try
                    {
                        Ui(() => { SetStatus(Tr("Usuwanie (") + idx + "/" + jobs.Count + "): " + j.Item2); progress.Value = idx * 1000 / Math.Max(1, jobs.Count); });
                        Engine.DoDelete(j.Item1, j.Item2, mode, stamp);
                        okN++; AppendLog(Tr("  Usunięto: ") + full);
                    }
                    catch (Exception ex) { errN++; AppendLog(Tr("  BŁĄD usuwania: ") + full + " – " + ex.Message); }
                }
                int okF = okN, errF = errN;
                Ui(() =>
                {
                    // usunięty folder zabiera też wiersze plików ze swojego wnętrza, które same nie były zaznaczone
                    var zostaje = widoczne.Where(w => { var a = w.Node.EffectiveAction; return a == null || PathExists(LeftPathOf(a)) || PathExists(RightPathOf(a)); }).ToList();
                    foreach (var w in zostaje) if (lvActions.SelectedItems.Contains(w)) w.Kolor = S.Szary;
                    widoczne = zostaje; lvActions.ItemsSource = zostaje;
                    SetBusy(false);
                    progress.Value = 1000;
                    AppendLog(Tr("  Zakończono: usunięto ") + okF + Tr(", błędów ") + errF);
                    SetStatus(errF == 0 ? Tr("Usunięto ") + okF + Tr(" elementów. Kliknij „Analizuj”, aby odświeżyć listę.") : Tr("Usunięto ") + okF + Tr(", błędów: ") + errF + Tr(" – zobacz Dziennik."));
                    UpdateSelectionInfo();
                });
            }) { IsBackground = true }.Start();
        }
    }
}
