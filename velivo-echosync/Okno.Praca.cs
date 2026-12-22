// Velivo Echo Sync – praca: ikona przy zegarze, harmonogram i obserwacja zmian, synchronizacja (wiele celów), decyzje o zniknięciach, dziennik.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MojSync
{
    public partial class Okno
    {
        // ================================================================== ikona przy zegarze

        System.Windows.Forms.NotifyIcon tray;
        System.Windows.Forms.ToolStripMenuItem miPause;
        bool reallyExit, trayHintShown;
        SyncTask zadanieZDecyzja;      // zadanie z usunięciami czekającymi na decyzję człowieka

        void BuildTray()
        {
            if (autoMode) return;
            var menu = new System.Windows.Forms.ContextMenuStrip { Renderer = new Velivo.CiemneMenu(), BackColor = System.Drawing.Color.FromArgb(43, 43, 43), ForeColor = System.Drawing.Color.FromArgb(232, 235, 240), ShowImageMargin = false, Font = new System.Drawing.Font("Segoe UI", 9.5f) };
            var miShow = new System.Windows.Forms.ToolStripMenuItem(Tr("Pokaż okno"), null, delegate { ShowFromTray(); }); miShow.Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold);
            menu.Items.Add(miShow);
            menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(Tr("Kopiuj / Przenieś..."), null, delegate { ShowFromTray(); OpenRobo(); }));
            menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(Tr("Synchronizuj wszystkie teraz"), null, delegate { foreach (var t in cfg.Tasks.Where(x => x.Enabled && !x.Unsaved)) Enqueue(t, Tr("ręcznie z ikony przy zegarze")); }));
            miPause = new System.Windows.Forms.ToolStripMenuItem(Tr("Wstrzymaj automatykę wszystkich zadań"), null, delegate
            {
                bool on = !cfg.Tasks.Any(x => x.AutoOn);   // żadne nie ma - wznów wszystkie; jakieś ma - wstrzymaj wszystkie
                foreach (var x in cfg.Tasks) x.AutoOn = on;
                SaveConfig(); watchersDirty = true; lastEdit = DateTime.MinValue;
                AppendLog(Tr("Automatyka wszystkich zadań ") + (on ? Tr("włączona") : Tr("wstrzymana")));
                OdswiezListeZadan(); loading = true; chkAutomation.IsChecked = Current?.AutoOn == true; loading = false;
            });
            menu.Opening += delegate { miPause.Text = cfg.Tasks.Any(x => x.AutoOn) ? Tr("Wstrzymaj automatykę wszystkich zadań") : Tr("Wznów automatykę wszystkich zadań"); };
            menu.Items.Add(miPause);
            var mini = new System.Windows.Forms.ToolStripMenuItem(); void MiniTekst() => mini.Text = (Velivo.StartZWindows.Zminimalizowany(RunName) ? "✓ " : "    ") + Tr("Uruchamiaj zminimalizowany");   // menu bez marginesu nie rysuje znacznika - ✓ w tekście
            MiniTekst(); menu.Opening += delegate { MiniTekst(); }; mini.Click += delegate { Velivo.StartZWindows.UstawZminimalizowany(RunName, !Velivo.StartZWindows.Zminimalizowany(RunName)); };
            menu.Items.Add(mini);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(Tr("Zamknij program"), null, delegate { reallyExit = true; Close(); }));

            trayIdle = new System.Drawing.Icon(Program.Ikona(), System.Windows.Forms.SystemInformation.SmallIconSize);
            tray = new System.Windows.Forms.NotifyIcon { Icon = trayIdle, Text = "Velivo Echo Sync", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) ShowFromTray(); };
            Velivo.CentrumZasobnik.Podlacz(tray, false);   // menu z Velivo Centrum; ikona zostaje - przez nią idą powiadomienia o decyzjach
            tray.BalloonTipClicked += delegate
            {
                ShowFromTray();
                UstawPodglad(false);
                // czeka decyzja o usunięciach → kliknięcie prowadzi wprost do niej (migawka je pamięta, ręczny przebieg zapyta)
                var z = zadanieZDecyzja; zadanieZDecyzja = null;
                if (z != null && cfg.Tasks.Contains(z) && !busy) StartWork(new List<SyncTask> { z }, true, true, false);
            };
        }

        // animowana ikona przy zegarze: logo z obracającymi się strzałkami
        System.Drawing.Icon trayIdle;
        System.Drawing.Icon[] animFrames;
        int animIndex;
        readonly DispatcherTimer animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        DateTime animStarted;
        bool animStopRequested;
        const int AnimMinMs = 3000;   // krótka synchronizacja też pokaże pełny obrót strzałek

        void StartTrayAnimation()
        {
            if (tray == null) return;
            animStopRequested = false;
            if (animTimer.IsEnabled) return;
            if (animFrames == null)
            {
                int sz = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
                animFrames = Enumerable.Range(0, 24).Select(i => { using (var bmp = Logo.Draw(sz, i / 24f * 180f, true)) return System.Drawing.Icon.FromHandle(bmp.GetHicon()); }).ToArray();
                animTimer.Tick += delegate
                {
                    if (animStopRequested && (DateTime.Now - animStarted).TotalMilliseconds >= AnimMinMs)
                    { animTimer.Stop(); animStopRequested = false; if (trayIdle != null) tray.Icon = trayIdle; return; }
                    animIndex = (animIndex + 1) % animFrames.Length;
                    tray.Icon = animFrames[animIndex];
                };
            }
            animStarted = DateTime.Now;
            animTimer.Start();
        }

        void StopTrayAnimation()
        {
            if (animTimer.IsEnabled) animStopRequested = true;   // zatrzymanie w Tick - po minimalnym czasie animacji
            else if (tray != null && trayIdle != null) tray.Icon = trayIdle;
        }

        void HideToTray() { if (tray == null) return; Hide(); }
        internal void PokazZZewnatrz() { if (!autoMode) ShowFromTray(); }   // drugie uruchomienie programu

        void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        void TrayText(string s)
        {
            if (tray == null) return;
            s = "Velivo Echo Sync – " + s;
            tray.Text = s.Length > 63 ? s.Substring(0, 60) + "..." : s;
        }

        void Dymek(string tytul, string tresc, System.Windows.Forms.ToolTipIcon ik, int ms) { if (tray != null) tray.ShowBalloonTip(ms, tytul, tresc, ik); }

        // ================================================================== automatyka: interwał + wykrywanie zmian

        readonly DispatcherTimer scheduler = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly Dictionary<SyncTask, TaskRuntime> runtimes = new Dictionary<SyncTask, TaskRuntime>();
        List<SyncTask> pending = new List<SyncTask>();
        List<SyncTask> running = new List<SyncTask>();
        // Zadania zgłoszone przez obserwację zmian - tylko dla nich wolno próbować szybkiego, przyrostowego skanu.
        readonly HashSet<SyncTask> pendingFromWatch = new HashSet<SyncTask>();
        bool watchersDirty = true, backgroundBusy;
        DateTime lastEdit = DateTime.MinValue;

        class TaskRuntime
        {
            public SyncTask Task;
            public List<FileSystemWatcher> Watchers = new List<FileSystemWatcher>();
            public string WatchKey = "";
            public DateTime RetryAt = DateTime.MinValue, NextRun = DateTime.MinValue, LastEvent = DateTime.MinValue;
            public DateTime DirtySince = DateTime.MinValue;   // kiedy pojawiła się PIERWSZA nieprzesłana zmiana
            public DateTime IgnoreUntil = DateTime.MinValue, ManualSyncAt = DateTime.MinValue;
            // Inny program bez porządnej obserwacji zmian cofa w kółko te same pliki - blokada czasowo wygasza reakcję, żeby nie kopiować bez końca.
            public DateTime PingPongBackoffUntil = DateTime.MinValue;
            public string WatchLeft = "", WatchRight = "";
            // Wynik ostatniego pełnego skanu obu stron - przy kolejnej reakcji doczytujemy TYLKO zmienione foldery.
            public Dictionary<string, Entry> CachedL, CachedR;
            public readonly HashSet<string> DirtyTop = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public bool FullRescanNeeded = true;   // dopóki nie ma pewnego pełnego obrazu, pamięć skanu jest niezaufana
            public string WatchFailMsg;            // ostatnia przyczyna nieudanej obserwacji (dziennik bez powtórek)
            public DateTime WatchFailLogAt, NextForcedFullScan = DateTime.MinValue;
            public bool Dirty, Running;
        }

        TaskRuntime Rt(SyncTask t)
        {
            if (!runtimes.TryGetValue(t, out var rt)) { rt = new TaskRuntime { Task = t }; runtimes[t] = rt; }
            return rt;
        }

        static int CiszaSekund(SyncTask t) { int s = t.WatchDelaySeconds; return s < 5 ? 5 : s > 300 ? 300 : s; }

        static string NazwaCiszy(int sekund)
        {
            for (int i = 0; i < CZASY_CISZY.Length; i++) if (CZASY_CISZY[i] == sekund) return NAZWY_CISZY[i];
            return sekund < 60 ? sekund + " s" : (sekund / 60) + " min";
        }

        void Enqueue(SyncTask t, string reason, bool fromWatch = false)
        {
            if (pending.Contains(t) || running.Contains(t)) return;
            pending.Add(t);
            if (fromWatch) pendingFromWatch.Add(t);
            AppendLog(Tr("Zaplanowano \"") + t.Name + "\" (" + reason + ")");
            if (!busy) StartPending();
        }

        void StartPending()
        {
            if (busy || pending.Count == 0) return;
            var list = pending;
            pending = new List<SyncTask>();
            var watchOnly = new HashSet<SyncTask>(list.Where(pendingFromWatch.Contains));
            pendingFromWatch.Clear();
            StartWork(list, true, false, false, watchOnly);
        }

        void SchedulerTick()
        {
            DateTime now = DateTime.Now;
            if (watchersDirty && (now - lastEdit).TotalSeconds > 3) { watchersDirty = false; SyncWatchers(); }
            if (!cfg.Tasks.Any(x => x.AutoOn)) { TrayText(busy ? "synchronizacja..." : Tr("automatyka wstrzymana")); return; }

            DateTime? nearest = null;
            foreach (var t in cfg.Tasks.ToList())
            {
                if (!t.Enabled || !t.AutoOn || t.Unsaved || !t.AutoArmed) continue;
                var rt = Rt(t);
                if (t.IntervalMinutes > 0)
                {
                    if (rt.NextRun == DateTime.MinValue) rt.NextRun = now.AddMinutes(t.IntervalMinutes);
                    if (now >= rt.NextRun && !rt.Running) { rt.NextRun = now.AddMinutes(t.IntervalMinutes); Enqueue(t, "co " + t.IntervalMinutes + " min"); }
                    if (nearest == null || rt.NextRun < nearest) nearest = rt.NextRun;
                }
                if (t.WatchChanges && rt.WatchKey.Length > 0)
                {
                    if (rt.Watchers.Count == 0 && now >= rt.RetryAt) CreateWatchers(rt);
                    bool fire = false, ponaglenie = false;
                    int cisza = CiszaSekund(t);
                    bool wPetli = now < rt.PingPongBackoffUntil;   // patrz CheckPingPong – celowo nie reagujemy teraz
                    lock (rt)
                    {
                        if (rt.Dirty && !rt.Running && !wPetli)
                        {
                            // Zwykle czekamy, aż w źródle ucichnie; w folderze, w którym ciągle coś się dzieje, synchronizujemy po trzykrotności czasu ciszy.
                            bool ucichlo = (now - rt.LastEvent).TotalSeconds >= cisza;
                            bool czekaZaDlugo = rt.DirtySince != DateTime.MinValue && (now - rt.DirtySince).TotalSeconds >= cisza * 3;
                            if (ucichlo || czekaZaDlugo) { rt.Dirty = false; rt.DirtySince = DateTime.MinValue; fire = true; ponaglenie = !ucichlo; }
                        }
                    }
                    if (fire) Enqueue(t, ponaglenie ? Tr("wykryto zmiany, w źródle wciąż coś się dzieje - nie czekam dłużej niż ") + NazwaCiszy(cisza * 3)
                                                    : Tr("wykryto zmiany, cisza ") + NazwaCiszy(cisza), fromWatch: true);
                }
            }
            UpdateInfo();
            TrayText(busy ? "synchronizacja..." : nearest.HasValue ? Tr("następna: ") + nearest.Value.ToString("HH:mm") : "bezczynny");
            StartPending();
        }

        void SyncWatchers()
        {
            foreach (var rt in runtimes.Values.ToList())
                if (!cfg.Tasks.Contains(rt.Task)) { DisposeWatchers(rt); runtimes.Remove(rt.Task); }
            foreach (var t in cfg.Tasks)
            {
                var rt = Rt(t);
                string key = cfg.AutomationEnabled && t.AutoOn && t.Enabled && t.WatchChanges && !t.Unsaved && t.AutoArmed
                    ? t.Direction + "|" + t.Left + "|" + t.Right + "|" + t.Excludes + "|" + t.SubFolder + "|" + t.TylkoZawierajace : "";
                if (key != rt.WatchKey)
                {
                    DisposeWatchers(rt);
                    rt.WatchKey = key;
                    rt.RetryAt = DateTime.MinValue;
                    rt.CachedL = null; rt.CachedR = null; rt.DirtyTop.Clear(); rt.FullRescanNeeded = true;   // reguły się zmieniły - stara pamięć skanu nie pasuje
                }
                if (t.IntervalMinutes <= 0) rt.NextRun = DateTime.MinValue;
            }
        }

        void CreateWatchers(TaskRuntime rt)
        {
            var t = rt.Task.Resolved();
            rt.WatchLeft = Engine.Norm(t.Left);
            rt.WatchRight = Engine.Norm(t.Right);
            var paths = new List<string>();
            try
            {
                if (t.Direction != SyncDirection.RightToLeft) paths.Add(Engine.Norm(t.Left));
                if (t.Direction != SyncDirection.LeftToRight) paths.Add(Engine.Norm(t.Right));
                foreach (var p in paths.ToList())
                {
                    if (!Directory.Exists(p))
                    {
                        // brakujący podfolder celu przy dwukierunkowej – obserwuj tylko źródło, powstanie przy synchronizacji
                        if (t.TargetMayBeMissing && t.Direction == SyncDirection.TwoWay && p == Engine.Norm(t.Right)) { paths.Remove(p); continue; }
                        throw new DirectoryNotFoundException(Tr("niedostępny: ") + p);
                    }
                    var w = new FileSystemWatcher(p) { IncludeSubdirectories = true, InternalBufferSize = 64 * 1024, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
                    FileSystemEventHandler h = (s, e) => OnFsEvent(rt, e.FullPath);
                    w.Changed += h; w.Created += h; w.Deleted += h;
                    w.Renamed += (s, e) => OnFsEvent(rt, e.FullPath);
                    w.Error += (s, e) => Ui(() =>
                    {
                        AppendLog(Tr("Obserwator \"") + t.Name + Tr("\" zgłosił błąd (") + e.GetException().Message + Tr(") – ponowne podłączenie za 30 s"));
                        DisposeWatchers(rt);
                        rt.RetryAt = DateTime.Now.AddSeconds(30);
                        // przerwa w obserwacji = nie wiadomo, co umknęło - następny przebieg musi być pełny
                        lock (rt) { if (!rt.Dirty) rt.DirtySince = DateTime.Now; rt.Dirty = true; rt.LastEvent = DateTime.Now; rt.FullRescanNeeded = true; }
                    });
                    w.EnableRaisingEvents = true;
                    rt.Watchers.Add(w);
                }
                rt.WatchFailMsg = null;   // udało się - następna awaria znowu trafi do dziennika od razu
                AppendLog(Tr("Obserwuję zmiany: \"") + t.Name + "\" (" + string.Join(", ", paths) + ")");
                // pełna synchronizacja na start / po ponownym podłączeniu – łapie zmiany z czasu bez obserwacji (pomijana tuż po ręcznej synchronizacji)
                if ((DateTime.Now - rt.ManualSyncAt).TotalSeconds > 60)
                    lock (rt) { if (!rt.Dirty) rt.DirtySince = DateTime.Now; rt.Dirty = true; rt.LastEvent = DateTime.Now; rt.FullRescanNeeded = true; }
            }
            catch (Exception ex)
            {
                DisposeWatchers(rt);
                rt.RetryAt = DateTime.Now.AddSeconds(60);
                rt.FullRescanNeeded = true;
                // odłączony dysk potrafi wisieć godzinami - ta sama przyczyna trafia do dziennika raz, potem najwyżej co godzinę
                if (rt.WatchFailMsg != ex.Message || (DateTime.Now - rt.WatchFailLogAt).TotalMinutes >= 60)
                {
                    rt.WatchFailMsg = ex.Message; rt.WatchFailLogAt = DateTime.Now;
                    AppendLog(Tr("Nie można obserwować \"") + t.Name + "\": " + ex.Message + Tr(" – ponawiam po cichu co 60 s (następny wpis najwcześniej za godzinę)"));
                }
            }
        }

        // segment najwyższego poziomu ścieżki względem obserwowanego korzenia; null = nie wiadomo, która podgałąź (wtedy pełny skan)
        static string TopSegment(string root, string path)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path)) return null;
            if (path.Equals(root, StringComparison.OrdinalIgnoreCase)) return "";
            if (!path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            string rel = path.Substring(root.Length + 1);
            int i = rel.IndexOf('\\');
            return i < 0 ? rel : rel.Substring(0, i);
        }

        static void OnFsEvent(TaskRuntime rt, string path)
        {
            if (path.IndexOf("\\" + Engine.ArchiveDir, StringComparison.OrdinalIgnoreCase) >= 0 || path.EndsWith(".~synctmp", StringComparison.OrdinalIgnoreCase)) return;
            string top = TopSegment(rt.WatchLeft, path) ?? TopSegment(rt.WatchRight, path);
            lock (rt)
            {
                if (rt.Task.Direction == SyncDirection.TwoWay && (rt.Running || DateTime.Now < rt.IgnoreUntil)) return;   // dwukierunkowa: własne zapisy pomijamy
                if (!rt.Dirty) rt.DirtySince = DateTime.Now;
                rt.Dirty = true;
                rt.LastEvent = DateTime.Now;
                if (!string.IsNullOrEmpty(top)) rt.DirtyTop.Add(top); else rt.FullRescanNeeded = true;
            }
        }

        static void DisposeWatchers(TaskRuntime rt)
        {
            foreach (var w in rt.Watchers) try { w.EnableRaisingEvents = false; w.Dispose(); } catch (Exception) { }
            rt.Watchers.Clear();
        }

        // ================================================================== uruchamianie

        // „Synchronizuj” / „Analizuj” = TYLKO zaznaczone zadanie, zgodnie z jego ustawieniami (wszystkie jego cele)
        void StartSelected(bool execute)
        {
            if (editing == null) return;
            if (dirty)
            {
                if (Dlg.Pytaj(this, Tr("Najpierw trzeba zapisać zmiany w zadaniu. Zapisać teraz?"), Tr("Niezapisane zmiany"), new[] { Tr("💾 Zapisz"), Tr("Anuluj") }, 0, 1) != 0) return;
                if (!SaveEditor()) return;
            }
            StartWork(new List<SyncTask> { editing }, execute, true, false);
        }

        void RunAuto()
        {
            var list = string.IsNullOrEmpty(autoTaskName) ? cfg.Tasks.Where(x => x.Enabled).ToList()
                     : cfg.Tasks.Where(x => x.Name.Equals(autoTaskName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (list.Count == 0)
            {
                AppendLog(Tr("Brak zadań do uruchomienia (") + (autoTaskName ?? Tr("wszystkie włączone")) + ").");
                exitCode = 2; reallyExit = true; Close();
                return;
            }
            StartWork(list, true, false, true);
        }

        void SetBusy(bool b, bool background = false)
        {
            busy = b; backgroundBusy = b && background;
            if (b) { StartTrayAnimation(); StartHeaderAnim(); } else { StopTrayAnimation(); StopHeaderAnim(); }
            progress.Animate = b;
            arrow.Praca = b;
            btnPreview.IsEnabled = btnSync.IsEnabled = !b && Current != null;
            btnRunAll.IsEnabled = !b;
            btnCancel.IsEnabled = b;
            UpdateSelectionInfo();
            lstTasks.IsEnabled = !b || background;
            kartaFoldery.IsEnabled = kartaUstawienia.IsEnabled = (!b || background) && Current != null;
            if (b) progress.Value = 0;
            lblSpeed.Text = "";
        }

        // ---------- pasek decyzji (wsuwa się / wysuwa)
        void OdswiezPasekDecyzji()
        {
            int razem = cfg.Tasks.Sum(x => x.CzekaDecyzji), zadan = cfg.Tasks.Count(x => x.CzekaDecyzji > 0);
            btnDecyzjeLista.Content = Tr("❗ Decyzje do podjęcia") + (razem > 0 ? " (" + razem + ")" : "");
            btnDecyzjeLista.Visibility = razem > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (razem > 0) lblDecyzji.Text = Tr("❗ Po drugiej stronie skasowano ") + razem + Tr(" pozycji") + (zadan > 1 ? Tr(" w ") + zadan + Tr(" zadaniach") : "") + Tr(" – czekam na Twoją decyzję: przywrócić czy usunąć też u siebie?");
            panelDecyzji.BeginAnimation(HeightProperty, new DoubleAnimation(razem > 0 ? 50 : 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase() });
            OdswiezListeZadan();
        }

        // jedno wejście do decyzji: pasek, przycisk przy liście, kliknięcie powiadomienia - ręczny przebieg wykryje sprawę jeszcze raz i zapyta
        void OtworzDecyzje()
        {
            var z = cfg.Tasks.FirstOrDefault(x => x.CzekaDecyzji > 0);
            if (z == null) { Dlg.Info(this, Tr("Nie ma teraz żadnych decyzji do podjęcia.")); return; }
            if (busy) { Dlg.Info(this, Tr("Trwa synchronizacja – spróbuj za chwilę.")); return; }
            txtSearchTasks.Text = "";   // zadanie mogło być schowane przez filtr
            Zaznacz(z); LoadEditor();
            StartWork(new List<SyncTask> { z }, true, true, false);
        }

        // ================================================================== synchronizacja

        // kiedy ostatnio zalogowano niedostępność folderów zadania (dziennik bez powtórek)
        readonly ConcurrentDictionary<string, DateTime> niedostepneLog = new ConcurrentDictionary<string, DateTime>();

        void StartWork(List<SyncTask> tasks, bool execute, bool interactive, bool exitAfter, HashSet<SyncTask> watchTriggered = null)
        {
            if (busy || tasks.Count == 0) return;
            bool background = !interactive && !exitAfter;
            if (!background) SaveConfig();
            SetBusy(true, background);
            var snapshots = tasks.Select(x => x.PoCelach()).ToList();   // każde zadanie: główny cel + dodatkowe cele
            running = tasks.ToList();
            OdswiezListeZadan();   // kropka „w trakcie” przy tych zadaniach
            // referencje pobrane w wątku okna - w wątku roboczym wolno już tylko blokować (lock) pojedyncze TaskRuntime
            var taskRuntimes = tasks.Select(x => { var rt = Rt(x); lock (rt) rt.Running = true; return rt; }).ToList();
            engine.Cancel = false;
            engine.Log = s => AppendLog(s);
            string celStatus = "";   // przy kilku celach: „Cel 2 z 3 – …” przed każdym komunikatem postępu
            engine.Status = s => QueueStatus(celStatus + s);
            engine.Progress = v => Ui(() => progress.Value = v);
            engine.Speed = s => Ui(() => lblSpeed.Text = s.Length == 0 ? "" : "⇵ " + s);
            bool multi = tasks.Count > 1 || snapshots.Any(s => s.Count > 1);
            if (!background) { WyczyscPodglad(); UstawPodglad(!execute); }
            TrayText("synchronizacja...");

            var th = new Thread(() =>
            {
                int totalErr = 0;
                var results = new string[snapshots.Count];
                var copiedSets = new HashSet<string>[snapshots.Count];
                var fullActs = new List<SyncAction>[snapshots.Count];   // pełny obraz (z „bez zmian”) do odświeżenia widoku
                for (int ti = 0; ti < snapshots.Count; ti++)
                {
                    var wyniki = new List<string>();
                    for (int ci = 0; ci < snapshots[ti].Count; ci++)
                    {
                        if (results[ti] != null) { wyniki.Add(results[ti]); results[ti] = null; }   // wynik poprzedniego celu
                        var t = snapshots[ti][ci];
                        bool glowny = ci == 0;   // dodatkowe cele: pełny skan, bez pamięci szybkiego skanu
                        celStatus = snapshots[ti].Count > 1 ? Tr("Cel ") + (ci + 1) + " z " + snapshots[ti].Count + " – " : "";
                        // t to KOPIA (Resolved klonuje); stan widoczny dla człowieka trafia na oryginał z cfg.Tasks
                        var oryginal = tasks[ti];
                        var rt = taskRuntimes[ti];
                        if (engine.Cancel) break;

                        // Folder zadania niedostępny (drugi komputer wyłączony, dysk odłączony)? Pomijamy przebieg w CAŁOŚCI -
                        // pusty „cel” wyglądałby jak tysiące skasowanych plików. Dziennik: raz, potem najwyżej co godzinę.
                        {
                            string brak = null;
                            foreach (var sciezka in new[] { oryginal.Direction == SyncDirection.RightToLeft ? oryginal.Right : oryginal.Left, t.CelCfg })
                            {
                                bool jest = false;
                                try { jest = Directory.Exists(Engine.Norm(sciezka)); } catch (Exception) { }
                                if (!jest) { brak = sciezka; break; }
                            }
                            if (brak != null)
                            {
                                if (!niedostepneLog.TryGetValue(t.KluczStanu, out var ost) || (DateTime.Now - ost).TotalMinutes >= 60)
                                {
                                    niedostepneLog[t.KluczStanu] = DateTime.Now;
                                    engine.Log(Tr("Pomijam \"") + t.Name + Tr("\" – folder niedostępny: ") + brak + Tr(" (wyłączony komputer / odłączony dysk). Wrócę, gdy się pojawi."));
                                }
                                continue;
                            }
                            if (niedostepneLog.TryRemove(t.KluczStanu, out _)) engine.Log("\"" + t.Name + Tr("\" – foldery znowu dostępne, synchronizuję."));
                        }
                        var sw = Stopwatch.StartNew();
                        engine.Log("=== " + (execute ? Tr("SYNCHRONIZACJA") : Tr("ANALIZA")) + ": " + t.Name + "  [" + t.Left + "  " +
                                   (t.Direction == SyncDirection.LeftToRight ? "→" : t.Direction == SyncDirection.RightToLeft ? "←" : "⇄") +
                                   "  " + t.Right + "]" + (t.Mirror && t.Direction != SyncDirection.TwoWay ? "  LUSTRO" : ""));
                        try
                        {
                            engine.Migawka = Migawki.Wczytaj(t.KluczStanu);
                            engine.Znikniete = new List<ZnikloPoDrugiejStronie>();

                            // Szybki skan: obserwacja wskazała DOKŁADNIE, które foldery się zmieniły, i jest zaufana pamięć pełnego skanu -
                            // czytamy z dysku tylko te foldery. Każdy inny przypadek = pełny, bezpieczny skan.
                            HashSet<string> onlyTop = null;
                            Dictionary<string, Entry> baseL = null, baseR = null;
                            List<string> pokryteFoldery = null;
                            bool zWatchera = watchTriggered != null && watchTriggered.Contains(oryginal);
                            if (glowny && zWatchera && rt.CachedL != null && rt.CachedR != null && !rt.FullRescanNeeded && DateTime.Now < rt.NextForcedFullScan)
                            {
                                lock (rt) if (rt.DirtyTop.Count > 0) pokryteFoldery = new List<string>(rt.DirtyTop);
                                if (pokryteFoldery != null) { onlyTop = new HashSet<string>(pokryteFoldery, StringComparer.OrdinalIgnoreCase); baseL = rt.CachedL; baseR = rt.CachedR; }
                            }

                            var acts = engine.Analyze(t, onlyTop, baseL, baseR);

                            // świeży obraz do następnego szybkiego skanu; pełny skan czyści całą listę „brudnych” folderów, przyrostowy tylko odświeżone
                            if (glowny && engine.LastLeftScan != null && engine.LastRightScan != null)
                                lock (rt)
                                {
                                    rt.CachedL = engine.LastLeftScan; rt.CachedR = engine.LastRightScan;
                                    if (onlyTop == null) { rt.DirtyTop.Clear(); rt.FullRescanNeeded = false; rt.NextForcedFullScan = DateTime.Now.AddMinutes(30); }
                                    else foreach (var top in pokryteFoldery) rt.DirtyTop.Remove(top);
                                }

                            var tt = t;
                            var znikniete = engine.Znikniete;
                            var actsForUi = acts.ToList();   // kopia DO wyświetlenia - „acts” zmienia się dalej (decyzje), a widok odświeża się asynchronicznie
                            if (glowny) fullActs[ti] = actsForUi;
                            if (!background) Ui(() => ShowActions(tt, actsForUi, multi));
                            engine.Log("  " + Summary(acts));

                            // Coś zniknęło po drugiej stronie, a w migawce było - ktoś to skasował. Bez pytania niczego nie kasujemy ani nie odtwarzamy po cichu.
                            if (znikniete.Count > 0 && execute)
                            {
                                // dopóki człowiek nie zdecyduje, NIE ruszamy tych pozycji - także przy lustrze
                                var czekaja = new HashSet<string>(znikniete.Select(z => z.Rel), StringComparer.OrdinalIgnoreCase);
                                acts.RemoveAll(a => czekaja.Contains(a.Rel) && (a.Type == ActionType.Copy || a.Type == ActionType.CreateDir));
                                ZabezpieczNaCzasDecyzji(t, znikniete, s => engine.Log(s));
                                foreach (var z in znikniete.Take(10)) engine.Log(Tr("  ZNIKNĘŁO PO DRUGIEJ STRONIE: ") + z.Rel + "  (" + z.Opis + ")");
                                if (znikniete.Count > 10) engine.Log("  ... i " + (znikniete.Count - 10) + Tr(" więcej"));

                                // stała decyzja zadania (zapamiętana w oknie decyzji): od razu, bez okna i bez powiadomienia
                                DecyzjaZnikniete stala = null;
                                if (oryginal.StalaDecyzjaZnikniete == "przywroc")
                                { stala = new DecyzjaZnikniete { Przywroc = znikniete.ToList() }; engine.Log(Tr("  Stała decyzja zadania: PRZYWRÓĆ – stosuję bez pytania (") + znikniete.Count + Tr(" pozycji).")); }
                                else if (oryginal.StalaDecyzjaZnikniete == "usun")
                                { stala = new DecyzjaZnikniete { Usun = znikniete.ToList() }; engine.Log(Tr("  Stała decyzja zadania: USUŃ TAKŻE – stosuję bez pytania (") + znikniete.Count + Tr(" pozycji).")); }

                                if (stala == null && !interactive)
                                {
                                    engine.Log(Tr("  Wykryto ") + znikniete.Count + Tr(" usunięć po drugiej stronie - czekam na Twoją decyzję. Kliknij powiadomienie albo „Synchronizuj” przy tym zadaniu."));
                                    int ile = znikniete.Count;
                                    Ui(() =>
                                    {
                                        zadanieZDecyzja = oryginal;
                                        oryginal.CzekaDecyzji = ile;
                                        OdswiezPasekDecyzji();
                                        Dymek(Tr("Velivo Echo Sync – potrzebna decyzja"), Tr("Po drugiej stronie skasowano ") + ile + Tr(" pozycji w zadaniu „") + tt.Name + Tr("”. Kliknij tutaj, żeby zdecydować: przywrócić czy usunąć też u siebie."), System.Windows.Forms.ToolTipIcon.Warning, 15000);
                                    });
                                }
                                else
                                {
                                    DecyzjaZnikniete d = stala;
                                    if (d == null) Dispatcher.Invoke(new Action(() => d = OknoZnikniete(tt, znikniete, oryginal)));

                                    // PRZYWRÓĆ: odtwarzamy tam, gdzie zniknęło - kopiujemy z tej strony, która plik jeszcze ma
                                    foreach (var z in d.Przywroc)
                                    {
                                        if (acts.Any(a => a.Rel == z.Rel && (a.Type == ActionType.Copy || a.Type == ActionType.CreateDir))) continue;
                                        acts.Add(new SyncAction { Type = z.IsDir ? ActionType.CreateDir : ActionType.Copy, ToRight = !z.UsunPoPrawej, Rel = z.Rel, Size = z.Size, Reason = Tr("przywrócone na życzenie"), TaskName = tt.Name });
                                    }
                                    // USUŃ TAKŻE: kasujemy po stronie, która plik jeszcze ma (i wycofujemy kopiowanie tej samej pozycji)
                                    foreach (var z in d.Usun)
                                    {
                                        // bezpiecznik: przy synchronizacji w jedną stronę kasować wolno tylko w CELU, nigdy w źródle
                                        if (tt.Direction != SyncDirection.TwoWay && z.UsunPoPrawej != (tt.Direction == SyncDirection.LeftToRight))
                                        { engine.Log(Tr("  Pominięto (źródło nie jest kasowane): ") + z.Rel); continue; }
                                        acts.RemoveAll(a => a.Rel == z.Rel && (a.Type == ActionType.Copy || a.Type == ActionType.CreateDir));
                                        acts.Add(new SyncAction { Type = ActionType.Delete, ToRight = z.UsunPoPrawej, Rel = z.Rel, Size = z.Size, Reason = Tr("przyjęte usunięcie z drugiej strony"), TaskName = tt.Name, ZawszeDoArchiwum = true });
                                    }
                                    if (d.Przywroc.Count > 0) engine.Log(Tr("  Przywracam ") + d.Przywroc.Count + Tr(" pozycji."));
                                    if (d.Usun.Count > 0) engine.Log(Tr("  Przyjmuję ") + d.Usun.Count + Tr(" usunięć z drugiej strony."));
                                    if (d.Przywroc.Count == 0 && d.Usun.Count == 0) engine.Log(Tr("  Decyzja odłożona - zapytam znowu przy następnej synchronizacji."));
                                    int zostalo = znikniete.Count - d.Przywroc.Count - d.Usun.Count;
                                    if (zostalo == 0) SprzatnijSchowek(t, s => engine.Log(s));   // decyzja podjęta
                                    Ui(() => { oryginal.CzekaDecyzji = zostalo; OdswiezPasekDecyzji(); });
                                }
                            }

                            if (glowny && znikniete.Count == 0 && execute && oryginal.CzekaDecyzji != 0)
                            {
                                int urat = SprzatnijSchowek(t, s => engine.Log(s));
                                if (urat > 0) Ui(() => Dymek(Tr("Velivo Echo Sync – plik uratowany"), urat + Tr(" plik(ów) przetrwało tylko w ") + Engine.PendingDir + Tr(" - ostatnia kopia zniknęła w trakcie decyzji."), System.Windows.Forms.ToolTipIcon.Warning, 15000));
                                Ui(() => { oryginal.CzekaDecyzji = 0; OdswiezPasekDecyzji(); });   // sprawa zamknięta
                            }

                            if (!execute) { engine.Log(Tr("  (analiza – nic nie zmieniono)")); continue; }
                            if (acts.All(a => a.Type == ActionType.Same))
                            {
                                int czeka = znikniete.Count(z => z.DoDecyzji);
                                if (czeka > 0) { engine.Log(Tr("  Poza tym nic do zrobienia – ale ") + czeka + Tr(" usunięć czeka na Twoją decyzję.")); results[ti] = "OK, czeka decyzji: " + czeka; }
                                else
                                {
                                    engine.Log(Tr("  Brak zmian – foldery zsynchronizowane."));
                                    results[ti] = "OK, brak zmian";
                                    SaveHistory(t.KluczStanu, acts);   // historia = aktualny obraz, nie stary „brak w celu”
                                }
                                if (engine.StanPoSynchronizacji != null) Migawki.Zapisz(t.KluczStanu, engine.StanPoSynchronizacji);
                                if (t.ArchiwumDni > 0) try { Archiwum.Sprzataj(t, t.ArchiwumDni, s => engine.Log(s)); } catch (Exception ex) { engine.Log(Tr("  BŁĄD sprzątania archiwum: ") + ex.Message); }
                                continue;
                            }

                            int dels = acts.Count(a => a.Type == ActionType.Delete);
                            if (interactive && dels > 0)
                            {
                                int dr = 1;
                                Dispatcher.Invoke(new Action(() =>
                                {
                                    UstawPodglad(true);
                                    dr = Dlg.Pytaj(this, Tr("Zadanie „") + t.Name + "”\n\n" + Summary(acts) + Tr("\n\nUsuwane pliki: ") +
                                        (t.DeleteMode == DeleteMode.Archive ? Tr("przeniesione do _SyncArchive") : t.DeleteMode == DeleteMode.RecycleBin ? Tr("do Kosza") : Tr("USUNIĘTE TRWALE")) +
                                        Tr("\n\nKontynuować?"), Tr("Potwierdź usuwanie"), new[] { Tr("Kontynuuj"), Tr("Anuluj") }, 1, 1, S.Uwaga);
                                    UstawPodglad(false);
                                }));
                                if (dr != 0) { engine.Log(Tr("  Anulowano przez użytkownika.")); continue; }
                            }

                            engine.Execute(t, acts.Where(a => a.Type != ActionType.Same).ToList(), out int ok, out int err);
                            totalErr += err;
                            int skipped = engine.LastSkipped;
                            engine.Log(Tr("  Zakończono: ") + ok + " OK, " + err + Tr(" błędów") + (skipped > 0 ? Tr(", pominiętych (zmienione w trakcie): ") + skipped : "") + Tr(", czas ") + sw.Elapsed.ToString(@"hh\:mm\:ss"));
                            // obraz PO wykonaniu idzie do historii i na ekran (inaczej „brak po prawej” przy plikach, które są na miejscu);
                            // przy błędach lub pominięciach nie wiadomo, co weszło - zostaje surowy zapis akcji
                            List<SyncAction> obrazPo = null;
                            if (err == 0 && engine.LastSkipped == 0)
                                obrazPo = acts.Select(a => a.Type == ActionType.Same ? a : new SyncAction { Type = a.Type, ToRight = a.ToRight, Rel = a.Rel, Size = a.Size, TaskName = a.TaskName, Reason = Tr("✓ wykonano – ") + a.Reason }).ToList();
                            SaveHistory(t.KluczStanu, obrazPo ?? acts.Where(a => a.Type != ActionType.Same).ToList());
                            if (obrazPo != null && glowny)
                            {
                                fullActs[ti] = obrazPo;
                                if (!background && !multi)   // przy wielu zadaniach drzewa się dokleja - nie mieszamy
                                { var pokaz = obrazPo; Ui(() => { ShowActions(tt, pokaz, false); lblSummary.Text = Tr("WYKONANO: ") + lblSummary.Text; }); }
                            }

                            // pamięć skanu pokazuje stan SPRZED kopiowania - nanosimy wykonane akcje (przy błędach/pominięciach: pełny skan następnym razem)
                            if (glowny) lock (rt)
                            {
                                if (err > 0 || skipped > 0 || rt.CachedL == null || rt.CachedR == null) rt.FullRescanNeeded = true;
                                else foreach (var a in acts)
                                {
                                    var srcMap = a.ToRight ? rt.CachedL : rt.CachedR;
                                    var dstMap = a.ToRight ? rt.CachedR : rt.CachedL;
                                    if (a.Type == ActionType.Copy || a.Type == ActionType.CreateDir)
                                    {
                                        if (srcMap.TryGetValue(a.Rel, out var e)) dstMap[a.Rel] = new Entry { IsDir = e.IsDir, Size = e.Size, Time = e.Time };
                                        else rt.FullRescanNeeded = true;   // akcja spoza skanu (np. przywrócenie) - nie zgadujemy
                                    }
                                    else if (a.Type == ActionType.Delete)
                                    {
                                        dstMap.Remove(a.Rel);
                                        string pref = a.Rel + "\\";
                                        foreach (var k in dstMap.Keys.Where(x => x.StartsWith(pref, StringComparison.OrdinalIgnoreCase)).ToList()) dstMap.Remove(k);
                                    }
                                }
                            }
                            // archiwum rośnie z każdym usunięciem i nadpisaniem - stare paczki znikają po udanym przebiegu (gdy ustawiono czas życia)
                            if (t.ArchiwumDni > 0) try { Archiwum.Sprzataj(t, t.ArchiwumDni, s => engine.Log(s)); } catch (Exception ex) { engine.Log(Tr("  BŁĄD sprzątania archiwum: ") + ex.Message); }
                            results[ti] = err == 0 ? "OK, zmian: " + ok + (skipped > 0 ? " (pominięto " + skipped + ")" : "") : "błędów: " + err + " z " + (ok + err);

                            // migawka nowego stanu - dopiero po niej program odróżnia „ktoś to skasował” od „to jest nowe”
                            if (engine.StanPoSynchronizacji != null)
                            {
                                var stan = new HashSet<string>(engine.StanPoSynchronizacji, StringComparer.OrdinalIgnoreCase);
                                foreach (var a in acts) if (a.Type == ActionType.Delete) stan.Remove(a.Rel);
                                Migawki.Zapisz(t.KluczStanu, stan);
                            }
                            if (glowny) copiedSets[ti] = new HashSet<string>(acts.Where(a => a.Type == ActionType.Copy).Select(a => (a.ToRight ? ">" : "<") + a.Rel), StringComparer.OrdinalIgnoreCase);
                        }
                        catch (OperationCanceledException) { engine.Log("  PRZERWANO."); totalErr++; results[ti] = "przerwano"; }
                        catch (Exception ex) { engine.Log(Tr("  BŁĄD: ") + ex.Message); totalErr++; results[ti] = "BŁĄD: " + ex.Message; if (glowny) lock (rt) rt.FullRescanNeeded = true; }
                    }
                    if (results[ti] != null) wyniki.Add(results[ti]);
                    results[ti] = Zlacz(wyniki, snapshots[ti].Count);
                }

                Ui(() =>
                {
                    for (int ti = 0; ti < tasks.Count; ti++) if (execute && copiedSets[ti] != null) CheckPingPong(tasks[ti], copiedSets[ti]);
                    bool changedCfg = false;
                    for (int ti = 0; ti < tasks.Count; ti++)
                    {
                        if (!execute || results[ti] == null) continue;
                        tasks[ti].LastSyncAt = DateTime.Now;
                        tasks[ti].LastSyncResult = results[ti].Length > 120 ? results[ti].Substring(0, 120) + "..." : results[ti];
                        changedCfg = true;
                        if (results[ti].StartsWith("OK")) tasks[ti].LastSuccessAt = DateTime.Now;
                        if (background && !results[ti].StartsWith("OK, brak zmian")) OznaczMigniecie(tasks[ti]);

                        // pierwsza ręczna synchronizacja uzbraja automatykę (potwierdza kierunek i foldery); pojedynczy plik nie do skopiowania tego nie podważa
                        bool porownanieDoszlo = results[ti].StartsWith("OK") || results[ti].StartsWith("błędów");
                        if (!background && !porownanieDoszlo && !tasks[ti].AutoArmed && (tasks[ti].IntervalMinutes > 0 || tasks[ti].WatchChanges))
                            AppendLog(Tr("Automatyka zadania \"") + tasks[ti].Name + Tr("\" NIE została uruchomiona – synchronizacja nie doszła do skutku (") + WynikTr(results[ti]) + Tr("). Popraw foldery i kliknij „Synchronizuj” jeszcze raz."));
                        if (!background && porownanieDoszlo && !tasks[ti].AutoArmed)
                        {
                            tasks[ti].AutoArmed = true;
                            Rt(tasks[ti]).ManualSyncAt = DateTime.Now;
                            watchersDirty = true; lastEdit = DateTime.MinValue;
                            if (tasks[ti].IntervalMinutes > 0 || tasks[ti].WatchChanges)
                                AppendLog(Tr("Automatyka zadania \"") + tasks[ti].Name + Tr("\" została uruchomiona.") + (results[ti].StartsWith("OK") ? "" : Tr("  (mimo ") + WynikTr(results[ti]) + Tr(" – te pliki spróbuje skopiować przy następnej zmianie)")));
                        }
                    }
                    if (changedCfg) { SaveConfig(); UpdateInfo(); }
                    // po synchronizacji w tle odśwież widok, jeśli oglądasz to zadanie - pełnym obrazem (z „bez zmian”), nie zapisaną historią
                    if (background && execute && editing != null && tasks.Contains(editing) && results.Any(r => r != null && r.StartsWith("OK, zmian")))
                    {
                        int idx = tasks.IndexOf(editing);
                        if (idx >= 0 && fullActs[idx] != null) ShowActions(editing, fullActs[idx], false); else ShowHistory(editing);
                    }
                    if (!background && execute && tasks.Count == 1 && results[0] == "OK, brak zmian") lblSummary.Text = Tr("Brak nowych zmian – foldery są zsynchronizowane.   ") + lblSummary.Text;
                    foreach (var t in tasks)
                    {
                        var rt = Rt(t);
                        lock (rt) { rt.Running = false; rt.IgnoreUntil = DateTime.Now.AddSeconds(3); }
                        if (t.IntervalMinutes > 0 && execute) rt.NextRun = DateTime.Now.AddMinutes(t.IntervalMinutes);
                    }
                    running.Clear();
                    OdswiezListeZadan();   // kropka „w trakcie” znika
                    if (background && totalErr > 0) Dymek("Velivo Echo Sync", Tr("Synchronizacja zakończona z błędami – kliknij, aby zobaczyć dziennik."), System.Windows.Forms.ToolTipIcon.Warning, 5000);
                    SetBusy(false);
                    progress.Value = execute ? 1000 : 0;
                    SetStatus(engine.Cancel ? Tr("Przerwano.") : totalErr > 0 ? Tr("Zakończono z błędami – zobacz Dziennik.") : Tr("Zakończono pomyślnie."));
                    if (exitAfter) { exitCode = totalErr > 0 ? 1 : 0; reallyExit = true; Close(); }
                    else Dispatcher.BeginInvoke(new Action(StartPending));
                });
            }) { IsBackground = true };
            th.Start();
        }

        // wynik zadania z kilkoma celami: najpierw problem (błąd, przerwanie, decyzja), potem zmiany, na końcu „brak zmian”
        // wynik zadania zostaje po polsku w danych (porównania), na ekranie – w języku programu
        internal static string WynikTr(string r)
        {
            if (!En || string.IsNullOrEmpty(r)) return r;
            foreach (var (pl, en) in new[] { ("OK, brak zmian", "OK, no changes"), ("OK, czeka decyzji: ", "OK, waiting for decision: "), ("OK, zmian: ", "OK, changes: "), ("błędów: ", "errors: "), (" (pominięto ", " (skipped "), (" (celów: ", " (targets: "), (", pominięto: ", ", skipped: "), ("przerwano", "stopped"), ("BŁĄD: ", "ERROR: ") })
                r = r.Replace(pl, en);
            return r.Replace(" z ", " of ");
        }

        static string Zlacz(List<string> w, int celow)
        {
            if (w.Count == 0) return null;
            if (celow <= 1) return w[0];
            string zly = w.FirstOrDefault(x => !x.StartsWith("OK"));
            string zm = w.FirstOrDefault(x => !x.StartsWith("OK, brak zmian"));
            return (zly ?? zm ?? w[0]) + " (celów: " + celow + (w.Count < celow ? ", pominięto: " + (celow - w.Count) : "") + ")";
        }

        // ---------- „ping-pong”: te same pliki kopiowane w każdej synchronizacji, bo inny program (np. na drugim komputerze) cofa je do starszej wersji
        class PingPongState { public HashSet<string> Last; public int Streak; public DateTime LastRun, Warned; }
        readonly Dictionary<SyncTask, PingPongState> pingPong = new Dictionary<SyncTask, PingPongState>();

        void CheckPingPong(SyncTask t, HashSet<string> copied)
        {
            if (!pingPong.TryGetValue(t, out var st)) { st = new PingPongState(); pingPong[t] = st; }
            var now = DateTime.Now;
            var prev = st.Last;
            int common = copied.Count == 0 || prev == null ? 0 : copied.Count(k => prev.Contains(k));
            bool repeated = common >= 3 && common >= copied.Count / 2 && (now - st.LastRun).TotalMinutes < 30;
            st.Streak = repeated ? st.Streak + 1 : 0;
            st.Last = copied; st.LastRun = now;
            var rt = Rt(t);
            if (st.Streak < 2) { rt.PingPongBackoffUntil = DateTime.MinValue; return; }
            // z każdym potwierdzeniem pętli przerwa rośnie, aż drugi program przestanie nadpisywać albo człowiek zsynchronizuje ręcznie
            int minut = Math.Min(30, 2 * st.Streak);
            rt.PingPongBackoffUntil = now.AddMinutes(minut);
            if ((now - st.Warned).TotalHours < 1) return;   // ostrzeżenie najwyżej raz na godzinę
            st.Warned = now;
            var example = copied.Where(k => prev.Contains(k)).Take(3).Select(k => (k[0] == '>' ? "→ " : "← ") + k.Substring(1)).ToList();
            AppendLog(Tr("⚠ UWAGA \"") + t.Name + Tr("\": te same pliki (") + common + Tr(") są kopiowane w każdej synchronizacji. Zwykle oznacza to, że po drugiej stronie działa inny program ") +
                      Tr("(własny mechanizm zapisu/synchronizacji bez porządnej obserwacji zmian), który co chwilę nadpisuje te pliki starszą wersją. Reakcja na zmiany w tym zadaniu jest teraz ") +
                      Tr("wygaszona na ") + minut + Tr(" min, żeby nie kopiować bez końca – „Synchronizuj” ręcznie zadziała normalnie. Przykłady: ") + string.Join("; ", example));
            Dymek(Tr("Velivo Echo Sync – zapętlona synchronizacja"), "„" + t.Name + "”: " + common + Tr(" plików jest kopiowanych w kółko – inny program cofa zmiany. Automatyka zwolni tempo. Szczegóły w Dzienniku."), System.Windows.Forms.ToolTipIcon.Warning, 8000);
        }

        // ================================================================== zamykanie

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!reallyExit && !autoMode && tray != null)
            {
                e.Cancel = true;
                HideToTray();
                if (!trayHintShown) { trayHintShown = true; Dymek("Velivo Echo Sync", Tr("Program działa dalej w tle. Zamkniesz go z menu ikony przy zegarze."), System.Windows.Forms.ToolTipIcon.Info, 3000); }
                return;
            }
            if (busy && !autoMode)
            {
                if (IsVisible == false) Show();
                if (Dlg.Pytaj(this, Tr("Trwa synchronizacja. Przerwać i zamknąć?"), Tr("Zamknij"), new[] { Tr("Przerwij i zamknij"), Tr("Anuluj") }, 1, 1) != 0) { e.Cancel = true; reallyExit = false; return; }
                engine.Cancel = true;
            }
            scheduler.Stop(); animTimer.Stop(); logoTimer.Stop();
            foreach (var rt in runtimes.Values) DisposeWatchers(rt);
            foreach (var w in wykresy) w.Dispose();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (!autoMode) SaveConfig();
            logTimer.Stop();
            FlushLog();
            logFile?.Dispose();
            Program.KodWyjscia = exitCode;
            Application.Current.Shutdown(exitCode);
        }
    }
}
