using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Velivo
{
    // Karteczki (sticky notes): zolte karteczki na pulpicie - przesuwane, ze zmiana rozmiaru, opcjonalnie zawsze na wierzchu.
    // Dostepne zawsze (bez trybu bankowego). Zapis lokalny w karteczki.json; po uruchomieniu Velivo wracaja na swoje miejsca.
    // Wzory z ikonka: zwykla, lista zadan, zakupy, zadzwon, wazne, pomysl, na dzis. Listy wypunktowane (•), dwuklik w wiersz
    // odhacza (• -> ✓ -> •); 📅 wstawia date z kalendarza w miejscu kursora.
    public partial class MainWindow
    {
        internal sealed class StickyNote
        {
            public string Id { get; set; }
            public string Kind { get; set; }
            public string Text { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public double W { get; set; }
            public double H { get; set; }
            public string Color { get; set; }
            public bool Top { get; set; }
            public bool Free { get; set; }
            public bool Open { get; set; }
            public string Seen { get; set; }
            public string Repeat { get; set; }   // powtarzanie terminu: "7d" (co 7 dni), "1m" (co miesiac), "1y" (co rok); puste - jednorazowo   // dzien (yyyy-MM-dd), w ktorym przypomnienie o terminie zostalo juz obejrzane   // przypieta i rozwinieta przez uzytkownika - po starcie wraca rozwinieta   // odpieta - dowolnie na pulpicie; domyslnie przypieta nad paskiem zadan
        }

        // termin w tresci karteczki (12.05.2026, 12.05, 2026-05-12, 12/05/2026): 2 - dzis, 1 - jutro, 0 - brak
        internal static int NoteDue(string text, DateTime today, string repeat = null)
        {
            // powtarzanie: kolejny termin od daty z tresci co N dni / miesiecy / lat (17.10 + co 7 dni -> 24.10, 31.10...)
            int every = 0; char unit = 'd';
            if (!string.IsNullOrEmpty(repeat) && repeat.Length > 1 && int.TryParse(repeat.Substring(0, repeat.Length - 1), out every) && every > 0) unit = repeat[repeat.Length - 1]; else every = 0;
            Func<DateTime, DateTime> next = dt => unit == 'm' ? dt.AddMonths(every) : unit == 'y' ? dt.AddYears(every) : dt.AddDays(every);
            if (string.IsNullOrEmpty(text)) return 0;
            int best = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"(?<!\d)(\d{4})-(\d{1,2})-(\d{1,2})(?!\d)|(?<![\d.])(\d{1,2})[./](\d{1,2})(?:[./](\d{2,4}))?(?![\d/])"))
            {
                int y, mo, d;
                if (m.Groups[1].Success) { y = int.Parse(m.Groups[1].Value); mo = int.Parse(m.Groups[2].Value); d = int.Parse(m.Groups[3].Value); }
                else { d = int.Parse(m.Groups[4].Value); mo = int.Parse(m.Groups[5].Value); y = m.Groups[6].Success ? int.Parse(m.Groups[6].Value) : today.Year; if (y < 100) y += 2000; }
                if (y < 1 || y > 9999 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) continue;
                var dt = new DateTime(y, mo, d);
                for (int i = 0; every > 0 && dt < today.Date && i < 20000; i++) dt = next(dt);   // pierwszy termin od dzis
                if (dt == today.Date) return 2;
                if (dt == today.Date.AddDays(1)) best = 1;
            }
            return best;
        }

        // najblizszy termin (dzis lub pozniej) z dat w tresci i powtarzania - do napisu na karteczce
        internal static DateTime? NoteNext(string text, DateTime today, string repeat)
        {
            DateTime? best = null;
            for (int d = 0; d <= 800; d++)
            {   // pierwszy dzien od dzis, ktory jest terminem (NoteDue sprawdza "dzis" = 2)
                if (NoteDue(text, today.AddDays(d), repeat) == 2) { best = today.AddDays(d); break; }
                if (string.IsNullOrEmpty(repeat) && d > 400) break;
            }
            return best;
        }

        // rodzaj -> ikona, tytul, poczatkowa tresc
        internal static readonly string[][] NoteKinds =
        {
            new[] { "note", "📝", "Karteczka", "" },
            new[] { "todo", "✅", "Do zrobienia", "• \n• \n• " },
            new[] { "shop", "🛒", "Zakupy", "• \n• \n• " },
            new[] { "call", "📞", "Zadzwoń", "" },
            new[] { "important", "❗", "Ważne", "" },
            new[] { "idea", "💡", "Pomysł", "" },
            new[] { "today", "⭐", "Na dziś", "• \n• \n• " },
        };

        static readonly string[] NoteColors = { "FFF59D", "FFCC80", "A5D6A7", "90CAF9", "F48FB1", "E1BEE7" };

        static string NotesFile { get { return Path.Combine(DataDir, "karteczki.json"); } }
        readonly List<StickyNote> _notes = new List<StickyNote>();
        readonly Dictionary<StickyNote, Window> _noteWindows = new Dictionary<StickyNote, Window>();
        DispatcherTimer _notesTimer;
        readonly HashSet<StickyNote> _noteOpen = new HashSet<StickyNote>();   // przypiete karteczki rozwiniete w gore
        bool _notesLayout;

        // przypiete karteczki: jedna obok drugiej tuz nad paskiem zadan (od lewej); zwinieta = sam pasek, rozwinieta - w gore
        void LayoutDockedNotes()
        {
            if (_notesLayout) return;
            _notesLayout = true;
            try
            {
                var wa = SystemParameters.WorkArea; double x = wa.Left + 8;
                foreach (var n in _notes.Where(q => !q.Free))
                {
                    if (!_noteWindows.TryGetValue(n, out var w)) continue;
                    double width = Math.Max(200, n.W), h = _noteOpen.Contains(n) ? Math.Max(120, n.H) : 32;   // zwinieta: caly pasek (30) + ramka
                    w.Width = width; w.Height = h; w.Left = x; w.Top = wa.Bottom - h;
                    x += width + 6;
                }
            }
            finally { _notesLayout = false; }
        }

        internal static string[] NoteKind(string kind) { return NoteKinds.FirstOrDefault(k => k[0] == kind) ?? NoteKinds[0]; }

        internal static List<StickyNote> ParseNotes(string json)
        {
            try
            {
                var list = (JsonSerializer.Deserialize<List<StickyNote>>(json ?? "") ?? new List<StickyNote>()).Where(n => n != null && !string.IsNullOrEmpty(n.Id)).ToList();
                foreach (var n in list) n.Text = (n.Text ?? "").Replace("☐", "•").Replace("☑", "✓");   // dawne kratki (zle wyswietlane) -> kropki
                return list;
            }
            catch (Exception) { return new List<StickyNote>(); }
        }

        // dwuklik w wiersz listy: • <-> ✓ (inne wiersze bez zmian)
        internal static string ToggleCheckLine(string text, int line)
        {
            var lines = (text ?? "").Split('\n');
            if (line < 0 || line >= lines.Length) return text;
            var l = lines[line];
            if (l.StartsWith("•")) lines[line] = "✓" + l.Substring(1);
            else if (l.StartsWith("✓")) lines[line] = "•" + l.Substring(1);
            else return text;
            return string.Join("\n", lines);
        }

        bool _notesObce;   // 🧩 karteczki pokazuje inny program Velivo na tym komputerze - nową tworzy on na prośbę stąd (zapis stąd skasowałby tamte)
        static readonly System.Threading.EventWaitHandle NoteNowa = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\Velivo.Karteczka");
        bool _noteSlucha;
        void LoadNotes()
        {
            if (!(Wariant.MaKarty || Wariant.Klawiatura) || !VelivoData.Jeden("karteczki")) { _notesObce = true; return; }   // karteczki pokazuje przeglądarka (albo sama Klawiatura) - Odtwarzacz i inne tylko proszą
            if (!_noteSlucha) { _noteSlucha = true; new System.Threading.Thread(() => { while (true) { NoteNowa.WaitOne(); var k = VelivoWspolne.Get("karteczka-nowa") ?? ""; Dispatcher.BeginInvoke(new Action(() => NewNote(k))); } }) { IsBackground = true, Name = "Velivo karteczki" }.Start(); }   // prośby innych programów Velivo
            try { if (File.Exists(NotesFile)) _notes.AddRange(ParseNotes(File.ReadAllText(NotesFile))); } catch (IOException) { }
            foreach (var n in _notes.ToList()) ShowNote(n);
        }

        void SaveNotesSoon()
        {
            if (_notesTimer == null)
            {
                _notesTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                _notesTimer.Tick += (s, e) => { _notesTimer.Stop(); SaveNotes(); };
            }
            _notesTimer.Stop(); _notesTimer.Start();
        }

        void SaveNotes()
        {
            if (_notesObce) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                if (_notes.Count == 0) { if (File.Exists(NotesFile)) File.Delete(NotesFile); }
                else File.WriteAllText(NotesFile, JsonSerializer.Serialize(_notes, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (IOException) { }
        }

        void NewNote(string kind)
        {
            if (_notesObce && (Wariant.MaKarty || Wariant.Klawiatura) && VelivoData.Jeden("karteczki")) { _notesObce = false; LoadNotes(); }   // tamten program zamknięty - przejmujemy
            if (_notesObce) { VelivoWspolne.Put("karteczka-nowa", kind); NoteNowa.Set(); return; }   // karteczki prowadzi inny program Velivo - on ją tworzy
            var k = NoteKind(kind);
            var wa = SystemParameters.WorkArea;
            int i = _notes.Count % 8;
            var n = new StickyNote
            {
                Id = Guid.NewGuid().ToString("N"), Kind = k[0], Text = k[3], W = 240, H = 220,
                X = wa.Right - 270 - i * 24, Y = wa.Top + 40 + i * 24, Color = NoteColors[0],
            };
            _notes.Add(n);
            SaveNotes();
            ShowNote(n, true);
        }

        void ShowAllNotes()
        {
            if (_notes.Count == 0) { NewNote("note"); return; }
            foreach (var n in _notes) if (_noteWindows.TryGetValue(n, out var w)) { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); } else ShowNote(n);
        }

        void ShowNote(StickyNote n, bool fresh = false)   // fresh: nowo utworzona - od razu rozwinieta do pisania; po starcie - sam pasek
        {
            var k = NoteKind(n.Kind);
            Func<Color> col = () => { try { return (Color)ColorConverter.ConvertFromString("#" + n.Color); } catch (Exception) { return Color.FromRgb(0xFF, 0xF5, 0x9D); } };
            var w = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.CanResizeWithGrip, ShowInTaskbar = false, Topmost = n.Top,
                Width = Math.Max(160, n.W), Height = Math.Max(120, n.H), Left = n.X, Top = n.Y, Title = L.T(k[2]),
                Background = new SolidColorBrush(col()), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), BorderThickness = new Thickness(1),
                Tag = "own-bounds",   // miejsce i rozmiar ustawia karteczka (nie wspolna pamiec okien po tytule)
            };
            // bez bialej ramki Windows u gory (zjadala pol paska i klikniecia); brzegi dalej do zmiany rozmiaru
            System.Windows.Shell.WindowChrome.SetWindowChrome(w, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(5), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
            // karteczka musi byc widoczna na ktoryms ekranie (np. po odlaczeniu monitora)
            if (w.Left < SystemParameters.VirtualScreenLeft || w.Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 60 ||
                w.Top < SystemParameters.VirtualScreenTop || w.Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40)
            { w.Left = SystemParameters.WorkArea.Right - w.Width - 30; w.Top = SystemParameters.WorkArea.Top + 40; }

            Func<string, string, Button> headBtn = (text, tip) => new Button
            {
                Content = text, ToolTip = tip, Width = 26, Height = 24, Padding = new Thickness(0), Margin = new Thickness(1, 0, 0, 0),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, FontSize = 13,
            };
            var title = new TextBlock { Text = k[1], ToolTip = L.T(k[2]), FontWeight = FontWeights.Bold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)) };
            var pin = headBtn(n.Top ? "📌" : "📍", L.T("Zawsze na wierzchu (włącz / wyłącz)"));
            var paint = headBtn("🎨", L.T("Kolor karteczki"));
            var add = headBtn("➕", L.T("Nowa karteczka"));
            var del = headBtn("✕", L.T("Usuń karteczkę"));
            var dock = headBtn("📎", L.T("Przypnij nad paskiem zadań / odepnij na pulpit"));
            var open = headBtn("▲", L.T("Rozwiń / zwiń karteczkę"));
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            foreach (var b in new[] { open, dock, pin, paint, add, del }) btns.Children.Add(b);
            var head = new DockPanel { Height = 30, Background = new SolidColorBrush(Color.FromArgb(28, 0, 0, 0)), Cursor = Cursors.SizeAll };
            // 🔁 powtarzanie terminu (obok ikony karteczki): jednorazowo, co tydzien, co 2 tygodnie, co miesiac, co rok albo wlasny odstep
            var rep = headBtn("", ""); rep.Content = new TextBlock { Text = "\uE8EE", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)) }; rep.HorizontalAlignment = HorizontalAlignment.Left; rep.Margin = new Thickness(6, 0, 0, 0);   // ikona powtarzania jak w Windows (emoji 🔁 bylo nieczytelne)
            Func<string, string> repName = r => string.IsNullOrEmpty(r) ? L.T("jednorazowo") : r == "7d" ? L.T("co tydzień") : r == "14d" ? L.T("co 2 tygodnie") : r == "1m" ? L.T("co miesiąc") : r == "1y" ? L.T("co rok")
                : r.EndsWith("d") ? string.Format(L.T("co {0} dni"), r.TrimEnd('d')) : r.EndsWith("m") ? string.Format(L.T("co {0} mies."), r.TrimEnd('m')) : string.Format(L.T("co {0} lat(a)"), r.TrimEnd('y'));
            Action repInfoUpd = () => { };   // napis "powtarza sie… nastepny termin" na dole karteczki (ustawiany nizej)
            Action repShow = () => { repInfoUpd(); rep.Opacity = string.IsNullOrEmpty(n.Repeat) ? 0.6 : 1; rep.Background = string.IsNullOrEmpty(n.Repeat) ? Brushes.Transparent : new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)); rep.ToolTip = L.T("Powtarzanie terminu z treści karteczki: ") + repName(n.Repeat); };
            repShow();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal }; titleRow.Children.Add(title); titleRow.Children.Add(rep);
            DockPanel.SetDock(btns, Dock.Right); head.Children.Add(btns); head.Children.Add(titleRow);
            var box = new TextBox
            {
                Text = n.Text ?? "", AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 15, Padding = new Thickness(8, 6, 8, 6),
                FontFamily = new FontFamily("Segoe Print, Segoe UI"), Foreground = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22)),
            };
            // 📅 ten sam kalendarzyk co przy datach w trybie bankowym - data wstawiana w miejscu kursora
            var date = DatePickerButton(head, () => null, v =>
            {
                int at = box.CaretIndex;
                box.Text = box.Text.Insert(at, v);
                box.Focus(); box.CaretIndex = at + v.Length;
            });
            date.Width = 26; date.MinWidth = 0; date.Height = 24; date.Padding = new Thickness(0); date.Margin = new Thickness(1, 0, 0, 0);
            date.Background = Brushes.Transparent; date.BorderThickness = new Thickness(0); date.Cursor = Cursors.Hand; date.FontSize = 13;
            date.ToolTip = L.T("Wstaw datę z kalendarza");
            btns.Children.Insert(0, date);
            var root = new DockPanel();
            // na dole karteczki: ze termin sie powtarza, co ile i kiedy nastepny
            var repInfo = new TextBlock { FontSize = 12, Margin = new Thickness(10, 2, 10, 6), Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)), TextWrapping = TextWrapping.Wrap };
            repInfoUpd = () =>
            {
                if (string.IsNullOrEmpty(n.Repeat)) { repInfo.Visibility = Visibility.Collapsed; return; }
                var nx = NoteNext(n.Text, DateTime.Today, n.Repeat);
                repInfo.Text = L.T("Powtarza się ") + repName(n.Repeat) + (nx.HasValue ? L.T(" · następny termin: ") + nx.Value.ToString("dd.MM.yyyy") : L.T(" · wpisz datę w treści"));
                repInfo.Visibility = Visibility.Visible;
            };
            repInfoUpd(); box.TextChanged += (s, e) => repInfoUpd();
            DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(repInfo, Dock.Bottom); root.Children.Add(head); root.Children.Add(repInfo); root.Children.Add(box);
            w.Content = root;

            Action toggleOpen = () =>
            {
                if (n.Free) return;
                if (!_noteOpen.Remove(n)) _noteOpen.Add(n);
                n.Open = _noteOpen.Contains(n); SaveNotes();
                open.Content = _noteOpen.Contains(n) ? "▼" : "▲";
                LayoutDockedNotes();
                if (_noteOpen.Contains(n)) { w.Activate(); box.Focus(); box.CaretIndex = box.Text.Length; }
            };
            // przypieta: klik w pasek rozwija / zwija w gore; odpieta: przeciaganie jak dotad
            head.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount != 1) return;
                if (n.Free) { try { w.DragMove(); } catch (InvalidOperationException) { } return; }
                toggleOpen();
            };
            head.ToolTip = n.Free ? null : L.T("Kliknij, aby rozwinąć / zwinąć karteczkę");
            open.Click += (s, e) => toggleOpen();
            open.Visibility = n.Free ? Visibility.Collapsed : Visibility.Visible;
            dock.Click += (s, e) =>
            {
                n.Free = !n.Free; _noteOpen.Remove(n);
                head.Cursor = n.Free ? Cursors.SizeAll : Cursors.Hand; open.Visibility = n.Free ? Visibility.Collapsed : Visibility.Visible; head.ToolTip = n.Free ? null : L.T("Kliknij, aby rozwinąć / zwinąć karteczkę");
                if (n.Free) { var wa = SystemParameters.WorkArea; w.Height = Math.Max(120, n.H); w.Top = Math.Max(wa.Top, wa.Bottom - w.Height - 40); }
                SaveNotes(); LayoutDockedNotes();
            };
            box.TextChanged += (s, e) => { n.Text = box.Text; SaveNotesSoon(); };
            box.PreviewMouseDoubleClick += (s, e) =>
            {
                int line = box.GetLineIndexFromCharacterIndex(box.CaretIndex);
                var t = ToggleCheckLine(box.Text, line);
                if (t == box.Text) return;
                int caret = box.CaretIndex; box.Text = t; box.CaretIndex = Math.Min(caret, t.Length); e.Handled = true;
            };
            w.LocationChanged += (s, e) => { if (!n.Free) return; n.X = w.Left; n.Y = w.Top; SaveNotesSoon(); };
            w.SizeChanged += (s, e) =>
            {
                if (_notesLayout) return;
                n.W = w.ActualWidth; if (n.Free || _noteOpen.Contains(n)) n.H = w.ActualHeight;
                SaveNotesSoon();
                if (!n.Free) LayoutDockedNotes();   // przypieta: dol zostaje przy pasku, sasiednie karteczki sie przesuwaja
            };
            pin.Click += (s, e) => { n.Top = !n.Top; w.Topmost = n.Top; pin.Content = n.Top ? "📌" : "📍"; SaveNotes(); };
            paint.Click += (s, e) =>
            {
                int i = Array.IndexOf(NoteColors, n.Color);
                n.Color = NoteColors[(i + 1) % NoteColors.Length];
                w.Background = new SolidColorBrush(col()); SaveNotes();
            };
            var kinds = new ContextMenu();
            foreach (var kk in NoteKinds) { var kind = kk[0]; var mi = new MenuItem { Header = kk[1] + "  " + L.T(kk[2]) }; mi.Click += (s, e) => NewNote(kind); kinds.Items.Add(mi); }
            add.ContextMenu = kinds;
            add.Click += (s, e) => { kinds.PlacementTarget = add; kinds.IsOpen = true; };
            del.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(n.Text.Replace("•", "").Replace("✓", "")) &&
                    MessageBox.Show(w, L.T("Usunąć tę karteczkę?"), "Velivo", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                _notes.Remove(n); _noteOpen.Remove(n); SaveNotes(); w.Close(); LayoutDockedNotes();
            };
            // ⏰ przypomnienie: termin dzis albo jutro - ikona karteczki mruga, pasek pulsuje, az ja otworzysz (raz dziennie)
            var dueAnim = new System.Windows.Media.Animation.DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(0.7)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            var headBg = (SolidColorBrush)head.Background; var headBase = headBg.Color;
            var colAnim = new System.Windows.Media.Animation.ColorAnimation(headBase, Color.FromArgb(150, 0xFF, 0x7A, 0x00), TimeSpan.FromSeconds(0.7)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            bool pulsing = false;
            Action dueCheck = () =>
            {
                var today = DateTime.Today; int due = NoteDue(n.Text, today, n.Repeat);
                bool on = due > 0 && n.Seen != today.ToString("yyyy-MM-dd");
                title.ToolTip = due == 2 ? L.T("⏰ Termin dziś") : due == 1 ? L.T("⏰ Termin jutro") : L.T(k[2]);
                if (on == pulsing) return; pulsing = on;
                title.BeginAnimation(UIElement.OpacityProperty, on ? dueAnim : null);
                headBg.BeginAnimation(SolidColorBrush.ColorProperty, on ? colAnim : null);
            };
            Action seen = () => { if (!pulsing) return; n.Seen = DateTime.Today.ToString("yyyy-MM-dd"); SaveNotesSoon(); dueCheck(); };
            box.TextChanged += (s, e) => dueCheck();
            box.GotKeyboardFocus += (s, e) => seen();   // otwarta i czytana - przypomnienie obejrzane
            var dueTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) }; dueTimer.Tick += (s, e) => dueCheck(); dueTimer.Start();   // nowy dzien - jutro staje sie dzis
            w.Closed += (s, e) => dueTimer.Stop();
            dueCheck();
            rep.Click += (s, e) =>
            {
                var cm = new ContextMenu { PlacementTarget = rep };
                Action<string> set = r => { n.Repeat = r; SaveNotes(); repShow(); dueCheck(); };
                foreach (var r in new[] { "", "7d", "14d", "1m", "1y" })
                { var r0 = r; var mi = new MenuItem { Header = repName(r0), IsCheckable = true, IsChecked = (n.Repeat ?? "") == r0 }; mi.Click += (a, b) => set(r0); cm.Items.Add(mi); }
                cm.Items.Add(new Separator());
                var own = new MenuItem { Header = L.T("Własny odstęp…") };
                own.Click += (a, b) =>
                {   // co N dni / tygodni / miesiecy / lat
                    var num = new TextBox { Width = 60, Text = "10", Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
                    var unitBox = new ComboBox { Width = 120 };
                    foreach (var u in new[] { L.T("dni"), L.T("tygodni"), L.T("miesięcy"), L.T("lat") }) unitBox.Items.Add(u);
                    unitBox.SelectedIndex = 0;
                    var ok = new Button { Content = "OK", Width = 70, Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12) };
                    row.Children.Add(new TextBlock { Text = L.T("Co"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                    row.Children.Add(num); row.Children.Add(unitBox); row.Children.Add(ok);
                    var dlg = new Window { Title = L.T("Powtarzaj termin"), Content = row, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Owner = w, WindowStartupLocation = WindowStartupLocation.CenterOwner, Topmost = true, ShowInTaskbar = false };
                    ok.Click += (c, d) =>
                    {
                        if (!int.TryParse(num.Text.Trim(), out var v) || v < 1 || v > 999) { num.Focus(); num.SelectAll(); return; }
                        set(unitBox.SelectedIndex == 1 ? (v * 7) + "d" : unitBox.SelectedIndex == 2 ? v + "m" : unitBox.SelectedIndex == 3 ? v + "y" : v + "d");
                        dlg.Close();
                    };
                    dlg.Loaded += (c, d) => { num.Focus(); num.SelectAll(); };
                    dlg.ShowDialog();
                };
                cm.Items.Add(own);
                cm.IsOpen = true;
            };
            w.Closed += (s, e) => _noteWindows.Remove(n);
            _noteWindows[n] = w;
            if (!n.Free) head.Cursor = Cursors.Hand;
            w.Show();
            if (n.Top) { w.Topmost = false; w.Topmost = true; }   // od razu nad innymi oknami (bez klikania ikonki)
            LayoutDockedNotes();
            if (!fresh && !n.Free && n.Open) { _noteOpen.Add(n); open.Content = "▼"; LayoutDockedNotes(); }   // zostawiona rozwinieta
            if (fresh && !n.Free) { n.Open = true; SaveNotesSoon(); _noteOpen.Add(n); open.Content = "▼"; LayoutDockedNotes(); }   // nowa - od razu rozwinieta do pisania
            if (fresh || n.Free && (string.IsNullOrEmpty(n.Text) || n.Text == k[3])) { box.Focus(); box.CaretIndex = k[3].IndexOf('\n') is int nl && nl > 0 ? nl : box.Text.Length; }
        }

        // menu "🗒 Karteczki" (pasek kart, tryb bankowy): nowe karteczki ze wzorow + pokaz wszystkie
        MenuItem BuildNotesMenu()
        {
            var root = new MenuItem { Header = L.T("🗒 Karteczki na pulpit") };
            foreach (var kk in NoteKinds)
            {
                var kind = kk[0];
                var mi = new MenuItem { Header = kk[1] + "  " + L.T(kk[2]) };
                mi.Click += (s, e) => NewNote(kind);
                root.Items.Add(mi);
            }
            root.Items.Add(new Separator());
            var all = new MenuItem { Header = L.T("Pokaż wszystkie karteczki") };
            all.Click += (s, e) => ShowAllNotes();
            root.Items.Add(all);
            return root;
        }
    }
}
