using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Velivo
{
    // okno i zasobnik programu Velivo Audio Balance for Windows
    sealed class AbMain : IDisposable
    {
        static readonly string SetFile = Path.Combine(App.DataDir, "ustawienia.json");
        Dictionary<string, string> set = new Dictionary<string, string>();
        internal AbEngine Eng => eng;
        // 🎚 ustawienia na start (właściciel 2026-11-22, zrzut okna): cały dźwięk Windows przez Audio Balance; korektor płaski (bez zmian);
        // reszta (Auto, Normalnie, dialogi wył., 0,2 s, cel Auto, kompresor „Film / kino”) to dotychczasowe wartości domyślne
        static readonly Dictionary<string, string> Domyslne = new Dictionary<string, string> { ["kieruj"] = "1" };
        internal string Get(string k) => set.TryGetValue(k, out var v) ? v : Domyslne.TryGetValue(k, out var d) ? d : null;
        internal void Put(string k, string v) { set[k] = v; try { Directory.CreateDirectory(App.DataDir); File.WriteAllText(SetFile, JsonSerializer.Serialize(set)); } catch (Exception ex) { App.LogError(ex); } }

        readonly AbEngine eng = new AbEngine();
        Window win; System.Windows.Forms.NotifyIcon tray; DispatcherTimer tm; EventWaitHandle showEv;
        static readonly Brush Bg = Velivo.VelivoTlo.Tlo(), Fg = new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xF0)), Dim = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xB4)),
            BtnBg = new SolidColorBrush(Color.FromRgb(0x24, 0x27, 0x34)), Acc = new SolidColorBrush(Color.FromRgb(0x7C, 0x5C, 0xFF)), Ok = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)), Bad = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));

        internal static void SignalShow() { try { using var ev = EventWaitHandle.OpenExisting("VelivoAudioBalance.Pokaz"); ev.Set(); } catch (Exception) { } }

        public AbMain(bool hidden)
        {
            try { if (File.Exists(SetFile)) set = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SetFile)) ?? set; } catch (Exception ex) { App.LogError(ex); }
            try { File.Delete(StopFlag); } catch (Exception) { }
            Apply();
            BuildWindow(); widget = new AbWidget(this); BuildTray();
            if (Get("widzet") == "1") widget.Show();   // widżet wraca na pulpit po ponownym uruchomieniu
            showEv = new EventWaitHandle(false, EventResetMode.AutoReset, "VelivoAudioBalance.Pokaz");
            new Thread(() => { while (showEv != null) { try { if (showEv.WaitOne(1000)) win.Dispatcher.BeginInvoke(new Action(Show)); } catch (Exception) { return; } } }) { IsBackground = true }.Start();
            eng.Stopped += () => win.Dispatcher.BeginInvoke(new Action(() => { Status(); retryAt = DateTime.UtcNow.AddSeconds(3); }));
            if (Get("wlaczony") != "0") StartEngine();
            if ((!AbEngine.FiltrZainstalowany() || FiltrDoWpiecia()) && Get("filtr-odmowa") != "1" && FiltrInstalator != null) FiltrWlacz();   // 🎚 samo: filtr Velivo (zgoda w oknie Windows - wybór użytkownika)
            if (!hidden || !eng.Running) Show();
        }

        DateTime retryAt = DateTime.MaxValue;
        // 🎚 filtr Velivo: instalator filtra (z prawami administratora) wpina go we wszystkie prawdziwe wyjścia; po wpięciu Audio Balance bierze dźwięk z filtra
        static string FiltrInstalator => new[] { Path.Combine(AppContext.BaseDirectory, "VelivoApoInstalator.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo", "APO", "VelivoApoInstalator.exe") }.FirstOrDefault(File.Exists);
        // 🎚 nowa wersja filtra obok programu (po aktualizacji) albo filtr jeszcze nic nie zapisał - wpięcie od nowa samo, raz na wersję
        static string FiltrObok => Path.Combine(AppContext.BaseDirectory, "VelivoApo.dll");
        string FiltrZnak() { try { return File.GetLastWriteTimeUtc(FiltrObok).Ticks.ToString(); } catch (Exception) { return ""; } }
        bool FiltrDoWpiecia()
        {
            try
            {
                if (!File.Exists(FiltrObok)) return false;
                var pf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo", "APO", "VelivoApo.dll");
                if (!File.Exists(pf) || !File.ReadAllBytes(pf).SequenceEqual(File.ReadAllBytes(FiltrObok))) return true;
                var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "APO", "filtr.log");
                return !File.Exists(log) && Get("filtr-proba") != FiltrZnak();
            }
            catch (Exception) { return false; }
        }
        void FiltrWlacz()
        {
            var f = FiltrInstalator; Put("filtr-proba", FiltrZnak());
            if (f == null) { status.Text = L.T("● Brak instalatora filtra Velivo (VelivoApoInstalator.exe) – zainstaluj Velivo Audio Balance z filtrem"); status.Foreground = Bad; return; }
            try
            {
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "--wszystkie") { UseShellExecute = true, Verb = "runas" });
                status.Text = L.T("● Wpinam filtr Velivo…"); status.Foreground = Dim;
                System.Threading.Tasks.Task.Run(() => p?.WaitForExit()).ContinueWith(_ => win.Dispatcher.BeginInvoke(new Action(() => { Put("filtr-odmowa", ""); StartEngine(); })));
            }
            catch (Exception) { Put("filtr-odmowa", "1"); Status(); status.Text = L.T("● Filtr Velivo nie został włączony (odmowa w oknie Windows) – możesz go włączyć przyciskiem niżej"); status.Foreground = Dim; }
        }
        void StartEngine()
        {
            eng.Start(Get("wyjscie"));
            // wybór „cały dźwięk przez Audio Balance” zapamiętany: po zamknięciu programu / aktualizacji / restarcie Windows wraca do głośników - przy starcie kierujemy z powrotem
            if (eng.Running && !eng.Filtr && Get("kieruj") == "1") try { var cin = AbEngine.CableInputId(); var (did, _) = AbEngine.DefaultOutput(); if (cin != null && did != cin) { if (did != null) Put("poprzednie", did); DefaultDevice.Set(cin); UpdateDefBtn(true); } } catch (Exception ex) { App.LogError(ex); }
            Status();
        }

        // ustawienia → silnik
        internal void Toast(string t) { status.Text = t; status.Foreground = Ok; }
        // okienko z polem tekstowym (nazwa ustawienia) - nad oknem, z którego wywołane
        internal string Ask(string text, string def, Window owner)
        {
            var w = new Window { Title = "Velivo Audio Balance", Owner = owner ?? win, Topmost = (owner ?? win)?.Topmost == true, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var p = new StackPanel { Margin = new Thickness(14), MinWidth = 300 }; p.Children.Add(T(text));
            var tb = new TextBox { Text = def ?? "", Margin = new Thickness(0, 4, 0, 10) }; p.Children.Add(tb);
            string res = null; var bw = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            bw.Children.Add(Mk("OK", () => { res = tb.Text; w.Close(); })); bw.Children.Add(Mk(L.T("Anuluj"), () => w.Close())); p.Children.Add(bw);
            w.Content = p; w.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); }; w.ShowDialog(); return res;
        }
        double[] EqDb() { var c = (Get("eq-db") ?? "").Split(','); var g = new double[10]; for (int i = 0; i < 10 && i < c.Length; i++) double.TryParse(c[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g[i]); return g; }
        // 🎛 korektor 10 pasm (jak w Velivo): włącznik, suwaki ±12 dB, presety
        FrameworkElement EqPanel()
        {
            var p = new StackPanel();
            var on = new CheckBox { Style = AbStyl.Sw, IsChecked = Get("eq") == "1", ToolTip = L.T("Korektor włączony") };
            on.Click += (s, e) => { Put("eq", on.IsChecked == true ? "1" : "0"); eng.Proc.EqOn = on.IsChecked == true; }; p.Children.Add(Head(L.T("🎛 Korektor (EQ)"), on));
            var grid = new Grid(); var cur = EqDb(); var sl = new Slider[10];
            for (int i = 0; i < 10; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                double fq = AbProcessor.EqFreq[i]; var sp = new StackPanel();
                sl[i] = new Slider { Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, Value = cur[i], Height = 84, HorizontalAlignment = HorizontalAlignment.Center, TickFrequency = 1, IsSnapToTickEnabled = true, ToolTip = fq + " Hz" };
                var vt = T(cur[i].ToString("+0;-0;0"), 10, Fg); vt.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(vt); var sli = sl[i]; sli.ValueChanged += (s2, e2) => vt.Text = sli.Value.ToString("+0;-0;0");
                sp.Children.Add(sl[i]); var lab = T(fq >= 1000 ? (fq / 1000) + "k" : fq.ToString(), 10, Dim); lab.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(lab);
                Grid.SetColumn(sp, i); grid.Children.Add(sp);
                sl[i].ValueChanged += (s, e) => { var g = sl.Select(x => x.Value).ToArray(); eng.Proc.SetEq(g); Put("eq-db", string.Join(",", g.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)))); };
            }
            p.Children.Add(grid);
            var pr = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var (nm, g) in new[] { (L.T("Płasko"), new double[10]), (L.T("Dialogi"), new double[] { -4, -3, -1, 0, 2, 4, 4, 2, 0, -1 }), (L.T("Bas"), new double[] { 6, 5, 3, 1, 0, 0, 0, 0, 0, 0 }), (L.T("Muzyka"), new double[] { 3, 2, 0, -1, -1, 0, 1, 2, 3, 3 }) })
            { var gg = g; pr.Children.Add(Mk(nm, () => { for (int i = 0; i < 10; i++) sl[i].Value = gg[i]; })); }
            p.Children.Add(pr); return p;
        }
        // 🎵 poprawianie własnych plików (dla muzyka): WAV / MP3 / FLAC / M4A → „(Audio Balance).wav” 32-bit 48 kHz, te same ustawienia co dźwięk Windows
        Window filesWin; AbOdsluch od; Dictionary<string, string> lastSnap; readonly Stack<Dictionary<string, string>> hist = new Stack<Dictionary<string, string>>(); bool undoing;
        void ShowFiles()
        {   // 🎵 osobne okno (właściciel): poprawianie plików niezależnie od okna podglądu
            if (filesWin != null) { filesWin.Show(); filesWin.Activate(); return; }
            filesWin = new Window { Title = L.T("Velivo Audio Balance – popraw pliki"), Width = Math.Min(1100, SystemParameters.WorkArea.Width - 60), SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize, Background = Bg, Foreground = Fg, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI"), Icon = win.Icon };
            filesWin.Resources.MergedDictionaries.Add(AbStyl.Res);
            var c = Card(FilePanel()); c.Margin = new Thickness(14); filesWin.Content = c;
            filesWin.Closed += (s, e) => { filesWin = null; od?.Dispose(); od = null; }; filesWin.Show();
        }
        FrameworkElement FilePanel()
        {
            var p = new StackPanel(); var st = T(L.T("Wynik: plik „nazwa (Audio Balance).wav” obok oryginału – WAV 32-bit, 48 kHz, bez strat. Te same ustawienia co wyżej (bez wtyczek VST3)."), 11, Dim);
            Button b = null, dirB = null; bool busy = false;
            b = Mk(L.T("📂 Wybierz pliki (dźwięk i wideo)…"), async () =>
            {
                if (busy) return;
                var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = L.T("Dźwięk i wideo") + "|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.wma;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.3gp|*.*|*.*" };
                if (Directory.Exists(Get("plik-z") ?? "")) dlg.InitialDirectory = Get("plik-z");   // ostatni folder z utworami
                if (dlg.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-z", Path.GetDirectoryName(dlg.FileNames[0]));
                busy = true; string lastOut = null; int ok = 0;
                // 💾 gdzie zapisać: jeden utwór - okno „Zapisz jako” (nazwa i miejsce), kilka - folder; ostatnie miejsce zapamiętane
                string outDir = Get("plik-do"); string single = null;
                if (dlg.FileNames.Length == 1)
                {
                    var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(dlg.FileNames[0]), InitialDirectory = Directory.Exists(outDir ?? "") ? outDir : Path.GetDirectoryName(dlg.FileNames[0]) };
                    if (sd.ShowDialog(filesWin ?? win) != true) { busy = false; return; }
                    single = sd.FileName; Put("plik-do", Path.GetDirectoryName(single)); DirTxt();
                }
                foreach (var f in dlg.FileNames)
                {
                    var name = Path.GetFileName(f);
                    var dst = single ?? Path.Combine(Directory.Exists(outDir ?? "") ? outDir : Path.GetDirectoryName(f), AbPlik.DefaultName(f));
                    try { lastOut = await AbPlik.Process(f, dst, Configure, x => win.Dispatcher.BeginInvoke(new Action(() => st.Text = "⏳ " + name + "  " + (int)(x * 100) + " %"))); ok++; }
                    catch (Exception ex) { App.LogError(ex); st.Text = "✖ " + name + ": " + ex.Message; st.Foreground = Bad; }
                }
                busy = false;
                if (ok > 0) { st.Text = L.T("✔ Gotowe: ") + ok + " / " + dlg.FileNames.Length; st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + lastOut + "\""); } catch (Exception) { } }
            }, L.T("Poprawia wybrane utwory tymi samymi ustawieniami co dźwięk Windows i zapisuje obok oryginału."));
            // 🎧 słuchasz → podoba się → 💾 eksport (właściciel): utwór gra przez Audio Balance z bieżącymi ustawieniami, eksport zapisuje dokładnie to brzmienie
            p.Children.Add(Head(L.T("🎧 Odsłuch i eksport")));
            var nameT = T(L.T("Otwórz utwór, posłuchaj i zmieniaj ustawienia w głównym oknie – słyszysz od razu. Gdy brzmi dobrze: Eksportuj."), 11, Dim);
            var fala = new AbFala { Margin = new Thickness(0, 6, 0, 4) }; var tt = T("", 11, Dim);   // 〰 fala jak w Audacity
            fala.Seek = t => { if (od != null) { od.Pos = TimeSpan.FromSeconds(t); fala.SetPlay(t); } };
            Button play = null, exp = null, undo = null;
            var open = Mk(L.T("📂 Otwórz utwór lub film…"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Dźwięk i wideo") + "|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.wma;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.3gp|*.*|*.*" };
                if (Directory.Exists(Get("plik-z") ?? "")) d.InitialDirectory = Get("plik-z");
                if (d.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-z", Path.GetDirectoryName(d.FileName));
                od?.Dispose(); od = null;
                try { od = new AbOdsluch(d.FileName); fala.Load(d.FileName); lastSnap = SoundKeys.ToDictionary(k => k, k => Get(k)); hist.Clear(); undo.IsEnabled = false; od.Toggle(); nameT.Text = "🎵 " + Path.GetFileName(d.FileName); nameT.Foreground = Fg; play.IsEnabled = exp.IsEnabled = true; }
                catch (Exception ex) { App.LogError(ex); nameT.Text = "✖ " + ex.Message; nameT.Foreground = Bad; }
                if (!eng.Running || GetText(defBtn)?.StartsWith("▶") == true) nameT.Text += L.T("  (uwaga: Windows nie gra przez Audio Balance – słyszysz bez poprawek, eksport i tak je zastosuje)");
            });
            play = Mk("⏯", () => od?.Toggle(), L.T("Odtwarzaj / pauza")); play.IsEnabled = false;
            var stop = Mk("⏹", () => od?.Stop(), L.T("Stop"));
            exp = Mk(L.T("💾 Eksportuj…"), async () =>
            {
                if (od == null || busy) return; var src = od.File;
                var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(src), InitialDirectory = Directory.Exists(Get("plik-do") ?? "") ? Get("plik-do") : Path.GetDirectoryName(src) };
                if (sd.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-do", Path.GetDirectoryName(sd.FileName)); DirTxt(); busy = true;
                try { var o2 = await AbPlik.Process(src, sd.FileName, Configure, x => win.Dispatcher.BeginInvoke(new Action(() => st.Text = "⏳ " + L.T("Eksport ") + (int)(x * 100) + " %"))); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(o2); st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + o2 + "\""); } catch (Exception) { } }
                catch (Exception ex) { App.LogError(ex); st.Text = "✖ " + ex.Message; st.Foreground = Bad; }
                busy = false;
            }, L.T("Zapisuje utwór z bieżącymi poprawkami do WAV 32-bit, 48 kHz (wybierasz nazwę i miejsce).")); exp.IsEnabled = false;
            // 🅰🅱 oryginał / po poprawkach (jak porównanie w Audacity) i ↺ cofnięcie ustawień do chwili otwarcia utworu; plik źródłowy nigdy nie jest zmieniany
            Button ab = null; ab = Mk(L.T("🅰🅱 Oryginał"), () => { ToggleBypass(); SetText(ab, eng.Proc.Bypass ? L.T("🅰🅱 Słyszysz ORYGINAŁ") : L.T("🅰🅱 Oryginał")); ab.Background = eng.Proc.Bypass ? Bad : BtnBg; },
                L.T("Przełącza: oryginał bez poprawek ↔ po poprawkach (porównanie)."));
            // ↶ cofanie krok po kroku (jak Ctrl+Z w Audacity): każda zmiana ustawień w czasie odsłuchu trafia na stos, „Cofnij” wraca do poprzedniej
            undo = Mk(L.T("↶ Cofnij"), () =>
            {
                if (hist.Count == 0) return; var prev = hist.Pop(); undoing = true;
                foreach (var kv in prev) { if (kv.Value == null) set.Remove(kv.Key); else Put(kv.Key, kv.Value); }
                lastSnap = prev; Apply(); undoing = false;
                st.Text = L.T("↶ Cofnięto do poprzednich ustawień (zostało kroków: ") + hist.Count + ")"; st.Foreground = Ok; undo.IsEnabled = hist.Count > 0;
            }, L.T("Cofa ostatnią zmianę ustawień (krok po kroku, także Ctrl+Z). Oryginalny plik nigdy nie jest zmieniany – eksport to zawsze nowy plik.")); undo.IsEnabled = false;
            (filesWin ?? win).PreviewKeyDown += (s2, e2) => { if (e2.Key == System.Windows.Input.Key.Z && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control) { undo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); e2.Handled = true; } };
            // ⏺ eksport na żywo: utwór od początku przez Audio Balance (z wtyczkami VST3 i wszystkimi zmianami w trakcie), nagranie dokładnie tego, co słychać, do końca utworu
            Button live = null; live = Mk(L.T("⏺ Eksport na żywo (z VST)…"), () =>
            {
                if (od == null) return;
                if (eng.Rec != null) { var r0 = eng.Rec; eng.Rec = null; r0.Dispose(); od.Stop(); SetText(live, L.T("⏺ Eksport na żywo (z VST)…")); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(r0.Path); st.Foreground = Ok; return; }
                if (!eng.Running) { st.Text = L.T("Najpierw musi działać dźwięk (Windows gra przez Audio Balance)"); st.Foreground = Bad; return; }
                var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(od.File), InitialDirectory = Directory.Exists(Get("plik-do") ?? "") ? Get("plik-do") : Path.GetDirectoryName(od.File) };
                if (sd.ShowDialog(filesWin ?? win) != true) return; Put("plik-do", Path.GetDirectoryName(sd.FileName)); DirTxt();
                if (od.Playing) od.Toggle(); od.Pos = TimeSpan.Zero;
                eng.Rec = new AbRecorder(Path.GetDirectoryName(sd.FileName), sd.FileName); od.HookEnd(); var me = od;
                me.Ended += () => win.Dispatcher.BeginInvoke(new Action(() => { if (eng.Rec != null && od == me) { var r1 = eng.Rec; eng.Rec = null; r1.Dispose(); SetText(live, L.T("⏺ Eksport na żywo (z VST)…")); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(r1.Path); st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r1.Path + "\""); } catch (Exception) { } } }));
                od.Toggle(); SetText(live, L.T("⏹ Zatrzymaj eksport")); st.Text = L.T("⏺ Eksport na żywo – gra od początku; zmiany ustawień i wtyczek słychać i zapisują się. Inne dźwięki Windows też się nagrają – wycisz je."); st.Foreground = Ok;
            }, L.T("Gra utwór od początku przez Audio Balance z wtyczkami VST3 i zapisuje dokładnie to, co słyszysz (trwa tyle, co utwór)."));
            var prow = new WrapPanel(); prow.Children.Add(open); prow.Children.Add(play); prow.Children.Add(stop); prow.Children.Add(ab); prow.Children.Add(undo); prow.Children.Add(exp); prow.Children.Add(live);
            p.Children.Add(nameT); p.Children.Add(prow); p.Children.Add(fala); p.Children.Add(tt);
            var ptm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            ptm.Tick += (s2, e2) => {
                if (lastSnap != null && !undoing) { var now = SoundKeys.ToDictionary(k => k, k => Get(k)); if (now.Any(kv => lastSnap[kv.Key] != kv.Value)) { hist.Push(lastSnap); lastSnap = now; undo.IsEnabled = true; } }   // zmiana ustawień → krok do cofnięcia
                if (od == null) return; fala.SetPlay(od.Pos.TotalSeconds); tt.Text = od.Pos.ToString(@"m\:ss") + " / " + od.Len.ToString(@"m\:ss"); };
            ptm.Start(); p.Unloaded += (s2, e2) => { ptm.Stop(); od?.Dispose(); od = null; };
            p.Children.Add(new Border { Height = 1, Background = Dim, Opacity = 0.3, Margin = new Thickness(0, 10, 0, 10) });
            p.Children.Add(Head(L.T("🎵 Wiele plików naraz"), b)); p.Children.Add(st);
            // 📁 gdzie zapisywać (zapamiętane) i 💾 ustawienia poprawek do pliku na dysku (własne zestawy, przenoszenie na inny komputer)
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            void DirTxt() { var d = Get("plik-do"); SetText(dirB, "📁 " + (Directory.Exists(d ?? "") ? L.T("Zapisuj do: ") + d : L.T("Zapisuj obok oryginału"))); }
            dirB = Mk("", () =>
            {
                var fd = new Microsoft.Win32.OpenFolderDialog { Title = L.T("Folder na poprawione utwory") };
                if (Directory.Exists(Get("plik-do") ?? "")) fd.InitialDirectory = Get("plik-do");
                if (fd.ShowDialog(filesWin ?? win) == true) Put("plik-do", fd.FolderName); else if (MessageBox.Show(filesWin ?? win, L.T("Zapisywać obok oryginału?"), "Velivo Audio Balance", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Put("plik-do", "");
                DirTxt();
            }, L.T("Folder na poprawione utwory – zapamiętany. Bez wyboru: obok oryginału.")); DirTxt(); row.Children.Add(dirB);
            row.Children.Add(Mk(L.T("💾 Zapisz ustawienia…"), SaveSettingsFile, L.T("Zapisuje wszystkie poprawki dźwięku (wyrównanie, kompresor, korektor, dialogi, cel) do pliku na dysku.")));
            row.Children.Add(Mk(L.T("📂 Wczytaj ustawienia…"), LoadSettingsFile, L.T("Wczytuje zapisany zestaw poprawek z pliku.")));
            p.Children.Add(row);
            return p;
        }
        static readonly string[] SoundKeys = { "profil", "sila", "dialogi", "cel", "eq", "eq-db", "cichy", "cichy-db", "cichy-prog", "cichy-zrodla", "kompresor", "kompresor-nazwa", "kompresor-wlasne" };
        void SaveSettingsFile()
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = L.T("Ustawienia Audio Balance") + "|*.vab.json", FileName = L.T("Moje poprawki") + ".vab.json" };
            if (Directory.Exists(Get("ust-dir") ?? "")) d.InitialDirectory = Get("ust-dir");
            if (d.ShowDialog(filesWin ?? win) != true) return;
            try { var o = SoundKeys.Where(k => Get(k) != null).ToDictionary(k => k, k => Get(k)); File.WriteAllText(d.FileName, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true })); Put("ust-dir", Path.GetDirectoryName(d.FileName)); Toast(L.T("✔ Zapisano: ") + Path.GetFileName(d.FileName)); }
            catch (Exception ex) { App.LogError(ex); Toast(ex.Message); }
        }
        void LoadSettingsFile()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Ustawienia Audio Balance") + "|*.vab.json|*.*|*.*" };
            if (Directory.Exists(Get("ust-dir") ?? "")) d.InitialDirectory = Get("ust-dir");
            if (d.ShowDialog(filesWin ?? win) != true) return;
            try
            {
                var o = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(d.FileName));
                foreach (var k in SoundKeys) if (o.TryGetValue(k, out var v)) Put(k, v);
                Put("ust-dir", Path.GetDirectoryName(d.FileName)); Apply();
                MessageBox.Show(filesWin ?? win, L.T("Wczytano. Okno odświeży suwaki po ponownym otwarciu programu – dźwięk już działa z nowymi ustawieniami."), "Velivo Audio Balance");
            }
            catch (Exception ex) { App.LogError(ex); Toast(ex.Message); }
        }
        // 🔈 bardzo ciche nagrania (makieta zatwierdzona): włącznik, suwak dodatkowego podbicia ponad limit wyrównania LUFS, ile teraz
        TextBlock quietNow, quietLvl; string lekOutShown; CheckBox quietSrc; string quietShown = "\0";
        FrameworkElement QuietPanel()
        {
            var p = new StackPanel();
            var on = new CheckBox { Style = AbStyl.Sw, IsChecked = Get("cichy") == "1", ToolTip = L.T("Wszędzie – dla każdego programu (domyślnie wyłączone)") };
            on.Click += (s, e) => { Put("cichy", on.IsChecked == true ? "1" : "0"); eng.Proc.QuietOn = MainWindow.AbQuietGlobal || MainWindow.AbQuietFor(MainWindow.AbQuietSrc); };
            p.Children.Add(Head(L.T("🔈 Bardzo ciche nagrania"), on));
            p.Children.Add(T(L.T("Podciąga skrajnie cicho nagrane filmy do normalnej głośności – razem z wyrównaniem LUFS. Działa tylko, gdy całe nagranie jest dużo ciszej niż cel; limiter pilnuje szczytów."), 11, Dim));
            var g = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = L.T("Dodatkowe podbicie"), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center });
            double v0 = double.TryParse(Get("cichy-db"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var q) ? Math.Min(12, q) : 12;
            var sl = new Slider { Minimum = 0, Maximum = 12, Value = v0, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(sl, 1);
            var val = new TextBlock { Text = L.T("do +") + v0.ToString("0") + " dB", Foreground = Fg, VerticalAlignment = VerticalAlignment.Center };
            var pill = new Border { Background = BtnBg, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 12, 0), Child = val }; Grid.SetColumn(pill, 2);
            quietNow = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0xD3, 0xC6)), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, MinWidth = 92, ToolTip = L.T("Ile program teraz dodaje ponad zwykłe wyrównanie. „mniej – szum”: nagranie ma szum tła – podbija tylko tyle, żeby szum został niesłyszalny.") }; Grid.SetColumn(quietNow, 3);
            sl.ValueChanged += (s, e) => { val.Text = L.T("do +") + sl.Value.ToString("0") + " dB"; Put("cichy-db", sl.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); Apply(); };
            g.Children.Add(sl); g.Children.Add(pill); g.Children.Add(quietNow); p.Children.Add(g);
            // próg: od jakiego poziomu całe nagranie jest „bardzo ciche” (właściciel: np. −46 / −50 dB)
            var g2 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); g2.ColumnDefinitions.Add(new ColumnDefinition()); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g2.Children.Add(new TextBlock { Text = L.T("Bardzo ciche, gdy"), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Nagranie (poziom z ostatnich ok. 30 s) cichsze niż ten próg dostaje dodatkowe podbicie. Wyżej = częściej, niżej = tylko skrajnie ciche.") });
            double b0 = double.TryParse(Get("cichy-prog"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qb) ? qb : -35;
            var sl2 = new Slider { Minimum = -60, Maximum = -25, Value = b0, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(sl2, 1);
            var val2 = new TextBlock { Text = L.T("poniżej ") + b0.ToString("0") + " LUFS", Foreground = Fg, VerticalAlignment = VerticalAlignment.Center };
            var pill2 = new Border { Background = BtnBg, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 12, 0), Child = val2 }; Grid.SetColumn(pill2, 2);
            quietLvl = new TextBlock { Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, MinWidth = 92, ToolTip = L.T("Zmierzony poziom tego, co teraz gra (ostatnie ok. 30 s)") }; Grid.SetColumn(quietLvl, 3);
            sl2.ValueChanged += (s, e) => { val2.Text = L.T("poniżej ") + sl2.Value.ToString("0") + " LUFS"; Put("cichy-prog", sl2.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); Apply(); };
            g2.Children.Add(sl2); g2.Children.Add(pill2); g2.Children.Add(quietLvl); p.Children.Add(g2);
            quietSrc = new CheckBox { Foreground = Fg, Margin = new Thickness(0, 6, 0, 0), ToolTip = L.T("Zapamiętane tylko dla tego programu – włączy się samo, gdy znów zagra.") };
            quietSrc.Click += (s, e) => MainWindow.AbQuietSet(MainWindow.AbQuietSrc, quietSrc.IsChecked == true); p.Children.Add(quietSrc);
            return p;
        }
        void Apply()
        {
            eng.Latency = int.TryParse(Get("opoznienie"), out var lat) ? lat : 1;
            Configure(eng.Proc);
            eng.Proc.Bypass = Get("obejscie") == "1";
        }
        // te same ustawienia dla dowolnego procesora (dźwięk Windows albo poprawiany plik)
        internal void Configure(AbProcessor p)
        {
            p.Profile = AbProfile.ByName(Get("profil") ?? "auto", Get("sila") ?? "normal");
            p.Target = float.TryParse(Get("cel"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : 0f;
            p.Dialog = int.TryParse(Get("dialogi"), out var d) ? d : 0;
            p.Volume = 1; p.CeilingDb = -1; p.FilmLong = false;   // dźwięk Windows jak kanał TV - poziom z ostatnich ok. 30 s (zmiana programu, reklamy)
            p.EqOn = Get("eq") == "1"; p.SetEq(EqDb());
            p.QuietOn = Get("cichy") == "1" || MainWindow.AbQuietFor(MainWindow.AbQuietSrc); p.QuietMaxDb = double.TryParse(Get("cichy-db"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qd) ? Math.Min(12, qd) : 12;
            p.QuietBelow = double.TryParse(Get("cichy-prog"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qp) ? qp : -35;
            var pre = Get("kompresor"); p.Pre.Params = string.IsNullOrWhiteSpace(pre) ? DynParams.ForSila(Get("sila") ?? "normal", true) : DynParams.Load(pre);   // bez MainWindow - przy starcie okna panelu jeszcze nie ma
        }

        TextBlock cableTxt, filtrTxt;
        TextBlock status, velivoTxt; AbLive live; ComboBox outBox; Border setupBox; Button defBtn;
        // własny wygląd przycisku: tekst zawsze czytelny (zwykły szablon Windows robi biały przycisk po najechaniu)
        static readonly ControlTemplate BtnTpl = MkTpl();
        static ControlTemplate MkTpl()
        {
            var t = new ControlTemplate(typeof(Button)); var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp); t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82, "bd")); t.Triggers.Add(hov);
            var pr = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true }; pr.Setters.Add(new Setter(UIElement.OpacityProperty, 0.65, "bd")); t.Triggers.Add(pr);
            var dis = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; dis.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4, "bd")); t.Triggers.Add(dis);
            return t;
        }
        Button Mk(string text, Action a, string tip = null) { var b = new Button { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Fg }, Template = BtnTpl, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(12, 6, 12, 6), Background = BtnBg, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip }; b.Click += (s, e) => a(); return b; }
        static void SetText(Button b, string t) { if (b.Content is TextBlock tb) tb.Text = t; }
        static string GetText(Button b) => (b.Content as TextBlock)?.Text;
        Border Card(UIElement c) => new Border { Background = Card2, CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10), Child = c };
        static readonly Brush Card2 = new SolidColorBrush(Color.FromRgb(0x1B, 0x1E, 0x2A));
        TextBlock T(string s, double size = 12, Brush c = null, bool bold = false) => new TextBlock { Text = s, FontSize = size, Foreground = c ?? Fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
        // wybór jako jeden pasek z podświetloną opcją (makieta)
        Grid Choice(string label, (string key, string text, string tip)[] items, Func<string> cur, Action<string> pick)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = label, Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var seg = new StackPanel { Orientation = Orientation.Horizontal }; var box = new Border { Background = Seg, CornerRadius = new CornerRadius(8), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left, Child = seg };
            Grid.SetColumn(box, 1); g.Children.Add(box);
            var bs = new List<(Button b, string k)>();
            void Mark() { foreach (var (b, k) in bs) b.Background = k == cur() ? Acc : Brushes.Transparent; }
            foreach (var (k, t, tip) in items) { var kk = k; var b = Mk(t, () => { pick(kk); Mark(); }, tip); b.Margin = new Thickness(0); b.Padding = new Thickness(9, 4, 9, 4); bs.Add((b, kk)); seg.Children.Add(b); }
            Mark(); return g;
        }
        static readonly Brush Seg = new SolidColorBrush(Color.FromRgb(0x22, 0x26, 0x34));
        Grid Head(string text, UIElement right = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 10) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = text, Foreground = Fg, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (right is FrameworkElement r) { r.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(r, 1); g.Children.Add(r); }
            return g;
        }

        void BuildWindow()
        {
            win = new Window { Title = "Velivo Audio Balance for Windows 1.22 By MichAel", Width = Math.Min(1280, SystemParameters.WorkArea.Width - 40), MinWidth = 1000, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanResize, Background = Bg, Foreground = Fg, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI") };
            win.Resources.MergedDictionaries.Add(AbStyl.Res);
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/audiobalance.ico")); } catch (Exception) { }
            var root = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
            // górny pasek w jednej linii: nazwa, stan, głośniki, przełącznik „cały dźwięk przez Audio Balance”, zasobnik
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = true };
            var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            try { title.Children.Add(new Image { Source = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/audiobalance.ico")), Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0) }); } catch (Exception) { }
            title.Children.Add(new TextBlock { Text = "Velivo Audio Balance", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Fg, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            DockPanel.SetDock(title, Dock.Left); top.Children.Add(title);
            var rightTop = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            outBox = new ComboBox { Width = 230, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Głośniki / słuchawki (tu trafia poprawiony dźwięk)") };
            outBox.SelectionChanged += (s, e) => { if (outBox.SelectedItem is ComboBoxItem it && (string)it.Tag != Get("wyjscie")) { Put("wyjscie", (string)it.Tag); StartEngine(); } };
            defBtn = Mk("", ToggleDefault); defBtn.Margin = new Thickness(0, 0, 8, 0);
            rightTop.Children.Add(outBox); rightTop.Children.Add(defBtn);
            recBtn = Mk(L.T("⏺ Nagrywaj"), ToggleRec, L.T("Nagrywa dźwięk po poprawkach do pliku WAV najwyższej jakości (32-bit, 48 kHz, stereo) w folderze Muzyka\\Velivo Audio Balance.")); recBtn.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(recBtn);
            var fb = Mk(L.T("🎵 Popraw pliki…"), ShowFiles, L.T("Osobne okno: poprawianie Twoich utworów (WAV, MP3, FLAC, M4A) i zapis na dysk.")); fb.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(fb);
            var wg = Mk(L.T("📌 Widżet"), () => widget.Toggle(), L.T("Mały widżet z animowanymi słupkami na pulpicie (wł./wył.).")); wg.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(wg);
            var tr = Mk(L.T("Do zasobnika"), () => win.Hide()); tr.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(tr);
            var ex = Mk(L.T("Zakończ"), Exit, L.T("Zamyka program; jeśli CABLE jest domyślny, Windows wraca do Twoich głośników.")); ex.Margin = new Thickness(0); rightTop.Children.Add(ex);
            DockPanel.SetDock(rightTop, Dock.Right); top.Children.Add(rightTop);
            status = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MinWidth = 90, Margin = new Thickness(0, 0, 12, 0) };
            top.Children.Add(status);
            root.Children.Add(top);
            velivoTxt = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0xD3, 0xC6)), FontSize = 12, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed }; root.Children.Add(velivoTxt);
            filtrTxt = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D)), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = L.T("Kliknij: wepnij filtr Velivo od nowa we wszystkie głośniki i słuchawki (jedno „Tak” w Windows, bez restartu)") }; root.Children.Add(filtrTxt);   // 🎚 stan filtra w całości (nagłówek jest ucinany)
            filtrTxt.MouseLeftButtonUp += (s2, e2) => FiltrWlacz();   // alarm z czynnością: kliknięcie wpina filtr od nowa
            // kreator: brak VB-Audio Virtual Cable
            var sp = new StackPanel();
            // 🎚 domyślnie i samo: filtr Velivo (bez kabla); VB-CABLE - wybór użytkownika
            sp.Children.Add(T(L.T("🎚 Zalecane: filtr Velivo – wpina się w Twoje głośniki i słuchawki, cały dźwięk Windows przechodzi przez Audio Balance bez wirtualnego kabla i bez przełączania urządzeń. Gdy Audio Balance jest wyłączone, dźwięk gra bez zmian (nigdy cisza)."), 12));
            var fw = new WrapPanel(); fw.Children.Add(Mk(L.T("🎚 Włącz filtr Velivo (zalecane)"), () => FiltrWlacz(), L.T("Wpina filtr Velivo we wszystkie głośniki i słuchawki. Windows zapyta raz o zgodę administratora.")));
            sp.Children.Add(fw);
            cableTxt = T("", 11, Ok); sp.Children.Add(cableTxt);
            setupBox = new Border { Background = BtnBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10), Child = sp };
            root.Children.Add(setupBox);
            // dwie kolumny (makieta): lewa – podgląd, pod nim ustawienia i korektor obok siebie; prawa – kompresor, pod nim wtyczki VST3
            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition()); cols.ColumnDefinitions.Add(new ColumnDefinition());
            live = new AbLive(eng, Fg, Dim);
            var c1 = Card(live.Root); c1.Margin = new Thickness(0, 0, 0, 10);
            var sets = new StackPanel(); sets.Children.Add(Head(L.T("⚙ Ustawienia")));
            sets.Children.Add(Choice(L.T("Wyrównywanie"), new[] { ("off", L.T("Wył."), (string)null), ("auto", "Auto", L.T("Wyrównywanie odczuwalnej głośności.")), ("limit", L.T("Tylko szczyty"), L.T("Tylko ograniczanie głośnych szczytów.")) },
                () => Get("profil") ?? "auto", v => { Put("profil", v); Apply(); }));
            sets.Children.Add(Choice(L.T("Siła wyrównania"), new[] { ("light", L.T("Lekko"), L.T("Wyrównuje głośność delikatnie – zostaje więcej naturalnej dynamiki.")), ("normal", L.T("Normalnie"), L.T("Wyrównuje głośność w zwykłym stopniu (zalecane).")), ("strong", L.T("Noc"), L.T("Wyrównuje głośność najmocniej – cichy szept i głośny wybuch prawie tak samo głośne.")) }, () => Get("sila") ?? "normal", v => { Put("sila", v); MainWindow.AbSilaKompresor(v); Apply(); }));   // tryb ustawia też kompresor
            sets.Children.Add(Choice(L.T("Wyraźne dialogi"), new[] { ("0", L.T("Wył."), (string)null), ("1", L.T("Średnio"), L.T("Mowa średnio podbita, gdy przykrywa ją muzyka lub efekty.")), ("2", L.T("Mocno"), L.T("Mowa mocno podbita, gdy przykrywa ją muzyka lub efekty.")) }, () => Get("dialogi") ?? "0", v => { Put("dialogi", v); Apply(); }));
            sets.Children.Add(Choice(L.T("Opóźnienie"), new[] { ("0", "0,1 s", L.T("Do filmów i gier. Na słabszym komputerze może pykać.")), ("1", "0,2 s", (string)null), ("2", "0,35 s", L.T("Najwięcej zapasu – bez pyknięć, dźwięk trochę później.")) },
                () => Get("opoznienie") ?? "1", v => { Put("opoznienie", v); eng.Latency = int.Parse(v); StartEngine(); }));
            var tgt = new ComboBox { ToolTip = L.T("Poziom docelowy – do jakiej głośności wyrównywać.") };
            foreach (var v in new float[] { 0, -14, -16, -18, -20, -23, -24 }) tgt.Items.Add(new ComboBoxItem { Content = v == 0 ? L.T("Auto (zalecane)") : v.ToString("0") + " LUFS", Tag = v });
            var cur = Get("cel") ?? "0"; tgt.SelectedItem = tgt.Items.Cast<ComboBoxItem>().FirstOrDefault(i => ((float)i.Tag).ToString(System.Globalization.CultureInfo.InvariantCulture) == cur) ?? tgt.Items[0];
            tgt.SelectionChanged += (s, e) => { if (tgt.SelectedItem is ComboBoxItem it) { Put("cel", ((float)it.Tag).ToString(System.Globalization.CultureInfo.InvariantCulture)); Apply(); } };
            { var g = new Grid { Margin = new Thickness(0, 0, 0, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) }); g.ColumnDefinitions.Add(new ColumnDefinition());
              g.Children.Add(new TextBlock { Text = L.T("Cel (LUFS)"), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center }); Grid.SetColumn(tgt, 1); g.Children.Add(tgt); sets.Children.Add(g); }
            var byp = new CheckBox { Content = L.T("Bez przetwarzania"), Foreground = Fg, IsChecked = Get("obejscie") == "1", Margin = new Thickness(0, 0, 16, 0), ToolTip = L.T("Dźwięk bez zmian – do porównania.") };
            byp.Click += (s, e) => { Put("obejscie", byp.IsChecked == true ? "1" : "0"); Apply(); };
            var auto = new CheckBox { Content = L.T("Start z Windows"), Foreground = Fg, IsChecked = Autostart, ToolTip = L.T("Uruchamiaj razem z Windows (w zasobniku)") };
            auto.Click += (s, e) => Autostart = auto.IsChecked == true;
            var chk = new WrapPanel { Margin = new Thickness(104, 2, 0, 0) }; chk.Children.Add(byp); chk.Children.Add(auto); sets.Children.Add(chk);
            var lower = new Grid(); lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); lower.ColumnDefinitions.Add(new ColumnDefinition());
            var c2 = Card(sets); c2.Margin = new Thickness(0, 0, 10, 0); var c4 = Card(EqPanel()); c4.Margin = new Thickness(0); Grid.SetColumn(c4, 1);
            lower.Children.Add(c2); lower.Children.Add(c4);
            var left = new StackPanel { Margin = new Thickness(0, 0, 10, 0) }; left.Children.Add(c1); left.Children.Add(lower);
            { var qc = Card(QuietPanel()); qc.Margin = new Thickness(0, 10, 0, 0); left.Children.Add(qc); } cols.Children.Add(left);
            // 🎚 kompresor wstępny i 🎛 VST3 z Velivo (ten sam kod)
            MainWindow.Host = this; MainWindow.AbPreNoSrc = false; MainWindow.AbPreApps = true; var mw = new MainWindow();   // własne ustawienia kompresora dla programu, który gra (jak filmy i kanały w Velivo)
            var comp = new StackPanel(); var cp = mw.AbPrePanel(Fg, Dim, (t, a2) => Mk(t, a2));
            if (cp is Expander exq) { exq.Header = new TextBlock { Text = L.T("🎚 Kompresor wstępny"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Fg }; }
            comp.Children.Add(cp);
            var vst = new StackPanel(); vst.Children.Add(Head(L.T("🎛 Wtyczki VST3"))); vst.Children.Add(mw.VstPanel(win, Fg, Dim, (t, a2) => Mk(t, a2)));
            var right = new StackPanel(); var c3 = Card(comp); c3.Margin = new Thickness(0, 0, 0, 10); right.Children.Add(c3); var c5 = Card(vst); c5.Margin = new Thickness(0); right.Children.Add(c5);
            Grid.SetColumn(right, 1); cols.Children.Add(right);
            void Fill() { double free = right.ActualHeight - (left.ActualHeight - live.Extra); if (Math.Abs(free - live.Extra) > 2) live.Extra = free; }   // kolumny równej wysokości - bez pustego miejsca na dole
            right.SizeChanged += (s3, e3) => Fill(); left.SizeChanged += (s3, e3) => Fill();
            root.Children.Add(cols);
            win.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 40 };
            // po pierwszym ułożeniu stała wysokość: przy SizeToContent każda zmiana liczby na wskaźnikach przeliczała układ całego okna (zacięcia przy przesuwaniu)
            win.ContentRendered += (s, e) => { if (win.SizeToContent != SizeToContent.Manual) { var h = win.ActualHeight; win.SizeToContent = SizeToContent.Manual; win.Height = h; } };
            win.Closing += (s, e) => { if (!exiting) { e.Cancel = true; win.Hide(); } };   // ✕ = do zasobnika (dźwięk dalej przetwarzany)
            tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };   // 10×/s - ikona w zasobniku płynnie (jak w Velivo)
            tm.Tick += (s, e) => Tick(); tm.Start();
            FillOutputs(); Status();
        }

        void FillOutputs()
        {
            var sel = Get("wyjscie"); outBox.Items.Clear();
            foreach (var (id, name) in AbEngine.Outputs()) outBox.Items.Add(new ComboBoxItem { Content = name, Tag = id });
            outBox.SelectedItem = outBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == sel) ?? (outBox.Items.Count > 0 ? outBox.Items[0] : null);
        }

        void Tick()
        {
            widget?.Tick();
            if (eng.Rec is { } rr && recBtn != null) SetText(recBtn, "⏹ " + TimeSpan.FromSeconds(rr.Frames / (double)AbProcessor.Fs).ToString(@"h\:mm\:ss"));   // czas nagrania
            if (!eng.Running && DateTime.UtcNow > retryAt && Get("wlaczony") != "0") { retryAt = DateTime.MaxValue; StartEngine(); }   // urządzenie wróciło / zmiana w Windows
            { var ic = AbIcon.Frame(eng.Running && !eng.Shown.Bypass ? eng.Proc.Out.Momentary : eng.Running && ReferenceEquals(eng.Shown, eng.MonProc) ? eng.MonProc.Out.Momentary : double.NegativeInfinity); if (tray != null && !ReferenceEquals(tray.Icon, ic)) try { tray.Icon = ic; } catch (Exception) { } }   // animowane słupki w zasobniku
            if (quietSrc != null && quietShown != MainWindow.AbQuietSrc) { quietShown = MainWindow.AbQuietSrc; var q0 = quietShown; quietSrc.IsEnabled = q0 != null; quietSrc.Content = q0 == null ? L.T("📌 Zapamiętaj dla programu (nic nie gra)") : L.T("📌 Zawsze dla: ") + q0; quietSrc.IsChecked = MainWindow.AbQuietFor(q0); }
            if (quietNow != null && win.IsVisible) { var qn = eng.Running && eng.Proc.QuietOn && eng.Proc.Raw.ShortTerm > -69 ? eng.Proc.QuietNow : 0; var qt = !eng.Proc.QuietOn ? L.T("wyłączone") : L.T("teraz: +") + qn.ToString("0") + " dB" + (eng.Proc.QuietOn && eng.Proc.QuietNoise ? L.T(" (mniej – szum)") : ""); if (quietNow.Text != qt) quietNow.Text = qt; } if (quietLvl != null && win.IsVisible) { var lv = eng.Proc.QuietLevel; var lt = eng.Running && lv > -70 ? L.T("nagranie: ") + lv.ToString("0") + " LUFS" : ""; if (quietLvl.Text != lt) quietLvl.Text = lt; }
            UpdateDefBtn();   // także w zasobniku - znak „przetwarzam” dla Velivo (urządzenia sprawdzane w tle, co 2 s)
        }

        void Status()
        {
            bool cable = eng.Filtr || AbEngine.FiltrZainstalowany();   // 🎚 tylko filtr Velivo (bez VB-CABLE - decyzja właściciela)
            setupBox.Visibility = cable ? Visibility.Collapsed : Visibility.Visible;
            if (!cable) { status.Text = L.T("● Filtr Velivo nie jest włączony – kliknij „Włącz filtr Velivo” (niżej)"); status.Foreground = Bad; }
            else if (eng.Running && eng.Filtr) { status.Text = "● " + eng.FiltrStan; status.ToolTip = status.Text; status.Foreground = eng.FiltrStan.StartsWith("✅") ? Ok : Dim; }
            else if (eng.Running) { status.Text = L.T("● Działa"); status.ToolTip = L.T("● Działa → ") + eng.OutputName; status.Foreground = Ok; }   // krótko - głośniki widać w polu obok
            else { status.Text = L.T("● Zatrzymany") + (eng.Error == "output" ? L.T(" – nie znaleziono głośników") : eng.Error != null && eng.Error != "cable" ? " – " + eng.Error : Get("wlaczony") == "0" ? "" : L.T(" – ponawiam za chwilę")) + L.T(" (szczegóły: katalog „Poważne błędy” Velivo)"); status.Foreground = Bad; }
            UpdateDefBtn();
            if (tray != null) tray.Text = eng.Running ? "Velivo Audio Balance for Windows – " + L.T("działa") : "Velivo Audio Balance for Windows – " + L.T("zatrzymany");
        }

        // Windows musi grać na „CABLE Input” - wtedy cały dźwięk przechodzi przez Audio Balance
        volatile string cinC, didC, dnameC; volatile bool devBusy, velivoOn; volatile string appNow; string appCand; int appCandN; Mutex busyMx; int delayShown = -1; DateTime devAt = DateTime.MinValue;
        // 🔒 strażnik: „Cały dźwięk przez Audio Balance” włączone, a Windows przełączył się na inne wyjście (ręcznie, słuchawki, inny program) -
        // wybrane urządzenie staje się wyjściem Audio Balance, a Windows wraca na VB-Cable: nic nie gra z pominięciem programu
        static readonly string StopFlag = Path.Combine(App.DataDir, "aktualizacja.flag");   // znak od „--aktualizacja” / „--przywroc”: działający program nie zawraca Windows na kabel
        void Pilnuj()
        {
            try
            {
                if (Get("kieruj") != "1" || !eng.Running || eng.Filtr || AbEngine.FiltrZainstalowany()) return;   // 🎚 filtr Velivo - żadnego przestawiania Windows na kabel
                try { if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(StopFlag)).TotalSeconds < 120) return; } catch (Exception) { }   // trwa aktualizacja / odinstalowanie - głośniki zostają
                var cable = AbEngine.CableInputId(); var (chosen, name) = AbEngine.DefaultOutput();
                if (cable == null || chosen == null || chosen == cable) return;
                if (Get("wyjscie") != chosen) { Put("wyjscie", chosen); StartEngine(); FillOutputs(); }   // słuchawki / głośniki wybrane w Windows = tam gra Audio Balance
                DefaultDevice.Set(cable); UpdateDefBtn(true);
                App.LogInfo("Strażnik: Windows przełączył dźwięk na „" + name + "” – wraca przez Audio Balance (wyjście programu: " + name + ")");
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        void UpdateDefBtn(bool fresh = false)
        {
            // urządzenia Windows sprawdzane najwyżej co 2 s (wcześniej 10×/s w wątku okna - program „chodził wolno”)
            if (fresh) { devAt = DateTime.UtcNow; cinC = AbEngine.CableInputId(); (didC, dnameC) = AbEngine.DefaultOutput(); }
            else if (!devBusy && (DateTime.UtcNow - devAt).TotalSeconds >= 2)
            {   // pytanie Windows o urządzenia trwa długo - w tle, okno i słupki się nie zatrzymują (było co 2 s w wątku okna)
                devAt = DateTime.UtcNow; devBusy = true;
                // program zmienia się dopiero, gdy gra najgłośniej ~8 s - dwa programy naraz nie przełączają ustawień co 2 s (falowanie)
                System.Threading.Tasks.Task.Run(() => { try { var c = AbEngine.CableInputId(); var (d, n) = AbEngine.DefaultOutput(); cinC = c; didC = d; dnameC = n; if (c != null && d != null && d != c && eng.Running && Get("kieruj") == "1") win.Dispatcher.BeginInvoke(new Action(Pilnuj)); velivoOn = VelivoRunning(); var gra = c ?? (eng.Filtr ? d : null); if (gra != null) { var app = AbEngine.PlayingApp(gra); if (app != null && app != appNow) { if (app == appCand) appCandN++; else { appCand = app; appCandN = 1; } if (appCandN >= 4) { App.LogInfo("Program, który gra: " + (appNow ?? "–") + " → " + app + " (ustawienia kompresora tego programu)"); appNow = app; win.Dispatcher.BeginInvoke(new Action(() => MainWindow.AbPreApplyFor(app, false))); } } else appCandN = 0; } } catch (Exception ex) { App.LogError(ex); } finally { devBusy = false; } });
            }
            var cin = cinC; var did = didC; var dname = dnameC;
            defBtn.Visibility = cin == null ? Visibility.Collapsed : Visibility.Visible;
            bool on = eng.Filtr ? eng.Running : cin != null && did == cin;   // 🎚 filtr Velivo: cały dźwięk Windows (także film w Velivo) zawsze przez ten program
            eng.Monitor(!on && eng.Running && cin != null && did != null ? did : null);   // 👁 Windows gra prosto na głośniki - podgląd pokazuje ten dźwięk (bez przetwarzania)
            // znak dla Velivo: gdy cały dźwięk Windows idzie przez ten program, Audio Balance w Velivo się wyłącza (nie poprawia drugi raz)
            bool proc = on && eng.Running && !eng.Proc.Bypass;   // „Bez przetwarzania” - Velivo może wtedy poprawiać sam
            if (proc && busyMx == null) busyMx = new Mutex(true, "VelivoAudioBalance.Przetwarza");
            if (proc && eng.DelayMs != delayShown) { delayShown = eng.DelayMs; try { File.WriteAllText(Path.Combine(App.DataDir, "opoznienie-ms.txt"), delayShown.ToString()); } catch (Exception ex) { App.LogError(ex); } }   // dla Velivo: obraz równo z dźwiękiem
            // 🗣 dla lektora Velivo: na jakie urządzenie gra ten program i jaka głośność Windows (kabel) - Velivo gra lektora prosto tam, z pominięciem kabla (ten program widzi sam film)
            if (proc) { var lw = (eng.OutputName ?? "") + "\t" + eng.PostT.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); if (lw != lekOutShown) { lekOutShown = lw; try { File.WriteAllText(Path.Combine(App.DataDir, "lektor-wyjscie.txt"), lw); } catch (Exception ex) { App.LogError(ex); } } }
            else if (!proc && busyMx != null) { try { busyMx.ReleaseMutex(); } catch (Exception) { } busyMx.Dispose(); busyMx = null; }
            var txt = on ? L.T("✔ Cały dźwięk przez Audio Balance") : L.T("▶ Kieruj dźwięk Windows przez Audio Balance");
            defBtn.ToolTip = on ? L.T("Kliknij, aby Windows znów grał prosto na głośniki.") : L.T("VB-Cable staje się urządzeniem domyślnym – cały dźwięk Windows przechodzi przez Audio Balance.");
            if (GetText(defBtn) != txt) { SetText(defBtn, txt); defBtn.Background = on ? BtnBg : Acc; }
            defBtn.Visibility = eng.Filtr ? Visibility.Collapsed : Visibility.Visible;   // 🎚 przy filtrze Velivo nie ma czego przełączać (przycisk był tylko dla VB-CABLE)
            { var vt = velivoOn ? (proc ? L.T("🔗 Velivo Audio Balance wykryte – czeka, a ten program poprawia cały dźwięk (przeglądarka Velivo, odtwarzacz, inne programy); filmy w odtwarzaczu Velivo zgrane z obrazem, wskaźniki widać też w Velivo") : L.T("🔗 Velivo Audio Balance wykryte – poprawia dźwięk odtwarzacza Velivo samo (ten program teraz nie przetwarza całego dźwięku)")) : "";
              if (velivoTxt.Text != vt) { velivoTxt.Text = vt; velivoTxt.Visibility = vt.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }
            { var ft = eng.Running && eng.Filtr && !eng.FiltrStan.StartsWith("✅") ? "🎚 " + eng.FiltrStan + L.T("  ▶ kliknij tutaj, aby wpiąć filtr od nowa") : "";   // pełny powód, gdy filtr jeszcze nie przekazuje dźwięku
              if (filtrTxt.Text != ft) { filtrTxt.Text = ft; filtrTxt.Visibility = ft.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
              if (eng.Running && eng.Filtr) { var st = "● " + eng.FiltrStan; if (status.Text != st) { status.Text = st; status.ToolTip = st; status.Foreground = eng.FiltrStan.StartsWith("✅") ? Ok : Dim; } } }
            if (!on && eng.Running && cin != null && did != null && status.Foreground == Ok) status.Text = L.T("● Działa, ale Windows gra prosto na ") + dname + L.T(" – kliknij przycisk niżej");
        }
        // 🔗 Velivo działa? (znak od Velivo) - wtedy jego Audio Balance czeka, a film w Velivo jest zgrany z opóźnieniem tego programu
        static bool VelivoRunning() { try { if (Mutex.TryOpenExisting(@"Local\VelivoAudioBalance.Velivo", out var m)) { m.Dispose(); return true; } } catch (UnauthorizedAccessException) { return true; } catch (Exception) { } return false; }
        void ToggleDefault()
        {
            var cin = AbEngine.CableInputId(); var (did, _) = AbEngine.DefaultOutput(); if (cin == null) return;
            if (did == cin) { var back = Get("wyjscie") ?? Get("poprzednie"); DefaultDevice.Set(back); Put("kieruj", "0"); }
            else { if (did != null) Put("poprzednie", did); if (Get("wyjscie") == null && did != null) Put("wyjscie", did); DefaultDevice.Set(cin); Put("kieruj", "1"); if (!eng.Running) StartEngine(); }
            UpdateDefBtn(true); FillOutputs(); Status();   // przycisk od razu z nowym stanem
        }

        static bool Autostart
        {
            get => StartZWindows.Wlaczony("VelivoAudioBalance");
            set => StartZWindows.Ustaw("VelivoAudioBalance", value ? "\"" + Environment.ProcessPath + "\" --zasobnik" : null);
        }

        void BuildTray()
        {
            tray = new System.Windows.Forms.NotifyIcon { Visible = true, Text = "Velivo Audio Balance for Windows" };
            tray.Icon = AbIcon.Frame(double.NegativeInfinity);   // słupki Audio Balance - rosną z głośnością (Tick)
            var m = new System.Windows.Forms.ContextMenuStrip();
            m.Items.Add(L.T("Pokaż"), null, (s, e) => Show());
            m.Items.Add(L.T("📌 Widżet na pulpicie (wł./wył.)"), null, (s, e) => win.Dispatcher.Invoke(widget.Toggle));
            m.Items.Add(L.T("✕ Zamknij ") + "Velivo Audio Balance", null, (s, e) => win.Dispatcher.Invoke(Exit));
            tray.ContextMenuStrip = m; tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) win.Dispatcher.Invoke(Show); };
            // 🧩 Velivo Centrum: ikona chowa się przy działającym Centrum (chyba że wybrano „też przy zegarze”), prawy przycisk w Centrum = to menu
            CentrumZasobnik.Podlacz(tray);
        }
        internal void ShowMain() => Show();
        internal void ToggleBypass() { Put("obejscie", eng.Proc.Bypass ? "0" : "1"); Apply(); }
        AbWidget widget; Button recBtn;
        static string RecDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Velivo Audio Balance");
        void ToggleRec()
        {
            var r = eng.Rec;
            if (r == null)
            {
                if (!eng.Running) { Toast(L.T("Najpierw musi działać dźwięk (Windows gra przez Audio Balance)")); return; }
                try { eng.Rec = new AbRecorder(RecDir); recBtn.Background = Bad; } catch (Exception ex) { App.LogError(ex); Toast(L.T("Nie udało się zacząć nagrania: ") + ex.Message); }
                return;
            }
            eng.Rec = null; r.Dispose(); recBtn.Background = BtnBg; SetText(recBtn, L.T("⏺ Nagrywaj"));
            Toast(L.T("✔ Zapisano: ") + Path.GetFileName(r.Path) + " (" + TimeSpan.FromSeconds(r.Frames / (double)AbProcessor.Fs).ToString(@"h\:mm\:ss") + ")");
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r.Path + "\""); } catch (Exception) { }
        }
        void Show() { FillOutputs(); Status(); win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); }
        static void Open(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { } }

        // CABLE Input domyślny bez działającego programu = cisza; przywraca zapisane głośniki (także przy odinstalowaniu)
        internal static void RestoreSpeakers(bool back2 = false)
        {
            try
            {
                var d = File.Exists(SetFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SetFile)) : null; string back = null;
                if (d != null && !d.TryGetValue("wyjscie", out back)) d.TryGetValue("poprzednie", out back);
                try { Directory.CreateDirectory(App.DataDir); File.WriteAllText(StopFlag, "1"); } catch (Exception) { }
                var cin = AbEngine.CableInputId(); var (did, _) = AbEngine.DefaultOutput();
                if (cin != null && did == cin)
                {
                    DefaultDevice.Set(back ?? AbEngine.Outputs().Select(x => x.id).FirstOrDefault());
                    if (back2) { d ??= new Dictionary<string, string>(); d["kieruj"] = "1"; File.WriteAllText(SetFile, JsonSerializer.Serialize(d)); }
                }
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        bool exiting;
        void Exit()
        {
            if (eng.Rec is { } r0) { eng.Rec = null; r0.Dispose(); }   // nagranie zamknięte poprawnie (nagłówek WAV)
            exiting = true;
            // CABLE był domyślny - bez programu dźwięk nie dochodziłby do głośników; Windows wraca do Twoich głośników
            var cin = AbEngine.CableInputId(); var (did, _) = AbEngine.DefaultOutput();
            if (cin != null && did == cin) DefaultDevice.Set(Get("wyjscie") ?? Get("poprzednie") ?? AbEngine.Outputs().Select(x => x.id).FirstOrDefault());
            Application.Current.Shutdown();
        }
        public void Dispose()
        {
            try { tm?.Stop(); } catch (Exception) { }
            eng.Dispose();
            var ev = showEv; showEv = null; try { ev?.Dispose(); } catch (Exception) { }
            try { if (tray != null) { tray.Visible = false; tray.Dispose(); } } catch (Exception) { }
        }
    }
}
