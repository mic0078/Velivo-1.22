// Okno „Kopiuj / Przenieś” – jednorazowe kopiowanie lub przenoszenie folderów przez wbudowany w Windows robocopy (WPF, wygląd Velivo)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MojSync
{
    sealed class KopiujPrzenies : Window
    {
        readonly TextBox txtSrc, txtDst, txtExcl, txtLog, numThreads, numRetry;
        readonly RadioButton rbCopy, rbMove;
        readonly CheckBox chkSub, chkXO, chkZ, chkB, chkEmpty;
        readonly TextBlock lblCmd, lblStatus, lblTarget;
        readonly Postep bar;
        readonly Button btnStart, btnCancel;
        readonly List<UIElement> blokowane = new List<UIElement>();
        Process proc;
        volatile bool cancelled;
        readonly Action<string> mainLog;

        static readonly bool IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        public KopiujPrzenies(Action<string> mainLog)
        {
            this.mainLog = mainLog ?? delegate { };
            Title = Tr("Kopiuj / Przenieś – Velivo Echo Sync");
            S.Okno(this);
            var wa = SystemParameters.WorkArea;
            Width = Math.Min(980, wa.Width); Height = Math.Min(760, wa.Height); MinWidth = 780; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var dp = new DockPanel { Margin = new Thickness(14) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            void Wiersz(string etykieta, UIElement srodek, UIElement prawy = null)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = S.Txt(etykieta, 13, S.Szary); Grid.SetRow(l, row); g.Children.Add(l);
                if (srodek is FrameworkElement fe) fe.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(srodek, row); Grid.SetColumn(srodek, 1); if (prawy == null) Grid.SetColumnSpan(srodek, 2); g.Children.Add(srodek);
                if (prawy != null) { Grid.SetRow(prawy, row); Grid.SetColumn(prawy, 2); g.Children.Add(prawy); }
                row++;
            }
            WrapPanel Rzad(params UIElement[] e) { var w = new WrapPanel(); foreach (var x in e) w.Children.Add(x); return w; }

            txtSrc = S.Pole_(); txtDst = S.Pole_();
            Wiersz(Tr("Źródło:"), txtSrc, Wybierz(txtSrc));
            Wiersz(Tr("Cel:"), txtDst, Wybierz(txtDst));
            chkSub = S.Chk(Tr("Utwórz podfolder źródła w celu"), Tr("Tworzy w celu podfolder o nazwie folderu źródłowego.")); chkSub.IsChecked = true;
            lblTarget = S.Txt("", 12.5, S.Nieb); lblTarget.Margin = new Thickness(14, 0, 0, 0);
            Wiersz("", Rzad(chkSub, lblTarget));
            rbCopy = S.Rad(Tr("Kopiuj (źródło zostaje bez zmian)"), "op"); rbCopy.IsChecked = true; rbCopy.Margin = new Thickness(0, 0, 20, 0);
            rbMove = S.Rad(Tr("Przenieś (usuń pliki ze źródła po skopiowaniu)"), "op"); rbMove.Foreground = S.Zle; rbMove.Margin = new Thickness(0);
            Wiersz(Tr("Operacja:"), Rzad(rbCopy, rbMove));
            chkXO = S.Chk(Tr("Nie nadpisuj nowszych plików w celu")); chkXO.IsChecked = true; chkXO.Margin = new Thickness(0, 0, 20, 0);
            chkEmpty = S.Chk(Tr("Kopiuj też puste foldery")); chkEmpty.IsChecked = true;
            Wiersz(Tr("Opcje:"), Rzad(chkXO, chkEmpty));
            chkZ = S.Chk(Tr("Wznawiaj przerwane pliki"), Tr("Tryb wznowienia jest przydatny dla dużych plików i połączeń sieciowych, ale może spowolnić małe pliki."));
            Wiersz("", chkZ);
            chkB = S.Chk(IsAdmin ? Tr("Tryb kopii zapasowej") : Tr("Tryb kopii zapasowej (wymaga administratora)"), Tr("Kopiuje także pliki zablokowane i bez uprawnień.")); chkB.IsEnabled = IsAdmin;
            Wiersz("", chkB);
            numThreads = Liczba("8", Tr("Ile plików kopiować naraz (1–32)")); numRetry = Liczba("2", Tr("Ile razy ponawiać plik, którego nie udało się skopiować (0–20)"));
            txtExcl = S.Pole_("Thumbs.db desktop.ini", Tr("Pliki pomijane – oddzielone spacją albo średnikiem")); txtExcl.Width = 200;
            Wiersz(Tr("Wydajność:"), Rzad(S.Txt(Tr("Wątki:"), 13, S.Szary), numThreads, Odst(S.Txt(Tr("Ponowienia:"), 13, S.Szary)), numRetry, Odst(S.Txt(Tr("Wyklucz:"), 13, S.Szary)), txtExcl));
            btnStart = S.Btn(Tr("▶ Start"), Start, null, true); btnStart.MinWidth = 110;
            btnCancel = S.Btn(Tr("■ Przerwij"), Cancel); btnCancel.IsEnabled = false; btnCancel.Margin = new Thickness(8, 0, 8, 0);
            var btnCmd = S.Btn(Tr("Kopiuj polecenie"), () =>
            {
                try { Clipboard.SetText("robocopy " + BuildArgs()); lblStatus.Text = Tr("Polecenie skopiowane do schowka."); }
                catch (Exception ex) { lblStatus.Text = Tr("Nie można skopiować polecenia: ") + ex.Message; }
            }, Tr("Kopiuje do schowka polecenie robocopy z tymi ustawieniami"));
            Wiersz("", Rzad(btnStart, btnCancel, btnCmd));
            var karta = S.KartaB(g); DockPanel.SetDock(karta, Dock.Top); dp.Children.Add(karta);

            var st = new StackPanel { Margin = new Thickness(0, 10, 0, 8) };
            lblCmd = new TextBlock { FontFamily = S.Mono, FontSize = 11.5, Foreground = S.Szary, TextWrapping = TextWrapping.Wrap };
            bar = new Postep { Margin = new Thickness(0, 8, 0, 0) };
            lblStatus = S.Txt(Tr("Wybierz źródło i cel, potem kliknij Start."), 13, S.Tekst); lblStatus.Margin = new Thickness(0, 6, 0, 0);
            st.Children.Add(lblCmd); st.Children.Add(bar); st.Children.Add(lblStatus);
            DockPanel.SetDock(st, Dock.Top); dp.Children.Add(st);
            txtLog = new TextBox { IsReadOnly = true, FontFamily = S.Mono, FontSize = 12, TextWrapping = TextWrapping.NoWrap, AcceptsReturn = true, VerticalContentAlignment = VerticalAlignment.Top };
            ScrollViewer.SetVerticalScrollBarVisibility(txtLog, ScrollBarVisibility.Auto); ScrollViewer.SetHorizontalScrollBarVisibility(txtLog, ScrollBarVisibility.Auto);
            dp.Children.Add(txtLog);
            Content = dp;

            blokowane.AddRange(new UIElement[] { txtSrc, txtDst, txtExcl, rbCopy, rbMove, chkSub, chkXO, chkZ, chkEmpty, numThreads, numRetry });
            foreach (var tb in new[] { txtSrc, txtDst, txtExcl, numThreads, numRetry }) tb.TextChanged += delegate { UpdatePreview(); };
            foreach (var c in new[] { chkSub, chkXO, chkZ, chkB, chkEmpty }) c.Click += delegate { UpdatePreview(); };
            rbCopy.Checked += delegate { UpdatePreview(); }; rbMove.Checked += delegate { UpdatePreview(); };
            Closing += (s, e) =>
            {
                if (proc != null && !proc.HasExited)
                {
                    if (Dlg.Pytaj(this, Tr("Operacja trwa. Przerwać i zamknąć okno?"), Title, new[] { Tr("Przerwij i zamknij"), Tr("Anuluj") }, 1, 1) != 0) { e.Cancel = true; return; }
                    Cancel();
                }
            };
            UpdatePreview();
        }

        static UIElement Odst(FrameworkElement e) { e.Margin = new Thickness(16, 0, 0, 0); return e; }

        static TextBox Liczba(string v, string tip)
        {
            var t = new TextBox { Text = v, Width = 50, MinHeight = 28, Margin = new Thickness(6, 0, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Right, ToolTip = tip };
            t.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
            return t;
        }
        static int Wartosc(TextBox t, int min, int max, int dom) => int.TryParse(t.Text.Trim(), out int v) ? Math.Max(min, Math.Min(max, v)) : dom;

        Button Wybierz(TextBox target)
        {
            var b = S.Btn(Tr("📂 Wybierz…"), () =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { ShowNewFolderButton = true })
                {
                    try { if (Directory.Exists(target.Text)) d.SelectedPath = target.Text; } catch (Exception) { }
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) target.Text = d.SelectedPath;
                }
            });
            b.Margin = new Thickness(8, 4, 0, 4);
            return b;
        }

        // ---------- polecenie robocopy
        string SrcPath() => Engine.Norm(txtSrc.Text);

        string DstPath()
        {
            string dst = Engine.Norm(txtDst.Text);
            if (chkSub.IsChecked == true && dst.Length > 0)
            {
                string name = SyncTask.SourceName(txtSrc.Text);
                if (name.Length > 0 && !Path.GetFileName(dst).Equals(name, StringComparison.OrdinalIgnoreCase)) dst = Path.Combine(dst, name);
            }
            return dst;
        }

        static string Q(string p) { if (p.EndsWith("\\")) p += "."; return "\"" + p + "\""; }   // robocopy źle traktuje "C:\" – końcowy backslash przed cudzysłowem

        string BuildArgs()
        {
            var sb = new StringBuilder();
            sb.Append(Q(SrcPath())).Append(' ').Append(Q(DstPath()));
            sb.Append(chkEmpty.IsChecked == true ? " /E" : " /S");
            if (rbMove.IsChecked == true) sb.Append(" /MOVE");
            if (chkXO.IsChecked == true) sb.Append(" /XO");
            if (chkB.IsChecked == true && chkB.IsEnabled) sb.Append(chkZ.IsChecked == true ? " /ZB" : " /B");
            else if (chkZ.IsChecked == true) sb.Append(" /Z");
            sb.Append(" /MT:").Append(Wartosc(numThreads, 1, 32, 8));
            sb.Append(" /R:").Append(Wartosc(numRetry, 0, 20, 2)).Append(" /W:5");
            sb.Append(" /COPY:DAT /DCOPY:DAT /FFT /XJ");   // daty, atrybuty; tolerancja czasu NAS; bez pętli junction
            var excl = (txtExcl.Text ?? "").Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (excl.Length > 0) sb.Append(" /XF ").Append(string.Join(" ", excl.Select(x => "\"" + x + "\"")));
            sb.Append(" /XD \"").Append(Engine.ArchiveDir).Append("\" \"").Append(Engine.PendingDir).Append("\" \"$RECYCLE.BIN\" \"System Volume Information\"");
            sb.Append(" /BYTES /NP /FP /NDL /NJH");   // wyjście do odczytu postępu
            return sb.ToString();
        }

        void UpdatePreview()
        {
            if (lblTarget == null || lblCmd == null) return;
            lblTarget.Text = txtDst.Text.Trim().Length > 0 ? Tr("Pliki trafią do:  ") + DstPath() : "";
            lblCmd.Text = txtSrc.Text.Trim().Length > 0 && txtDst.Text.Trim().Length > 0 ? "robocopy " + BuildArgs() : "";
        }

        // robocopy wypisuje nazwy akcji i podsumowanie po angielsku – tłumaczymy na czytelny dziennik
        static readonly string[][] Pl = {
            new[] { "*EXTRA File", Tr("Dodatkowy w celu") }, new[] { "*EXTRA Dir", Tr("Dodatkowy folder") }, new[] { "New File", Tr("Nowy plik") }, new[] { "New Dir", Tr("Nowy folder") }, new[] { "Newer", Tr("Nowszy") },
            new[] { "Older", Tr("Starszy") }, new[] { "Changed", Tr("Zmieniony") }, new[] { "Modified", Tr("Zmieniony") }, new[] { "Tweaked", Tr("Poprawiony") }, new[] { "Same", Tr("Ten sam") }, new[] { "Mismatch", Tr("Niezgodny") },
            new[] { "Total", Tr("Razem") }, new[] { "Copied", Tr("Skopiowano") }, new[] { "Skipped", "Pominięto" }, new[] { "FAILED", Tr("BŁĘDY") }, new[] { "Extras", Tr("Dodatkowe") }, new[] { "Dirs :", Tr("Foldery :") },
            new[] { "Files :", Tr("Pliki :") }, new[] { "Bytes :", Tr("Bajty :") }, new[] { "Times :", Tr("Czas :") }, new[] { "Speed :", Tr("Szybkość :") }, new[] { "Ended :", Tr("Koniec :") }, new[] { "Bytes/sec.", Tr("bajtów/s") },
            new[] { "MegaBytes/min.", "MB/min" }
        };
        static string Translate(string s) { foreach (var p in Pl) s = s.Replace(p[0], p[1]); return s; }

        void Log(string s)
        {
            s = Translate(s);
            if (txtLog.Text.Length > 1500000) txtLog.Clear();
            txtLog.AppendText(s + Environment.NewLine);
            txtLog.ScrollToEnd();
        }

        void Ui(Action a) { try { Dispatcher.BeginInvoke(a); } catch (Exception) { } }

        static string Fmt(long b) => Okno.FmtSize(b);

        // ---------- uruchomienie
        void Start()
        {
            string src = SrcPath(), dst = DstPath();
            if (src.Length == 0 || txtDst.Text.Trim().Length == 0) { Dlg.Info(this, Tr("Podaj źródło i cel."), Title); return; }
            if (!Directory.Exists(src)) { Dlg.Info(this, Tr("Folder źródłowy nie istnieje lub jest niedostępny:\n") + src, Title); return; }
            if (dst.Equals(src, StringComparison.OrdinalIgnoreCase) || dst.StartsWith(src + "\\", StringComparison.OrdinalIgnoreCase)) { Dlg.Info(this, Tr("Cel nie może być tym samym folderem co źródło ani leżeć w jego środku."), Title); return; }

            // szybkie policzenie źródła – do paska postępu i potwierdzenia
            long totalBytes = 0; int totalFiles = 0;
            Cursor = Cursors.Wait;
            try { foreach (var f in new DirectoryInfo(src).EnumerateFiles("*", SearchOption.AllDirectories)) { totalBytes += f.Length; totalFiles++; } } catch (Exception) { }
            Cursor = null;
            if (rbMove.IsChecked == true && Dlg.Pytaj(this, Tr("PRZENIEŚĆ ") + totalFiles + Tr(" plików (") + Fmt(totalBytes) + ")?\n\n" + Tr("Z:  ") + src + "\n" + Tr("Do:  ") + dst + Tr("\n\nPo skopiowaniu pliki zostaną usunięte ze źródła."), Title, new[] { Tr("Przenieś"), Tr("Anuluj") }, 1, 1, S.Uwaga) != 0) return;

            string args = BuildArgs();
            txtLog.Clear();
            Log("robocopy " + args); Log("");
            mainLog("=== " + (rbMove.IsChecked == true ? Tr("PRZENOSZENIE") : Tr("KOPIOWANIE")) + " (robocopy): " + src + "  →  " + dst);
            SetRunning(true);
            bar.Value = 0;
            cancelled = false;
            string opName = rbMove.IsChecked == true ? Tr("Przenoszenie") : Tr("Kopiowanie");
            var sw = Stopwatch.StartNew();
            new Thread(() =>
            {
                long done = 0; int files = 0, errors = 0, lastTick = 0, exit = -1;
                var rxFile = new Regex(@"^\s*(.*?)\s+(\d+)\s+((?:[A-Za-z]:|\\\\).+)$");   // linia pliku:  <typ>  <rozmiar>  <pełna ścieżka>
                var rxErr = new Regex(@"(ERROR|BŁĄD|BLAD)\s+\d+", RegexOptions.IgnoreCase);
                var summary = new List<string>();
                try
                {
                    var psi = new ProcessStartInfo("robocopy.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage) };
                    proc = Process.Start(psi);
                    string line; bool inSummary = false;
                    while ((line = proc.StandardOutput.ReadLine()) != null)
                    {
                        if (line.Trim().Length == 0) continue;
                        if (line.TrimStart().StartsWith("----")) { inSummary = true; continue; }
                        if (inSummary) { summary.Add(line); continue; }
                        if (rxErr.IsMatch(line)) { errors++; string l = line.Trim(); Ui(() => { Log("BŁĄD: " + l); mainLog(Tr("  BŁĄD (robocopy): ") + l); }); continue; }
                        var m = rxFile.Match(line);
                        if (m.Success)
                        {
                            if (long.TryParse(m.Groups[2].Value, out long sz)) done += sz;
                            files++;
                            string type = m.Groups[1].Value.Trim(), path = m.Groups[3].Value.Trim();
                            int f = files; long d = done;
                            Ui(() => Log(type + "  " + path));
                            if (Environment.TickCount - lastTick > 150)
                            {
                                lastTick = Environment.TickCount;
                                Ui(() =>
                                {
                                    bar.Value = (int)Math.Min(1000, totalBytes > 0 ? d * 1000 / totalBytes : 0);
                                    lblStatus.Text = opName + ": " + f + " / " + totalFiles + Tr(" plików, ") + Fmt(d) + " / " + Fmt(totalBytes) + "   " + (sw.Elapsed.TotalSeconds > 1 ? Fmt((long)(d / sw.Elapsed.TotalSeconds)) + "/s" : "");
                                });
                            }
                        }
                        else { string l = line.Trim(); Ui(() => Log(l)); }
                    }
                    proc.WaitForExit();
                    exit = proc.ExitCode;
                }
                catch (Exception ex) { string msg = ex.Message; Ui(() => Log(Tr("Nie udało się uruchomić robocopy: ") + msg)); }
                long elapsedMs = sw.ElapsedMilliseconds;
                Ui(() =>
                {
                    Log("");
                    foreach (var s in summary) Log(s);
                    bool ok = exit >= 0 && exit < 8 && !cancelled;   // kody wyjścia robocopy: 0–7 = sukces (bitowo), 8+ = błędy
                    string res = cancelled ? Tr("Przerwano.") : exit < 0 ? Tr("Błąd uruchomienia.") : exit == 0 ? Tr("Nic do zrobienia – cel jest aktualny.")
                               : exit < 8 ? Tr("Zakończono pomyślnie") + ((exit & 4) != 0 ? Tr(" (w celu są dodatkowe pliki, których nie ma w źródle)") : "") + "."
                               : Tr("Zakończono z błędami (kod ") + exit + Tr(") – zobacz dziennik poniżej.");
                    lblStatus.Text = res + Tr("   Plików: ") + files + ", " + Fmt(done) + Tr(", czas ") + TimeSpan.FromMilliseconds(elapsedMs).ToString(@"hh\:mm\:ss");
                    lblStatus.Foreground = ok ? S.Ok : S.Zle;
                    if (ok) bar.Value = 1000;
                    mainLog("  " + res + Tr(" Plików: ") + files + ", " + Fmt(done) + Tr(", błędów: ") + errors + Tr(", kod robocopy: ") + exit);
                    SetRunning(false);
                    proc = null;
                });
            }) { IsBackground = true }.Start();
        }

        void Cancel()
        {
            cancelled = true;
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch (Exception) { }
            lblStatus.Text = "Przerywanie...";
        }

        void SetRunning(bool r)
        {
            btnStart.IsEnabled = !r;
            btnCancel.IsEnabled = r;
            bar.Animate = r;
            if (r) lblStatus.Foreground = S.Tekst;
            foreach (var c in blokowane) c.IsEnabled = !r;
            chkB.IsEnabled = !r && IsAdmin;
        }
    }
}
