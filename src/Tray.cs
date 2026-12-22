using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Velivo
{
    // Tryb "zostan w zasobniku": zamkniecie okna chowa Velivo do ikonki przy zegarze. Synchronizacja LAN dziala dalej,
    // a ponowne otwarcie jest natychmiastowe. Ikonka pulsuje, gdy trwa synchronizacja. Opcja w Ustawieniach.
    public partial class MainWindow
    {
        System.Windows.Forms.NotifyIcon _tray;
        System.Drawing.Icon _trayIcon;
        System.Drawing.Icon[] _trayFrames;   // klatki lagodnego oddechu ikonki
        DispatcherTimer _trayPulse;
        DateTime _trayPulseUntil;
        bool _inTray, _reallyExit;

        // wywolywane z Closing (jako pierwsze): zamiast zamykac - chowamy do zasobnika
        readonly System.Collections.Generic.List<Microsoft.Web.WebView2.Core.CoreWebView2> _trayWyciszone = new System.Collections.Generic.List<Microsoft.Web.WebView2.Core.CoreWebView2>();   // karty wyciszone przy chowaniu do zasobnika (te wyciszone ręcznie zostają)
        void TrayOnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_reallyExit || _settings == null || !_settings.StayInTray) return;
            e.Cancel = true;
            try { SaveSession(); } catch (Exception) { }
            // strony w tle nie graja (okienko "Film na wierzchu" gra dalej)
            // strony w tle milkną i zostają uśpione (YouTube i odtwarzacze w ramkach grały dalej po samym pause() w stronie głównej); wracają przy otwarciu okna
            foreach (var t in _tabs.ToList())
                try
                {
                    var core = t.View.CoreWebView2; if (core == null) continue;
                    _ = core.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(function(m){try{m.pause();}catch(e){}})");
                    if (!core.IsMuted) { core.IsMuted = true; _trayWyciszone.Add(core); }
                }
                catch (Exception) { }
            Hide();
            Dispatcher.BeginInvoke(new Action(() => { foreach (var t in _tabs.ToList()) try { _ = t.View.CoreWebView2?.TrySuspendAsync(); } catch (Exception) { } }), System.Windows.Threading.DispatcherPriority.Background);   // uśpienie - zero procesora i dźwięku w zasobniku
            _inTray = true;
            EnsureTray();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                try { _tray.ShowBalloonTip(3000, "Velivo", L.T("Velivo działa w zasobniku i synchronizuje się w tle. Kliknij ikonkę, aby otworzyć."), System.Windows.Forms.ToolTipIcon.Info); } catch (Exception) { }
            }
        }
        bool _trayHintShown;

        // autostart z Windows: okno schowane w zasobniku, a w tle (niski priorytet) przygotowanie modulow - po kliknieciu wszystko gotowe od razu
        internal bool SilentStart;
        void StartSilently()
        {
            _trayHintShown = true;   // bez dymka - start z Windows ma byc cichy
            EnsureTray(); Hide(); _inTray = true;
            ShowActivated = true;   // przy pokazaniu (ikonka, koniec filmu) okno normalnie aktywne - inaczej Windows nie pokaze okna zmaksymalizowanego
            try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch (Exception) { }
            var warm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            warm.Tick += (s, e) =>
            {
                warm.Stop();
                try { if (IptvInstalled) LoadIptvInBackground(null); } catch (Exception ex) { App.LogError(ex); }   // lista kanalow i program TV (stare - pobrane po cichu)
                try { if (VlcInstalled) EnsureLibVlc(); } catch (Exception ex) { App.LogError(ex); }   // silnik odtwarzacza filmow i TV
                var normal = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
                normal.Tick += (s2, e2) => { normal.Stop(); try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.Normal; } catch (Exception) { } };
                normal.Start();
            };
            warm.Start();
        }

        void EnsureTray()
        {
            if (_tray != null) { _tray.Visible = true; return; }
            try
            {
                _trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                if (Wariant.Serwer) try { using (var st = Application.GetResourceStream(new Uri("pack://application:,,,/serwer.ico")).Stream) _trayIcon = new System.Drawing.Icon(st, 32, 32); } catch (Exception) { }   // 🎞 ikona serwera na stałe w programie
                // lagodny "oddech": 100% -> 65% -> 100% w 8 krokach (bez migania)
                _trayFrames = new[] { 1f, 0.92f, 0.82f, 0.72f, 0.65f, 0.72f, 0.82f, 0.92f }.Select(a => MakeDimIcon(_trayIcon, a)).ToArray();
                _tray = new System.Windows.Forms.NotifyIcon { Icon = _trayIcon, Text = Wariant.Nazwa, Visible = true };
                var menu = new System.Windows.Forms.ContextMenuStrip();
                if (Wariant.MaKarty) menu.Items.Add(L.T("🌐 Uruchom przeglądarkę"), null, (s, e) => Dispatcher.Invoke(ShowFromTray));   // 🧩 Odtwarzacz nie ma przeglądarki
                var filmItem = menu.Items.Add(L.T("🎬 Biblioteka filmów"), null, (s, e) => Dispatcher.Invoke(ShowVideoLibrary));
                var playerItem = menu.Items.Add(L.T("▶ Uruchom odtwarzacz wideo"), null, (s, e) => Dispatcher.Invoke(OpenEmptyPlayer));
                var tvItem = menu.Items.Add(L.T("📺 Uruchom TV"), null, (s, e) => Dispatcher.Invoke(StartTv));
                if (Wariant.MaFilmy) menu.Items.Add(L.T("🛋 Kanapa (telewizor)"), null, (s, e) => Dispatcher.Invoke(() => ShowKanapa()));   // lambda: parametr z wartością domyślną (sama nazwa = „Parameter count mismatch”)
                if (Wariant.Serwer) { menu.Items.Add(L.T("🎞 Okno serwera"), null, (s, e) => Dispatcher.Invoke(SerwerOkno)); menu.Items.Add(L.T("🔄 Przejrzyj foldery i uzupełnij informacje"), null, (s, e) => Dispatcher.Invoke(() => SerwerSkanuj(true))); var jf = new System.Windows.Forms.ToolStripMenuItem(L.T("Udostępniaj też filmy z Jellyfin")) { CheckOnClick = true }; menu.Opening += (s, e) => jf.Checked = GetPref("serwer-jellyfin") == "1"; jf.Click += (s, e) => Dispatcher.Invoke(() => { SetPref("serwer-jellyfin", jf.Checked ? "1" : "0"); _sharedCache = null; }); menu.Items.Add(jf); }   // 🎞 serwer filmów
                if (!Wariant.MaKarty) menu.Items.Add(L.T("⚙ Ustawienia"), null, (s, e) => Dispatcher.Invoke(() => Settings_Click(null, null)));   // 🧩 Odtwarzacz: bez paska przeglądarki - Ustawienia (synchronizacja, parowanie telefonu) z zasobnika
                if (!Wariant.MaKarty)   // 🧩 Odtwarzacz: start z Windows (w Ustawieniach ta opcja jest w dziale przeglądarki)
                {
                    var auto = new System.Windows.Forms.ToolStripMenuItem(L.T("Uruchamiaj z Windows")) { CheckOnClick = true };
                    menu.Opening += (s, e) => auto.Checked = ReadAutostart() >= 0;
                    auto.Click += (s, e) => Dispatcher.Invoke(() => WriteAutostart(auto.Checked, 30));
                    menu.Items.Add(auto);
                    var mini = new System.Windows.Forms.ToolStripMenuItem(L.T("Uruchamiaj zminimalizowany"));
                    menu.Opening += (s, e) => mini.Checked = AutoMini; mini.Click += (s, e) => AutoMini = !AutoMini;
                    menu.Items.Add(mini);
                    // 🧩 co otwiera ikona Odtwarzacza (pulpit, zasobnik): główne okno (biblioteka filmów) albo Kanapa (serwer - zawsze biblioteka)
                    if (!Wariant.Serwer) {
                    var otw = new System.Windows.Forms.ToolStripMenuItem(L.T("Ikona otwiera"));
                    var oOkno = new System.Windows.Forms.ToolStripMenuItem(L.T("🎬 Okno odtwarzacza")); var oKan = new System.Windows.Forms.ToolStripMenuItem(L.T("🛋 Kanapa (telewizor)"));
                    oOkno.Click += (s, e) => Dispatcher.Invoke(() => SetPref("odtw-otwiera", "okno")); oKan.Click += (s, e) => Dispatcher.Invoke(() => SetPref("odtw-otwiera", "kanapa"));
                    otw.DropDownItems.Add(oOkno); otw.DropDownItems.Add(oKan);
                    menu.Opening += (s, e) => { bool k = OdtwKanapa; oKan.Checked = k; oOkno.Checked = !k; };
                    menu.Items.Add(otw);
                    }
                }
                if (Wariant.MaFilmy) menu.Items.Add(L.T("🎚 Audio Monitor"), null, (s, e) => Dispatcher.Invoke(ShowAudioMonitor));
                menu.Items.Add(L.T("🧹 Porządki i kopia bezpieczeństwa"), null, (s, e) => Dispatcher.Invoke(ShowTidy));
                if (Wariant.MaKarty) menu.Items.Add(L.T("🕶 Otwórz kartę incognito"), null, (s, e) => Dispatcher.Invoke(() => { ShowFromTray(); PrivateTab_Click(this, new RoutedEventArgs()); }));
                if (Wariant.MaKarty) menu.Items.Add(L.T("🏦 Otwórz w trybie bankowym"), null, (s, e) => Dispatcher.Invoke(() => { ShowFromTray(); OpenBankTab(); }));
                // jak przyciski na pasku Velivo: filmy i TV tylko, gdy sa wlaczone / zainstalowane
                menu.Opening += (s, e) => { tvItem.Visible = _tvBtn != null; filmItem.Visible = _filmBtn != null; playerItem.Visible = _playerBtn != null; };
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                if (Wariant.MaKomunikator) menu.Items.Add(TrayMessengerItem());
                menu.Items.Add(TraySendFilesItem());
                menu.Items.Add(L.T("Synchronizuj teraz"), null, (s, e) => Dispatcher.Invoke(() => { TrayPulse(4); try { LanBroadcastState(true); } catch (Exception ex) { App.LogError(ex); } }));
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add(L.T("✕ Zamknij ") + (Wariant.Pelne ? "Velivo" : Wariant.Nazwa), null, (s, e) => Dispatcher.Invoke(ExitFromTray));
                _tray.ContextMenuStrip = menu;
                // 🧩 Velivo Centrum: ikona chowa się przy działającym Centrum (chyba że wybrano „też przy zegarze”), prawy przycisk w Centrum = to menu
                CentrumZasobnik.Podlacz(_tray);
                _tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Dispatcher.Invoke(ShowFromTray); };
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        static System.Drawing.Icon MakeDimIcon(System.Drawing.Icon src, float alpha)
        {
            try
            {
                using (var bmp = src.ToBitmap())
                using (var dim = new System.Drawing.Bitmap(bmp.Width, bmp.Height))
                {
                    using (var g = System.Drawing.Graphics.FromImage(dim))
                    {
                        var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha };
                        var ia = new System.Drawing.Imaging.ImageAttributes();
                        ia.SetColorMatrix(cm);
                        g.DrawImage(bmp, new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, System.Drawing.GraphicsUnit.Pixel, ia);
                    }
                    return System.Drawing.Icon.FromHandle(dim.GetHicon());
                }
            }
            catch (Exception) { return src; }
        }

        // pulsowanie ikonki przez podana liczbe sekund (synchronizacja w toku)
        void TrayPulse(int seconds)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => TrayPulse(seconds))); return; }
            if (_tray == null || !_tray.Visible) return;
            // synchronizacja trwa ulamek sekundy - pokazujemy co najmniej 2 pelne oddechy (ok. 2 s), zeby bylo widac
            var until = DateTime.UtcNow.AddSeconds(Math.Max(seconds, 2));
            if (until > _trayPulseUntil) _trayPulseUntil = until;
            _tray.Text = L.T("Velivo – synchronizacja…");
            if (_trayPulse != null) return;
            int frame = 1;
            try { _tray.Icon = _trayFrames[frame]; } catch (Exception) { }   // od razu pierwszy krok - widac natychmiast
            _trayPulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            _trayPulse.Tick += (s, e) =>
            {
                try
                {
                    if (_tray == null) { _trayPulse.Stop(); _trayPulse = null; return; }
                    if (DateTime.UtcNow > _trayPulseUntil && frame == 0) { _tray.Icon = _trayIcon; _tray.Text = Wariant.Nazwa; _trayPulse.Stop(); _trayPulse = null; return; }
                    frame = (frame + 1) % _trayFrames.Length;
                    _tray.Icon = _trayFrames[frame];
                }
                catch (Exception) { }
            };
            _trayPulse.Start();
        }

        // 🧩 Velivo Odtwarzacz: ikona (pulpit, zasobnik, drugie uruchomienie) otwiera wybrane okno; start z Windows - tylko ikona w zasobniku
        static bool OdtwKanapa => GetPref("odtw-otwiera") == "kanapa";
        internal void OdtwOtworz() { if (Wariant.Serwer) { SerwerOkno(); return; } if (OdtwKanapa) ShowKanapa(); else OpenEmptyPlayer(); }   // „okno” = główne okno odtwarzacza (czarne, logo Velivo), biblioteka z jego przycisku
        void ShowFromTray()
        {
            if (Wariant.Klawiatura) { ShowScreenKeyboard(); return; }   // ⌨ drugie uruchomienie / ikona - klawiatura
            if (!Wariant.MaKarty) { OdtwOtworz(); return; }   // 🧩 Velivo Odtwarzacz: zamiast (pustej) przeglądarki - okno odtwarzacza albo Kanapa (wybór)
            _inTray = false;
            foreach (var t in _tabs.ToList()) try { t.View.CoreWebView2?.Resume(); } catch (Exception) { }
            foreach (var c in _trayWyciszone) try { c.IsMuted = false; } catch (Exception) { }
            _trayWyciszone.Clear();
            Show();
            if (WindowState == WindowState.Minimized) WindowState = SilentStart ? WindowState.Maximized : WindowState.Normal;
            if (SilentStart) { SilentStart = false; ShowInTaskbar = true; try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.Normal; } catch (Exception) { } }   // otwarte - pelna szybkosc od razu
            Activate();
            Topmost = true; Topmost = false;
        }

        internal void ExitFromTray()
        {
            _reallyExit = true;
            try { if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; } } catch (Exception) { }
            KomTrayRemove();
            Close();
            Application.Current.Shutdown();
        }

        // Po zamknieciu nic nie moze zostac w tle (watki odtwarzacza, synchronizacji, haki klawiatury) - inaczej proces
        // trzymal pliki danych, a kolejne uruchomienie oddawalo adresy niewidocznemu Velivo. Po 5 s konczymy proces na pewno.
        internal static void EnsureProcessEnds()
        {
            var t = new System.Threading.Thread(() => { System.Threading.Thread.Sleep(5000); Environment.Exit(0); }) { IsBackground = true };
            t.Start();
        }

        // przy wylaczeniu opcji w Ustawieniach - ikonka znika
        void UpdateTrayFromSettings()
        {
            if (_settings != null && !_settings.StayInTray && _tray != null && !_inTray) { _tray.Visible = false; }
        }

        const bool KomSamodzielny = false;   // pełne Velivo (osobny Komunikator ma true)
        static string KomVelivoExe => Environment.ProcessPath;
        static string KomPrzegladarka => Environment.ProcessPath;   // 🧩 wspólny kod komunikatora: w Velivo przeglądarką jest samo Velivo
        // 💬 pełne Velivo samo prowadzi rozmowy i serwer - także gdy na komputerze jest osobny Komunikator (on wtedy tylko otwiera okno rozmów Velivo);
        // wcześniej Velivo oddawało wtedy wszystko Komunikatorowi i serwery przestały pośredniczyć
        // 🧩 programy równe: rozmowy prowadzi ten, kto wystartował pierwszy - gdy działa już osobny Velivo Komunikator, pełne Velivo go nie zamyka, tylko mu oddaje rozmowy
        // (przycisk 💬 otwiera okno Komunikatora); po zamknięciu Komunikatora Velivo przejmuje rozmowy samo (KomPrzejmij)
        static bool _komWKomunikatorze;
        static bool KomOddany => !Wariant.MaKomunikator || _komWKomunikatorze;   // 🧩 programy bez komunikatora (Odtwarzacz, Przeglądarka) nie prowadzą rozmów ani serwera
        static void KomAppRun(bool silent)
        {
            if (silent || !Wariant.MaKomunikator) return;
            try { var exe = VelivoData.ProgramZeSpisu("VelivoKomunikator"); if (exe != null && File.Exists(exe)) System.Diagnostics.Process.Start(exe); } catch (Exception ex) { App.LogError(ex); }   // pokazuje okno działającego Komunikatora
        }
        static bool KomunikatorDziala() { var ps = System.Diagnostics.Process.GetProcessesByName("VelivoKomunikator"); foreach (var p in ps) p.Dispose(); return ps.Length > 0; }
        System.Windows.Threading.DispatcherTimer _komPrzejmij;
        void KomPrzejmijPotem()
        {
            if (_komPrzejmij != null) return;
            _komPrzejmij = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _komPrzejmij.Tick += (s, e) => { if (KomunikatorDziala()) return; _komPrzejmij.Stop(); _komPrzejmij = null; _komWKomunikatorze = false; App.LogInfo("Velivo Komunikator zamknięty – rozmowy prowadzi Velivo"); StartLanSync(); };
            _komPrzejmij.Start();
        }
        void KomShowBrowser() => ShowFromTray();   // link z rozmowy: Velivo schowane w zasobniku też się pokazuje (samo Activate nic nie dawało - karta otwierała się niewidocznie)
        // znak dla osobnego Komunikatora: to Velivo prowadzi rozmowy (starsze Velivo oddawało je Komunikatorowi - wtedy Komunikator prowadzi sam,
        // inaczej oba oddawały sobie nawzajem i nikt nie prowadził); Komunikator, który już działa (starsza wersja), zamykany - jeden program na porty i dane
        static bool _komVelivoMark;
        static void KomVelivoProwadzi()
        {
            if (_komVelivoMark || !Wariant.MaKomunikator) return; _komVelivoMark = true;   // 🧩 program bez komunikatora nie zamyka osobnego Komunikatora
            try { File.WriteAllText(KomVelivoMarkFile, "1"); } catch (Exception ex) { App.LogError(ex); }
            if (KomunikatorDziala()) { _komWKomunikatorze = true; App.LogInfo("Działa Velivo Komunikator – rozmowy prowadzi on, Velivo przejmie je po jego zamknięciu"); }   // 🧩 nie zamykamy go (programy równe)
        }
        void KomSyncIn(byte[] state) => _ = HandleLanPacketAsync(state, null, true);   // 🌍 stan synchronizacji z internetu - sprawdzany jak z sieci domowej (klucz powiązania)

        // menu zasobnika: 💬 Komunikator
        System.Windows.Forms.ToolStripMenuItem TrayMessengerItem()
        {
            var it = new System.Windows.Forms.ToolStripMenuItem(L.T("💬 Komunikator"));
            it.Click += (s, e) => Dispatcher.Invoke(() => ShowMessenger());
            return it;
        }

        // 💬 na pasku Velivo obok 📎
        void InitMessengerButton()
        {
            var b = new System.Windows.Controls.Button { Content = "💬", FontSize = 16, Width = 40, Height = 36, Margin = new Thickness(2, 3, 2, 0), ToolTip = L.T("Komunikator Velivo – rozmowy, pliki i wideo w domu i przez internet") };
            System.Windows.Controls.DockPanel.SetDock(b, System.Windows.Controls.Dock.Right);
            b.Click += (s, e) => ShowMessenger();
            int at = _sendFileBtn != null ? TabBarPanel.Children.IndexOf(_sendFileBtn) : -1;
            TabBarPanel.Children.Insert(at >= 0 ? at : 1, b);
        }
    }
}
