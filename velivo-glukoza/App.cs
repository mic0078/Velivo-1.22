using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    // 🩸 Velivo Glucose Monitor (makieta: dokumentacja/makieta-glucose.html): okno 16:9, widżet na pulpicie, ikona przy zegarze, alarmy
    sealed partial class App : Application
    {
        [STAThread]
        static void Main(string[] args)
        {
            using var one = new System.Threading.Mutex(true, @"Local\VelivoGlukoza", out bool first);
            bool zWindows = Array.Exists(args, a => a == "--autostart") || Velivo.StartZWindows.ZAutostartu();   // ze sklepu: start z Windows przez zadanie pakietu
            if (!first) { if (!zWindows) try { using var ev = System.Threading.EventWaitHandle.OpenExisting(@"Local\VelivoGlukoza.Pokaz"); ev.Set(); } catch (Exception) { } return; }   // drugie uruchomienie - pokaż okno działającego; drugi start z Windows (np. wersja ze sklepu i z instalatora) nie otwiera okna
            Dane.Wczytaj();
            Velivo.Jezyk.EnG = Dane.Get("jezyk") == "en" || (Dane.Get("jezyk") == null && Velivo.Jezyk.En);
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { Dane.Log("błąd: " + e.Exception); e.Handled = true; };
            app.Startup += (s, e) => app.Start(zWindows && Velivo.StartZWindows.Zminimalizowany("VelivoGlukoza"));
            app.Run();
        }

        // ---------- kolory i liczby ----------
        static readonly Brush Fg = Velivo.VelivoTlo.Tekst, Dim = Velivo.VelivoTlo.Szary, Card = Velivo.VelivoTlo.Karta, Field = Velivo.VelivoTlo.Pole, Line = Velivo.VelivoTlo.Linia;
        static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        static readonly Brush Ok = B(0x4A, 0xDE, 0x80), Hi = B(0xFC, 0xD3, 0x4D), Bad = B(0xF8, 0x71, 0x71), Acc = B(0x7C, 0x5C, 0xFF), Tq = B(0x2E, 0xD3, 0xC6), Seg = B(0x22, 0x28, 0x3A), Btn = B(0x2A, 0x2F, 0x45), BtnH = B(0x3A, 0x40, 0x5C), AccH = B(0x95, 0x7A, 0xFF);
        static bool MgDl => Dane.Get("mgdl") == "1";
        static double Nisko => Dane.Num("alarm-nisko", 3.9);   // progi alarmu w mmol/L (jak Glucose Monitor)
        static double Wysoko => Dane.Num("alarm-wysoko", 13.9);
        static string Fmt(double mg) => MgDl ? Math.Round(mg).ToString(CultureInfo.InvariantCulture) : Math.Round(Mmol(mg), 1).ToString("0.0", Velivo.Jezyk.EnG ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL"));
        static string Jedn => MgDl ? "mg/dL" : "mmol/L";
        static Brush Kolor(double mg) { var z = Strefa(mg); return z == 2 ? Ok : z == 3 ? Hi : Bad; }   // zakresy jak Glucose Monitor: < 3,9 nisko, ≤ 10 norma, ≤ 13,9 wysoko
        static string Status(double mg) => new[] { T("BARDZO NISKO!"), T("Nisko"), T("W normie"), T("Wysoko"), T("BARDZO WYSOKO!") }[Strefa(mg)];
        static string Strzalka(int t) => t switch { 1 => "↓↓", 2 => "↓", 6 => "↘", 3 => "→", 4 => "↗", 7 => "↑", 5 => "↑↑", _ => "" };
        static string TrendTekst(int t) => t switch { 1 => T("Szybki spadek"), 2 => T("Spadek"), 6 => T("Delikatny spadek"), 3 => T("Stabilnie"), 4 => T("Delikatny wzrost"), 7 => T("Wzrost"), 5 => T("Szybki wzrost"), _ => "" };

        // trend z ostatnich odczytów: ważona regresja liniowa (jak Glucose Monitor / xDrip) – mg/dL na minutę
        static double? Tempo(List<Dane.Odczyt> l)
        {
            var p = l.Where(x => x.Mg > 10).Skip(Math.Max(0, l.Count - 10)).ToList(); if (p.Count < 3) return null;
            var t0 = p[0].Ts; var t = p.Select(x => (x.Ts - t0).TotalMinutes).ToArray(); double tm = t[t.Length - 1];
            var w = t.Select(x => Math.Exp(-0.0866 * (tm - x))).ToArray(); double ws = w.Sum(), mt = 0, mm = 0;
            for (int i = 0; i < p.Count; i++) { mt += w[i] / ws * t[i]; mm += w[i] / ws * p[i].Mg; }
            double num = 0, den = 0; for (int i = 0; i < p.Count; i++) { num += w[i] * (t[i] - mt) * (p[i].Mg - mm); den += w[i] * (t[i] - mt) * (t[i] - mt); }
            return den < 0.001 ? 0 : num / den;
        }
        static int TrendZ(double s) => s < -2.0 ? 1 : s < -1.2 ? 2 : s < -0.5 ? 6 : s <= 0.5 ? 3 : s <= 1.2 ? 4 : s <= 2.0 ? 7 : 5;

        // ---------- stan ----------
        readonly Libre libre = new Libre();
        Libre.Wynik ost; DateTime ostAt; List<Dane.Odczyt> wykres = new List<Dane.Odczyt>();
        Window win, wid; System.Windows.Forms.NotifyIcon tray; DispatcherTimer zegar; DateTime nastepny, dziennikNast; bool pobiera;
        string alarmByl; DateTime alarmAt;

        void Start(bool autostart)
        {
            wykres = Dane.Historia(TimeSpan.FromHours(24));
            Tray();
            var ev = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\VelivoGlukoza.Pokaz");
            System.Threading.ThreadPool.RegisterWaitForSingleObject(ev, (o, t) => Dispatcher.BeginInvoke(new Action(Pokaz)), null, -1, false);
            if (Dane.Get("email") == null || Dane.Haslo == null) { Powitanie(); return; }
            if (Dane.Get("widzet") != "0") Widzet();
            if (!autostart) Pokaz();
            Zegar();
            Siec.Pakiet = () => (string)Dispatcher.Invoke(new Func<string>(LustroPakiet)); Siec.Scal = j => (bool)Dispatcher.Invoke(new Func<bool>(() => LustroScal(j)));
            Siec.Uzupelniono += () => Dispatcher.BeginInvoke(new Action(PoUzupelnieniu)); Siec.Start();   // 🏠 moje komputery uzupełniają sobie historię
        }

        // nowe odczyty spoza zwykłego odczytu (dziennik LibreLinkUp, inny mój komputer): wykres 24 h i otwarta historia od nowa z pliku
        async void PoUzupelnieniu()
        {
            try
            {
                var d = await Task.Run(() => Dane.Historia(TimeSpan.FromHours(24)));
                wykres = wykres.Concat(d.Where(x => !wykres.Any(y => Math.Abs((y.Ts - x.Ts).TotalMinutes) < 1))).OrderBy(x => x.Ts).ToList(); Rysuj();
                if (hist != null) { var l = await Task.Run(() => Dane.Historia(TimeSpan.FromDays(Dane.DniHistorii + 1))); if (hist != null) { histWsz = l; HistPokaz(); } }
            }
            catch (Exception ex) { Dane.Log("uzupełnianie: " + ex.Message); }
        }

        void Zegar()
        {
            zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            DateTime porzadki = DateTime.MinValue;
            zegar.Tick += (s, e) => { if (DateTime.Now.Date != porzadki) { porzadki = DateTime.Now.Date; Task.Run(() => { Dane.Przytnij(); Wpisy.Przytnij(); }); } PrzypSprawdz(); if (DateTime.Now >= nastepny && !pobiera) Odswiez(); else Licznik(); };   // porządki historii przy starcie i raz na dobę
            zegar.Start(); Odswiez();
        }

        async void Odswiez()
        {
            if (pobiera) return; pobiera = true; nastepny = DateTime.Now.AddSeconds(Math.Max(30, Dane.Num("co-ile", 60)));
            try
            {
                string email = Dane.Get("email"), has = Dane.Haslo;
                var w = await Task.Run(() => libre.Pobierz(email, has));
                if (w != null)
                {
                    ost = w; ostAt = DateTime.Now; if (w.SensorStart is DateTime ss && Dane.Get("sensor-start") != ss.ToString("s")) Dane.Put("sensor-start", ss.ToString("s"));
                    if (w.SensorSn != null && Dane.Get("sensor-sn") != w.SensorSn) { Dane.Put("sensor-sn", w.SensorSn); if (SensorDniDlaTypu(w.SensorTyp) is int sd && sd > 0) Dane.Put("sensor-dni", sd.ToString(CultureInfo.InvariantCulture)); }   // nowy sensor: typ 3 = FreeStyle Libre 2 Plus – 15 dni (sprawdzone u właściciela); inne typy – wybór ręczny, który można zmienić
                    if (w.SensorSn != null && w.SensorStart is DateTime sst0) SensorWpis(w.SensorSn, sst0);   // 📡 start sensora na wykresie
                    if (w.Wykres.Count > 0) { await Task.Run(() => Dane.DopiszHistorie(w.Wykres)); var od = w.Wykres[0].Ts; wykres = wykres.Where(x => x.Ts < od).Concat(w.Wykres).Where(x => x.Ts > DateTime.Now.AddHours(-24)).ToList(); }
                    Alarm();
                    if (DateTime.Now >= dziennikNast)   // 📒 dziennik LibreLinkUp przy starcie i co godzinę - brakujące pomiary starsze niż 12 h
                    {
                        dziennikNast = DateTime.Now.AddHours(1);
                        var dz = await Task.Run(() => libre.Dziennik());
                        if (dz != null && dz.Count > 0 && await Task.Run(() => Dane.DopiszHistorie(dz)) > 0) PoUzupelnieniu();
                    }
                }
            }
            catch (Exception ex) { Dane.Log("odświeżanie: " + ex); }
            finally { pobiera = false; }
            Pokazuj();
        }

        // ---------- alarmy: dymek + dźwięk, powtórka co 15 min, dopóki wartość jest poza progiem ----------
        // ⌛ odczyt starszy niż 15 min (sensor bez łączności, telefon wyłączony, brak internetu): wartość szara, bez alarmów nisko/wysoko na starej wartości
        DateTime? CzasOdczytu => ost == null ? (DateTime?)null : ost.Czas ?? ostAt;
        bool Stary => Logika.Stary(CzasOdczytu, DateTime.Now);
        bool staryPokazany; DateTime staryAlarm;
        void StaryAlarm()
        {
            if (Stary != staryPokazany) { staryPokazany = Stary; Pokazuj(); }
            if (!Stary || SensorAwaria != null || SensorBezOdczytu == "rozgrzewa" || DateTime.Now - staryAlarm < TimeSpan.FromMinutes(60) || CzasOdczytu is not DateTime c || DateTime.Now - c < TimeSpan.FromMinutes(20)) return;
            staryAlarm = DateTime.Now;   // jedno powiadomienie, powtórka co godzinę, dopóki nie ma nowych odczytów; przy zgłoszonej awarii i rozgrzewaniu nowego sensora - cisza (przyczyna znana)
            tray?.ShowBalloonTip(10000, "Velivo Glucose Monitor", T("⌛ Brak nowego odczytu glukozy od ") + (int)(DateTime.Now - c).TotalMinutes + T(" min – sprawdź telefon z aplikacją LibreLink, sensor i internet"), System.Windows.Forms.ToolTipIcon.Warning);
        }

        void Alarm()
        {
            if (ost?.Mg is not double mg || Stary) return; double m = Mmol(mg);
            string a = m < Nisko ? "nisko" : m > Wysoko ? "wysoko" : null;
            if (a == null) { alarmByl = null; return; }
            if (a == alarmByl && DateTime.Now - alarmAt < TimeSpan.FromMinutes(15)) return;
            alarmByl = a; alarmAt = DateTime.Now;
            if (Dane.Get("alarm-dzwiek") != "0") System.Media.SystemSounds.Hand.Play();
            tray?.ShowBalloonTip(10000, "Velivo Glucose Monitor", (a == "nisko" ? T("⚠ Nisko: ") : T("⚠ Wysoko: ")) + Fmt(mg) + " " + Jedn + " " + Strzalka(ost.Trend), System.Windows.Forms.ToolTipIcon.Warning);
        }

        // ---------- ikona przy zegarze: wartość w kolorze zakresu ----------
        System.Drawing.Icon ikona; [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        void Tray()
        {
            tray = new System.Windows.Forms.NotifyIcon { Text = "Velivo Glucose Monitor", Visible = true };
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch (Exception) { }
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            MenuTray(); Velivo.CentrumZasobnik.Podlacz(tray);
        }
        void MenuTray()
        {
            var m = new System.Windows.Forms.ContextMenuStrip { Renderer = new MenuRys(), ShowImageMargin = false, BackColor = System.Drawing.Color.FromArgb(0x1C, 0x20, 0x30), ForeColor = System.Drawing.Color.FromArgb(0xE8, 0xEA, 0xF2) };
            m.Items.Add(T("💧 Otwórz Velivo Glucose Monitor"), null, (s, e) => Pokaz());
            m.Items.Add(T("📌 Widżet na pulpicie"), null, (s, e) => { if (wid == null) Widzet(); else { wid.Close(); wid = null; Dane.Put("widzet", "0"); } });
            m.Items.Add(T("↻ Odśwież teraz"), null, (s, e) => Odswiez());
            m.Items.Add(T("📈 Historia i raporty"), null, (s, e) => Historia());
            m.Items.Add(T("💾 Kopia zapasowa historii…"), null, (s, e) => KopiaHistorii());
            m.Items.Add(T("♻ Przywróć historię z kopii…"), null, (s, e) => PrzywrocHistorie());
            var auto = new System.Windows.Forms.ToolStripMenuItem();
            void AutoTekst() => auto.Text = (Velivo.StartZWindows.Wlaczony("VelivoGlukoza") ? "✓  " : "      ") + T("Uruchamiaj z Windows");   // ✓ w tekście - menu bez marginesu nie rysuje znacznika; stan zawsze odczytany z Windows
            AutoTekst();
            auto.Click += (s, e) => { Velivo.StartZWindows.Ustaw("VelivoGlukoza", Velivo.StartZWindows.Wlaczony("VelivoGlukoza") ? null : "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --autostart"); AutoTekst(); };
            var mini = new System.Windows.Forms.ToolStripMenuItem(); void MiniTekst() => mini.Text = (Velivo.StartZWindows.Zminimalizowany("VelivoGlukoza") ? "✓  " : "      ") + T("Uruchamiaj zminimalizowany"); MiniTekst();
            mini.Click += (s, e) => { Velivo.StartZWindows.UstawZminimalizowany("VelivoGlukoza", !Velivo.StartZWindows.Zminimalizowany("VelivoGlukoza")); MiniTekst(); };
            m.Opening += (s, e) => { AutoTekst(); MiniTekst(); };
            m.Items.Add(auto); m.Items.Add(mini);
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            m.Items.Add(T("✕ Zamknij Velivo Glucose Monitor"), null, (s, e) => { tray.Visible = false; Shutdown(); });
            tray.ContextMenuStrip = m;
        }
        sealed class MenuRys : System.Windows.Forms.ToolStripProfessionalRenderer   // menu w kolorach Velivo (nigdy domyślne podświetlenie Windows)
        {
            protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e) { using var b = new System.Drawing.SolidBrush(e.Item.Selected ? System.Drawing.Color.FromArgb(0x4C, 0x38, 0x8C) : System.Drawing.Color.FromArgb(0x1C, 0x20, 0x30)); e.Graphics.FillRectangle(b, new System.Drawing.Rectangle(System.Drawing.Point.Empty, e.Item.Size)); }
            protected override void OnRenderToolStripBackground(System.Windows.Forms.ToolStripRenderEventArgs e) { using var b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0x1C, 0x20, 0x30)); e.Graphics.FillRectangle(b, e.AffectedBounds); }
            protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e) { using var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0x55, 0x7C, 0x5C, 0xFF)); e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1); }
            protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e) { e.TextColor = System.Drawing.Color.FromArgb(0xE8, 0xEA, 0xF2); base.OnRenderItemText(e); }
        }
        // zaokrąglony kafelek w kolorze zakresu, biała wartość i strzałka trendu w rogu (jak Glucose Monitor)
        void TrayIkona()
        {
            var sbo = SensorBezOdczytu;
            if (sbo != null)
            {   // ⚠ awaria / ⌛ nowy sensor się rozgrzewa – kafelek ze znakiem zamiast starej wartości
                try
                {
                    bool aw = sbo == "awaria"; using var bmp = new System.Drawing.Bitmap(32, 32);
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(System.Drawing.Color.Transparent);
                        using (var p = new System.Drawing.Drawing2D.GraphicsPath()) using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.PointF(0, 0), new System.Drawing.PointF(0, 32), aw ? System.Drawing.Color.FromArgb(255, 80, 40) : System.Drawing.Color.FromArgb(46, 211, 198), aw ? System.Drawing.Color.FromArgb(180, 0, 0) : System.Drawing.Color.FromArgb(20, 120, 115)))
                        { p.AddArc(0, 0, 12, 12, 180, 90); p.AddArc(20, 0, 12, 12, 270, 90); p.AddArc(20, 20, 12, 12, 0, 90); p.AddArc(0, 20, 12, 12, 90, 90); p.CloseFigure(); g.FillPath(br, p); }
                        if (aw) { using var pt = new System.Drawing.Drawing2D.GraphicsPath(); pt.AddPolygon(new[] { new System.Drawing.PointF(16, 4), new System.Drawing.PointF(28, 27), new System.Drawing.PointF(4, 27) }); g.FillPath(System.Drawing.Brushes.White, pt);
                                  using var pr = new System.Drawing.Pen(System.Drawing.Color.FromArgb(200, 0, 0), 3f); using var bk = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(200, 0, 0)); g.DrawLine(pr, 16, 11, 16, 19); g.FillEllipse(bk, 14.4f, 21.2f, 3.2f, 3.2f); }
                        else { using var pw = new System.Drawing.Pen(System.Drawing.Color.White, 2.4f); g.DrawEllipse(pw, 6, 6, 20, 20); g.DrawLine(pw, 16, 16, 16, 10); g.DrawLine(pw, 16, 16, 21, 18); }
                    }
                    var h = bmp.GetHicon(); var stara = ikona; ikona = System.Drawing.Icon.FromHandle(h); tray.Icon = ikona;
                    if (stara != null) { DestroyIcon(stara.Handle); stara.Dispose(); }
                }
                catch (Exception ex) { Dane.Log("ikona: " + ex.Message); }
                var tip0 = "Velivo Glucose Monitor – " + (sbo == "awaria" ? T("awaria sensora lub brak połączenia") : T("nowy sensor – rozgrzewa się")); tray.Text = tip0.Length > 63 ? tip0.Substring(0, 63) : tip0;
                return;
            }
            if (ost?.Mg is not double mg) return;
            try
            {
                int z = Strefa(mg); var (c1, c2) = Stary ? (System.Drawing.Color.FromArgb(140, 140, 150), System.Drawing.Color.FromArgb(80, 80, 90)) : z <= 1 ? (System.Drawing.Color.FromArgb(255, 80, 40), System.Drawing.Color.FromArgb(180, 0, 0)) : z == 2 ? (System.Drawing.Color.FromArgb(60, 200, 80), System.Drawing.Color.FromArgb(0, 120, 40)) : z == 3 ? (System.Drawing.Color.FromArgb(255, 180, 0), System.Drawing.Color.FromArgb(180, 100, 0)) : (System.Drawing.Color.FromArgb(255, 60, 60), System.Drawing.Color.FromArgb(160, 0, 0));
                string t = MgDl ? Math.Round(mg).ToString() : Math.Round(Mmol(mg), 1).ToString("0.0", CultureInfo.InvariantCulture); int tr = Tempo(wykres) is double tt ? TrendZ(tt) : ost.Trend;
                using var bmp = new System.Drawing.Bitmap(32, 32);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(System.Drawing.Color.Transparent);
                    using (var p = new System.Drawing.Drawing2D.GraphicsPath()) using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.PointF(0, 0), new System.Drawing.PointF(0, 32), c1, c2))
                    { p.AddArc(0, 0, 12, 12, 180, 90); p.AddArc(20, 0, 12, 12, 270, 90); p.AddArc(20, 20, 12, 12, 0, 90); p.AddArc(0, 20, 12, 12, 90, 90); p.CloseFigure(); g.FillPath(br, p); }
                    using var sf = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center, LineAlignment = System.Drawing.StringAlignment.Center };
                    using (var f = new System.Drawing.Font("Segoe UI", t.Length >= 4 ? 10f : 13f, System.Drawing.FontStyle.Bold)) g.DrawString(t, f, System.Drawing.Brushes.White, new System.Drawing.RectangleF(0, 1, 32, 26), sf);
                    var a = tr == 3 ? "" : Strzalka(tr);
                    if (a.Length > 0) using (var fa = new System.Drawing.Font("Segoe UI", 7f, System.Drawing.FontStyle.Bold)) using (var sr = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Far, LineAlignment = System.Drawing.StringAlignment.Far }) g.DrawString(a, fa, System.Drawing.Brushes.White, new System.Drawing.RectangleF(0, 0, 31, 31), sr);
                }
                var h = bmp.GetHicon(); var stara = ikona; ikona = System.Drawing.Icon.FromHandle(h); tray.Icon = ikona;
                if (stara != null) { DestroyIcon(stara.Handle); stara.Dispose(); }
            }
            catch (Exception ex) { Dane.Log("ikona: " + ex.Message); }
            var tip = "Velivo Glucose Monitor – " + Fmt(mg) + " " + Jedn + " " + Strzalka(ost.Trend); tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        // ---------- kontrolki w stylu Velivo ----------
        static TextBlock Txt(string t, double s = 13, Brush c = null, bool b = false) => new TextBlock { Text = t, FontSize = s, Foreground = c ?? Fg, FontWeight = b ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        static Border Karta(UIElement c, Thickness? p = null) => new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = p ?? new Thickness(16, 12, 16, 12), Child = c };
        static Border Przycisk(string t, Action a, bool akcent = false, string tip = null, Brush tlo = null, Brush tloH = null)
        {
            tlo ??= akcent ? Acc : Btn; tloH ??= akcent ? AccH : BtnH;
            var b = new Border { Background = tlo, CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Child = Txt(t, 13, Brushes.White), ToolTip = tip };
            b.MouseEnter += (s, e) => b.Background = tloH; b.MouseLeave += (s, e) => b.Background = tlo;
            b.MouseLeftButtonUp += (s, e) => a(); return b;
        }
        static Border Wybor(string[] opcje, int wybrana, Action<int> zmien)   // segmenty (PL / EN, mmol/L / mg/dL, 3 h / 12 h…)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < opcje.Length; i++)
            {
                int k = i; var s = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 4, 11, 5), Cursor = Cursors.Hand, Background = i == wybrana ? Acc : Brushes.Transparent, Child = Txt(opcje[i], 12.5, i == wybrana ? Brushes.White : Dim) };
                if (i != wybrana) { s.MouseEnter += (a, e) => s.Background = BtnH; s.MouseLeave += (a, e) => s.Background = Brushes.Transparent; }
                s.MouseLeftButtonUp += (a, e) => zmien(k); sp.Children.Add(s);
            }
            return new Border { Background = Seg, CornerRadius = new CornerRadius(9), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left, Child = sp };
        }

        // ---------- główne okno (16:9) ----------
        TextBlock wartosc, strz, jedn, czasTxt, statusTxt, trendTxt, progTxt, nastTxt, bladTxt, aktTxt, sensorTxt; Border sensorPasek; Border statusB; Grid stat; Canvas wyk; int zakresH = 12;
        void Pokaz()
        {
            if (Dane.Get("email") == null || Dane.Haslo == null) { Powitanie(); return; }
            if (win != null) { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); return; }
            var wa = SystemParameters.WorkArea;
            win = new Window { Title = "Velivo Glucose Monitor", Width = Math.Min(1180, wa.Width - 20), Height = Math.Min(830, wa.Height - 20), MinWidth = 900, MinHeight = 520, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            Velivo.VelivoTlo.Podpis(win);   // ✍ podpis autora
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            win.Closing += (s, e) => { e.Cancel = true; win.Hide(); };   // zamknięcie okna = do zasobnika; program kończy menu ikony
            Zbuduj(); win.Show(); Pokazuj();
        }
        void Zbuduj()
        {
            var g = new Grid { Margin = new Thickness(14) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            // lewa kolumna: teraz, statystyki 12 h, ustawienia
            var lew = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            czasTxt = Txt("", 12.5, Dim); wartosc = Txt("–", 64, Fg, true); wartosc.FontFamily = new FontFamily("Segoe UI Semibold"); wartosc.TextWrapping = TextWrapping.NoWrap;
            strz = Txt("", 36); strz.Margin = new Thickness(10, 0, 8, 0); strz.VerticalAlignment = VerticalAlignment.Center; jedn = Txt(Jedn, 13, Dim); jedn.VerticalAlignment = VerticalAlignment.Bottom; jedn.Margin = new Thickness(0, 0, 0, 14);
            var wr = new StackPanel { Orientation = Orientation.Horizontal }; wr.Children.Add(wartosc); wr.Children.Add(strz); wr.Children.Add(jedn);
            statusTxt = Txt("", 12.5); statusB = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 8, 0), Child = statusTxt };
            trendTxt = Txt("", 12.5); var tb = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 4, 10, 5), Background = Seg, Child = trendTxt };
            var sr = new WrapPanel(); sr.Children.Add(statusB); sr.Children.Add(tb);
            progTxt = Txt("", 12.5, Dim); progTxt.Margin = new Thickness(0, 10, 0, 0); nastTxt = Txt("", 12.5, Dim);
            bladTxt = Txt("", 12.5, Hi); bladTxt.Margin = new Thickness(0, 6, 0, 0);
            aktTxt = Txt("", 12.5, Fg); aktTxt.Margin = new Thickness(0, 6, 0, 2); aktTxt.TextWrapping = TextWrapping.NoWrap; aktTxt.TextTrimming = TextTrimming.CharacterEllipsis; DockPanel.SetDock(aktTxt, Dock.Bottom); aktTxt.Cursor = Cursors.Hand; aktTxt.ToolTip = T("Szacunek z czasu działania insuliny – kliknij, aby zobaczyć i zmienić ustawienia"); aktTxt.MouseLeftButtonUp += (s, e) => CzasDzialania();   // insulina aktywna – jedna linijka pod wykresem (lewa kolumna się mieści)
            var teraz = new StackPanel(); foreach (var x in new UIElement[] { czasTxt, wr, sr, progTxt, nastTxt, bladTxt }) teraz.Children.Add(x);
            lew.Children.Add(Karta(teraz)); lew.Children.Add(new Border { Height = 12 });
            stat = new Grid(); for (int i = 0; i < 2; i++) stat.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < 3; i++) stat.RowDefinitions.Add(new RowDefinition());
            lew.Children.Add(Karta(stat)); lew.Children.Add(new Border { Height = 12 });
            var ust = new StackPanel();
            void Wiersz(string n, UIElement c) { var d = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); var l = Txt(n, 12, Dim); l.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(l); ust.Children.Add(d); }
            Wiersz(T("Język"), Wybor(new[] { "PL", "EN" }, Velivo.Jezyk.EnG ? 1 : 0, i => { Velivo.Jezyk.EnG = i == 1; Dane.Put("jezyk", Velivo.Jezyk.EnG ? "en" : "pl"); Zbuduj(); Pokazuj(); MenuTray(); wid?.Close(); wid = null; if (Dane.Get("widzet") != "0") Widzet(); }));
            Wiersz(T("Jednostka"), Wybor(new[] { "mmol/L", "mg/dL" }, MgDl ? 1 : 0, i => { Dane.Put("mgdl", i == 1 ? "1" : "0"); Zbuduj(); Pokazuj(); }));
            Wiersz(T("Alarm (mmol/L)"), Progi());
            var co = new TextBox { Text = Math.Max(30, Dane.Num("co-ile", 60)).ToString(CultureInfo.InvariantCulture), Width = 56, Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(4, 2, 4, 2), TextAlignment = TextAlignment.Center, ToolTip = T("Co ile sekund pobierać odczyt z LibreLinkUp (najmniej 30; sensor podaje nowy odczyt co minutę)") };
            co.TextChanged += (s, e) => { if (int.TryParse(co.Text.Trim(), out var v) && v >= 30 && v <= 3600 && v != (int)Dane.Num("co-ile", 60)) { Dane.PutNum("co-ile", v); nastepny = DateTime.Now.AddSeconds(v); } };   // zapis od razu: przyciski okna nie zabierają kursora z pola
            co.LostKeyboardFocus += (s, e) => co.Text = Math.Max(30, Dane.Num("co-ile", 60)).ToString(CultureInfo.InvariantCulture);
            co.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
            Wiersz(T("Odświeżanie (sekundy)"), co);
            var sw = new Border(); void SWyb() => sw.Child = Wybor(new[] { T("14 dni"), T("15 dni") }, SensorDniPracy == 15 ? 1 : 0, i => { Dane.Put("sensor-dni", i == 1 ? "15" : "14"); SWyb(); SensorPokaz(); }); SWyb();
            sw.ToolTip = T("Ile dni działa Twój sensor: FreeStyle Libre 2 i Libre 3 – 14 dni, Libre 2 Plus i Libre 3 Plus – 15 dni (sprawdź na opakowaniu)");
            Wiersz(T("Sensor"), sw);
            sensorPasek = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Background = Ok }; var tor = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Seg, Margin = new Thickness(0, 2, 0, 3), Child = sensorPasek };   // wąski pasek: ile z czasu pracy sensora minęło
            sensorTxt = Txt("", 11.5, Dim); ust.Children.Add(tor); ust.Children.Add(sensorTxt);
            lew.Children.Add(Karta(ust, new Thickness(14, 10, 14, 10)));
            najbl = new StackPanel(); lew.Children.Add(new Border { Height = 12 }); lew.Children.Add(Karta(najbl, new Thickness(14, 10, 14, 10))); NajblizszePokaz();   // ⏰ najbliższe przypomnienia
            g.Children.Add(lew);
            // prawa kolumna: wykres + przyciski
            var pr = new DockPanel(); Grid.SetColumn(pr, 1);
            var przy = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(przy, Dock.Bottom);   // węższe okno - przyciski w drugim rzędzie, nic nie ucięte
            przy.Children.Add(Przycisk(T("📌 Widżet"), () => { if (wid == null) Widzet(); else { wid.Close(); wid = null; Dane.Put("widzet", "0"); } }, false, T("Pokaż albo schowaj widżet na pulpicie")));
            przy.Children.Add(Przycisk(T("📈 Historia i raporty"), Historia, true, T("Wykres z wielu dni, profil dobowy, średnie godzinowe, dziennik odczytów i raport dla lekarza (PDF, HTML, CSV)")));
            przy.Children.Add(Przycisk(T("⚖❤ Waga i ciśnienie"), WagaCisnienie, false, T("Wykresy wagi i ciśnienia z ostatnimi pomiarami, zmianą i średnią")));
            przy.Children.Add(Przycisk(T("＋ Wpis"), () => NowyWpis(), false, T("Insulina szybka lub długa, pomiar glukometrem, waga, ciśnienie – pojawia się na wykresie i w dzienniku"), Zielony, ZielonyH));
            przy.Children.Add(Przycisk(T("⏰ Przypomnienia"), Przypomnienia_Okno, false, T("Przypomnienia o insulinie, lekach, pomiarach i wymianie sensora")));
            przy.Children.Add(Przycisk(T("↻ Odśwież"), Odswiez, false, T("Pobierz odczyt teraz (zwykle co minutę sam)")));
            przy.Children.Add(Przycisk(T("👤 Konto"), () => { if (MessageBox.Show(win, T("Wylogować z LibreLinkUp na tym komputerze? Program poprosi o e-mail i hasło."), "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { Dane.Haslo = null; win.Hide(); wid?.Close(); wid = null; zegar?.Stop(); Powitanie(); } }, false, T("Zmień konto LibreLinkUp")));
            pr.Children.Add(przy);
            var gora = new DockPanel(); var zak = Wybor(new[] { "3 h", "6 h", "12 h", "24 h" }, Array.IndexOf(new[] { 3, 6, 12, 24 }, zakresH), i => { zakresH = new[] { 3, 6, 12, 24 }[i]; Zbuduj(); Pokazuj(); });
            DockPanel.SetDock(zak, Dock.Right); gora.Children.Add(zak); gora.Children.Add(Txt(T("Ostatnie godziny"), 16, Fg, true));
            wyk = new Canvas { ClipToBounds = true, Margin = new Thickness(0, 10, 0, 0) }; wyk.SizeChanged += (s, e) => Rysuj();
            var leg = Txt(T("Kolor linii: zielony – w normie (3,9–10,0) · żółty – wysoko · czerwony – nisko · ┅ prognoza 15 min · najedź myszą – wartość i godzina"), 12, Dim); DockPanel.SetDock(leg, Dock.Bottom);
            var wd = new DockPanel(); DockPanel.SetDock(gora, Dock.Top); wd.Children.Add(gora); wd.Children.Add(leg); wd.Children.Add(aktTxt); wd.Children.Add(wyk);
            pr.Children.Add(Karta(wd, new Thickness(14, 12, 14, 10)));
            g.Children.Add(pr);
            win.Content = g;
        }
        UIElement Progi()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            TextBox Pole(string k, double v) { var t = new TextBox { Text = v.ToString("0.0", Kul), Width = 44, Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(4, 2, 4, 2), TextAlignment = TextAlignment.Center };
                t.TextChanged += (s, e) => { if (double.TryParse(t.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 1 && d < 30) Dane.PutNum(k, Math.Round(d, 1)); };   // zapis od razu, jak odświeżanie
                t.LostKeyboardFocus += (s, e) => t.Text = Dane.Num(k, v).ToString("0.0", Kul);
                t.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); }; return t; }
            sp.Children.Add(Txt("↓ ", 12.5, Bad)); sp.Children.Add(Pole("alarm-nisko", Nisko)); sp.Children.Add(Txt("   ↑ ", 12.5, Hi)); sp.Children.Add(Pole("alarm-wysoko", Wysoko));
            sp.ToolTip = T("Alarm (dźwięk i dymek przy zegarze), gdy glukoza spadnie poniżej albo wzrośnie powyżej tych wartości; powtarzany co 15 min"); return sp;
        }

        // odświeżenie widoku po nowym odczycie (okno, widżet, ikona)
        void Pokazuj()
        {
            TrayIkona(); WidzetPokaz();
            if (win == null || wartosc == null) return;
            bladTxt.Text = libre.Blad ?? ""; win.Title = "Velivo Glucose Monitor" + (libre.Pacjent is string p && p.Length > 0 ? " – " + p : "");
            if (ost?.Mg is double mg)
            {
                bool st = Stary; var c = st ? Dim : Kolor(mg); var tempo = st ? null : Tempo(wykres); int tr = st ? 0 : tempo is double tt ? TrendZ(tt) : ost.Trend;
                wartosc.Text = Fmt(mg); wartosc.Foreground = c; strz.Text = Strzalka(tr); strz.Foreground = c; jedn.Text = Jedn;
                statusTxt.Text = "● " + (st ? T("Brak nowego odczytu") : Status(mg)); statusTxt.Foreground = c; statusB.Background = new SolidColorBrush(Color.FromArgb(0x26, ((SolidColorBrush)c).Color.R, ((SolidColorBrush)c).Color.G, ((SolidColorBrush)c).Color.B));
                trendTxt.Text = TrendTekst(tr) + (tempo is double t2 ? " · " + (t2 >= 0 ? "+" : "") + (MgDl ? Math.Round(t2 * 5).ToString() : Math.Round(Mmol(t2 * 5), 1).ToString("0.0", Kul)) + T(" / 5 min") : "");
                if (st) { statusTxt.Foreground = Hi; statusB.Background = new SolidColorBrush(Color.FromArgb(0x26, 0xFC, 0xD3, 0x4D)); trendTxt.Text = T("ostatnia wartość, nieaktualna"); }
                progTxt.Text = st ? T("Sprawdź telefon z aplikacją LibreLink, sensor i internet. Alarmy nisko/wysoko czekają na nowy odczyt.") : tempo is double t3 ? T("Prognoza: ok. ") + Fmt(Math.Max(40, Math.Min(400, mg + t3 * 15))) + " " + Jedn + T(" za 15 min") : "";
            }
            else { wartosc.Text = "–"; wartosc.Foreground = Dim; strz.Text = ""; czasTxt.Text = T("Czekam na pierwszy odczyt…"); statusTxt.Text = ""; statusB.Background = Brushes.Transparent; trendTxt.Text = ""; progTxt.Text = ""; }
            AktywnaPokaz(); SensorPokaz(); Statystyki(); Rysuj(); Licznik();
        }
        void Licznik()
        {
            StaryAlarm(); SensorAlarm();
            if (nastTxt != null) nastTxt.Text = T("Następny odczyt za ") + Math.Max(0, (int)(nastepny - DateTime.Now).TotalSeconds) + " s";
            if (czasTxt != null && CzasOdczytu is DateTime c) { var w = DateTime.Now - c; czasTxt.Text = T("Odczyt z ") + c.ToString("HH:mm") + " (" + (w.TotalMinutes < 1 ? T("przed chwilą") : (int)w.TotalMinutes + T(" min temu")) + ")"; czasTxt.Foreground = Stary ? Hi : Dim; }   // wiek odczytu – jak w dawnym Glucose Monitor
        }

        void Statystyki()
        {
            stat.Children.Clear(); var l = wykres.Where(x => x.Ts > DateTime.Now.AddHours(-12)).Select(x => x.Mg).ToList();
            void Pole(int r, int c, string n, string v, Brush b) { var s = new StackPanel { Margin = new Thickness(0, 2, 0, 4) }; s.Children.Add(Txt(n, 11.5, Dim)); s.Children.Add(Txt(v, 20, b, true)); Grid.SetRow(s, r); Grid.SetColumn(s, c); stat.Children.Add(s); }
            if (l.Count < 2) { Pole(0, 0, T("Statystyki 12 h"), "–", Dim); return; }
            double avg = l.Average(), sd = Math.Sqrt(l.Sum(x => (x - avg) * (x - avg)) / l.Count), tir = 100.0 * l.Count(x => Mmol(x) >= 3.9 && Mmol(x) <= 10) / l.Count;
            Pole(0, 0, T("Min 12 h"), Fmt(l.Min()), Kolor(l.Min())); Pole(0, 1, T("Średnia 12 h"), Fmt(avg), Fg);
            Pole(1, 0, T("Max 12 h"), Fmt(l.Max()), Kolor(l.Max())); Pole(1, 1, T("eHbA1c"), ((avg + 46.7) / 28.7).ToString("0.0", Kul) + " %", Fg);   // wzór ADAG
            Pole(2, 0, T("W normie (TIR)"), Math.Round(tir) + " %", tir >= 70 ? Ok : Hi); Pole(2, 1, T("Zmienność (CV)"), Math.Round(100 * sd / avg) + " %", sd / avg <= 0.36 ? Fg : Hi);
        }

        void Rysuj() { if (wyk == null) return; var doT = DateTime.Now.AddHours(Math.Max(1 / 3.0, zakresH / 4.0)); Wykres(wyk, wykres, DateTime.Now.AddMinutes(20).AddHours(-zakresH), doT, Tempo(wykres), UsunWpis); }   // ⏰ ćwierć zakresu w przód – dzisiejsze przypomnienia widać, zanim nadejdą

        // ---------- widżet: ramka Velivo, wartość + strzałka w kolorze zakresu; wielkość Ctrl + kółko, widoczność kółkiem ----------
        TextBlock wW, wS, wJ; StackPanel wI; Canvas wP, wC; Polyline wPl; System.Windows.Threading.DispatcherTimer wPt; double wPf;   // wP: żywa linia pulsu (przypomnienie)
        void Widzet()
        {
            Dane.Put("widzet", "1");
            double S = Math.Max(90, Math.Min(320, Dane.Num("widzet-r", 150)));
            wid = new Window { Title = "Velivo Glucose Monitor – " + T("widżet"), Width = S, Height = S * 0.36, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = Dane.Get("widzet-top") != "0", Opacity = Math.Max(0.1, Math.Min(1, Dane.Num("widzet-alfa", 1))) };
            var wa = SystemParameters.WorkArea; wid.Left = Dane.Num("widzet-x", wa.Right - S - 20); wid.Top = Dane.Num("widzet-y", wa.Top + 20);
            if (wid.Left < SystemParameters.VirtualScreenLeft || wid.Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40 || wid.Top < SystemParameters.VirtualScreenTop || wid.Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40) { wid.Left = wa.Right - S - 20; wid.Top = wa.Top + 20; }   // odłączony monitor - widżet wraca na główny ekran
            var c = new Canvas { Width = 100, Height = 36 };
            c.Children.Add(new Rectangle { Width = 98, Height = 34, RadiusX = 9, RadiusY = 9, StrokeThickness = 1.6, Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Stroke = new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0), Margin = new Thickness(1) });   // tło 1/255: niewidoczne, a widżet da się chwycić myszą
            wW = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom, Text = "–", Foreground = Dim }; wS = new TextBlock { FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 0, 3, 1), VerticalAlignment = VerticalAlignment.Bottom }; wJ = new TextBlock { FontSize = 9, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3), VerticalAlignment = VerticalAlignment.Bottom };
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 0.9 } };
            r.Children.Add(wW); r.Children.Add(wS); r.Children.Add(wJ);
            var vb = new Viewbox { Width = 88, Height = 26, Child = r }; Canvas.SetLeft(vb, 6); Canvas.SetTop(vb, 5); c.Children.Add(vb);
            wPl = new Polyline { StrokeThickness = 0.7, StrokeLineJoin = PenLineJoin.Round, Stroke = new SolidColorBrush(Color.FromRgb(0x9B, 0x82, 0xFF)) };
            wP = new Canvas { Width = 18, Height = 7, Visibility = Visibility.Collapsed, ClipToBounds = true }; wP.Children.Add(wPl);   // przypomnienie: mała żywa linia jak monitor w szpitalu, nad jednostką
            Canvas.SetTop(wP, 1.5); c.Children.Add(wP);
            wI = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Canvas.SetTop(wI, -0.5); c.Children.Add(wI);   // ikony rodzajów czekających przypomnień (💉 💊 ❤ ⚖ …) przed linią pulsu, każda miga osobno
            wC = new Canvas { Width = 7, Height = 7, Visibility = Visibility.Collapsed };   // 📡 sensor kończy pracę: mały krążek sensora (jak Libre) w lewym górnym rogu, miga
            wC.Children.Add(new Ellipse { Width = 7, Height = 7, StrokeThickness = 0.9, Stroke = Brushes.White, Fill = new RadialGradientBrush(Color.FromRgb(0xFF, 0xB3, 0x47), Color.FromRgb(0xE0, 0x5A, 0x2B)) });
            var srd = new Ellipse { Width = 2.2, Height = 2.2, Fill = Brushes.White }; Canvas.SetLeft(srd, 2.4); Canvas.SetTop(srd, 2.4); wC.Children.Add(srd);
            Canvas.SetLeft(wC, 4); Canvas.SetTop(wC, 3); c.Children.Add(wC);
            wid.Content = new Viewbox { Child = c, Stretch = Stretch.Uniform };
            wid.ToolTip = T("Velivo Glucose Monitor – dwuklik: okno · Ctrl + kółko: wielkość · kółko: widoczność · prawy przycisk: menu");
            Velivo.WidzetMagnes.Podlacz(wid, (l, t) => { Dane.PutNum("widzet-x", l); Dane.PutNum("widzet-y", t); }, Pokaz);
            void Rozmiar(double n) { n = Math.Round(Math.Max(90, Math.Min(320, n))); double d = (n - wid.Width) / 2; wid.Left -= d; wid.Top -= d * 0.36; wid.Width = n; wid.Height = n * 0.36; Dane.PutNum("widzet-r", n); }
            void Alfa(double v) { wid.Opacity = Math.Round(Math.Max(0.1, Math.Min(1, v)), 2); Dane.PutNum("widzet-alfa", wid.Opacity); }
            wid.MouseWheel += (s, e) => { if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) Rozmiar(wid.Width + e.Delta / 120.0 * 10); else Alfa(wid.Opacity + (e.Delta > 0 ? 0.05 : -0.05)); };
            wid.ContextMenu = MenuWidzetu(Rozmiar, Alfa);
            wid.Show(); WidzetPokaz();
        }
        ContextMenu MenuWidzetu(Action<double> rozmiar, Action<double> alfa)
        {
            var mt = new ControlTemplate(typeof(ContextMenu)); var mb = new FrameworkElementFactory(typeof(Border)); mb.SetValue(Border.BackgroundProperty, B(0x1C, 0x20, 0x30)); mb.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x66, 0x7C, 0x5C, 0xFF))); mb.SetValue(Border.BorderThicknessProperty, new Thickness(1)); mb.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); mb.SetValue(Border.PaddingProperty, new Thickness(4));
            mb.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); mt.VisualTree = mb;
            var it = new ControlTemplate(typeof(MenuItem)); var ib = new FrameworkElementFactory(typeof(Border), "bd"); ib.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); ib.SetValue(Border.PaddingProperty, new Thickness(10, 6, 14, 6)); ib.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var ic = new FrameworkElementFactory(typeof(ContentPresenter)); ic.SetValue(ContentPresenter.ContentSourceProperty, "Header"); ib.AppendChild(ic); it.VisualTree = ib;
            var hv = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; hv.Setters.Add(new Setter(Border.BackgroundProperty, B(0x4C, 0x38, 0x8C), "bd")); it.Triggers.Add(hv);
            var ist = new Style(typeof(MenuItem)); ist.Setters.Add(new Setter(Control.TemplateProperty, it)); ist.Setters.Add(new Setter(Control.ForegroundProperty, B(0xE8, 0xEA, 0xF2))); ist.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            var cm = new ContextMenu { Template = mt, HasDropShadow = true }; cm.Resources.Add(typeof(MenuItem), ist);
            void It(string h, Action a) { var mi = new MenuItem { Header = h }; mi.Click += (s, e) => a(); cm.Items.Add(mi); }
            It(T("💧 Otwórz Velivo Glucose Monitor"), Pokaz);
            It((wid.Topmost ? "✔ " : "    ") + T("📌 Zawsze na wierzchu"), () => { wid.Topmost = !wid.Topmost; Dane.Put("widzet-top", wid.Topmost ? "1" : "0"); wid.ContextMenu = MenuWidzetu(rozmiar, alfa); });
            Slider Suwak(double min, double max, double v, Action<double> f) { var s = new Slider { Minimum = min, Maximum = max, Value = v, Width = 130, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; s.ValueChanged += (a, e) => f(e.NewValue); return s; }
            var w1 = new StackPanel { Orientation = Orientation.Horizontal }; w1.Children.Add(new TextBlock { Text = T("↔ Wielkość"), Width = 92, VerticalAlignment = VerticalAlignment.Center }); w1.Children.Add(Suwak(90, 320, wid.Width, rozmiar)); cm.Items.Add(new MenuItem { Header = w1, StaysOpenOnClick = true });
            var w2 = new StackPanel { Orientation = Orientation.Horizontal }; w2.Children.Add(new TextBlock { Text = T("◐ Widoczność"), Width = 92, VerticalAlignment = VerticalAlignment.Center }); w2.Children.Add(Suwak(0.1, 1, wid.Opacity, alfa)); cm.Items.Add(new MenuItem { Header = w2, StaysOpenOnClick = true });
            It(T("✕ Zamknij widżet z pulpitu"), () => { wid.Close(); wid = null; Dane.Put("widzet", "0"); });
            return cm;
        }
        void WidzetPokaz()
        {
            if (wid == null || wW == null) return;
            var sbo = SensorBezOdczytu;   // bez świeżego odczytu: awaria albo rozgrzewanie nowego sensora – zamiast starej wartości
            if (sbo == "awaria") { wW.Text = "⚠"; wS.Text = ""; wJ.Text = T("brak sensora"); wid.ToolTip = T("awaria sensora lub brak połączenia"); wW.Foreground = wJ.Foreground = Bad; }
            else if (sbo == "rozgrzewa") { wW.Text = "⌛"; wS.Text = ""; wJ.Text = T("nowy sensor"); wW.Foreground = wJ.Foreground = Tq; }
            else if (ost?.Mg is double mg) { bool st = Stary; var c = st ? Dim : Kolor(mg); int tr = st ? 0 : Tempo(wykres) is double t ? TrendZ(t) : ost.Trend; wW.Text = Fmt(mg); wS.Text = st ? "⌛" : Strzalka(tr); wJ.Text = Jedn; wW.Foreground = wS.Foreground = wJ.Foreground = c; }
            else { wW.Text = "–"; wS.Text = ""; wJ.Text = Jedn; wW.Foreground = wJ.Foreground = Dim; }
            bool alarm = ost?.Mg is double m2 && !Stary && (Mmol(m2) < Nisko || Mmol(m2) > Wysoko);   // przy alarmie liczba miga
            int se = SensorStart is DateTime sst && SensorAwaria == null ? SensorEtap(sst, SensorDniPracy, DateTime.Now) : 0;
            if (se > 0 && Dane.Get("sensor-wiem") == SensorWiemId((DateTime)SensorStart, se)) se = 0;   // „Wiem, OK” - nie miga do następnego etapu
            if (wC != null && (se > 0) != (wC.Visibility == Visibility.Visible))
            {
                if (se > 0) { wC.Visibility = Visibility.Visible; wC.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.25, TimeSpan.FromSeconds(1.2)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }); }
                else { wC.BeginAnimation(UIElement.OpacityProperty, null); wC.Visibility = Visibility.Collapsed; }
            }
            if (wid != null && !PrzypominaTeraz && sbo != "awaria") wid.ToolTip = se > 0 && SensorStart is DateTime sk ? T("📡 Sensor kończy pracę ") + SensorKoniec(sk, SensorDniPracy).ToString("dd.MM HH:mm") + T(" – przygotuj nowy") : T("Velivo Glucose Monitor – dwuklik: okno · Ctrl + kółko: wielkość · kółko: widoczność · prawy przycisk: menu");
            if (wP != null && wJ.IsLoaded) { var px = Math.Max(0, Math.Min(92, wJ.TranslatePoint(new Point(wJ.ActualWidth / 2, 0), (UIElement)wP.Parent).X - 9)); Canvas.SetLeft(wP, px); }   // nad środkiem jednostki
            if (wI != null)
            {
                var czeka = przypOkna.Values.Select(o => o.Tag as Przyp).Where(p => p != null).ToList();
                var ik = czeka.Select(p => Ikona(p.Rodzaj)).Distinct().Take(3).ToList();
                if (!ik.SequenceEqual(wI.Children.OfType<TextBlock>().Select(t => t.Text)))   // tylko przy zmianie - animacje trwają nieprzerwane
                {
                    wI.Children.Clear();
                    for (int n = 0; n < ik.Count; n++)
                    {
                        var t = new TextBlock { Text = ik[n], FontSize = 6.5, Foreground = wPl.Stroke, Margin = new Thickness(0, 0, 1, 0) };
                        t.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(0.8 + 0.35 * n)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });   // każda ikona we własnym rytmie
                        wI.Children.Add(t);
                    }
                }
                wI.Visibility = ik.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                Canvas.SetLeft(wI, Math.Max(0, (double.IsNaN(Canvas.GetLeft(wP)) ? 41 : Canvas.GetLeft(wP)) - 8 * ik.Count));   // przed linią pulsu
                if (czeka.Count > 0) wid.ToolTip = string.Join("\n", czeka.Select(p => Ikona(p.Rodzaj) + " " + (NazwaP(p) + " " + p.Dawka).Trim())) + "\n" + T("Twoje przypomnienie (ustawione przez Ciebie) czeka na potwierdzenie – okienko jest przy zegarze. To nie jest alarm.");
            }
            if (wP != null && PrzypominaTeraz != (wP.Visibility == Visibility.Visible))   // przypomnienie: ikona nad jednostką miga delikatnie
            {
                if (PrzypominaTeraz) { wP.Visibility = Visibility.Visible; wPt ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(50), System.Windows.Threading.DispatcherPriority.Background, (s, e) => PulsKlatka(), Dispatcher); wPt.Start(); }
                else { wPt?.Stop(); wP.Visibility = Visibility.Collapsed; }
            }
            if (alarm && wW.Tag == null) { var an = new System.Windows.Media.Animation.DoubleAnimation(1, 0.35, TimeSpan.FromSeconds(0.6)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }; wW.BeginAnimation(UIElement.OpacityProperty, an); wW.Tag = an; }
            else if (!alarm && wW.Tag != null) { wW.BeginAnimation(UIElement.OpacityProperty, null); wW.Tag = null; }
        }

        void PulsKlatka()   // spokojna fala jak na oscyloskopie, kolory Velivo (fiolet ↔ turkus) – sygnał przypomnienia, nie alarm
        {
            wPf += 0.05; var pts = new PointCollection();
            for (int x = 0; x <= 36; x++) pts.Add(new Point(x / 2.0, 3.5 + 2.2 * Math.Sin(x * 0.35 - wPf * 4) * (0.75 + 0.25 * Math.Sin(wPf * 1.3))));
            wPl.Points = pts; double m = (Math.Sin(wPf * 1.5) + 1) / 2;
            ((SolidColorBrush)wPl.Stroke).Color = Color.FromRgb((byte)(0x9B - 0x6D * m), (byte)(0x82 + 0x51 * m), (byte)(0xFF - 0x39 * m));
        }

        // ---------- pierwsze uruchomienie: język, jednostka, konto LibreLinkUp ----------
        void Powitanie()
        {
            var w = new Window { Title = "Velivo Glucose Monitor", Width = 820, Height = 460, ResizeMode = ResizeMode.NoResize, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { w.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            void Buduj()
            {
                var g = new Grid { Margin = new Thickness(20) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
                var l = new StackPanel();
                l.Children.Add(Txt(T("1. Język"), 17, Fg, true)); var j = Wybor(new[] { "Polski", "English" }, Velivo.Jezyk.EnG ? 1 : 0, i => { Velivo.Jezyk.EnG = i == 1; Dane.Put("jezyk", Velivo.Jezyk.EnG ? "en" : "pl"); MenuTray(); Buduj(); }); j.Margin = new Thickness(0, 10, 0, 6); l.Children.Add(j);
                l.Children.Add(Txt(T("Zmienisz go później w oknie programu (PL / EN)."), 12.5, Dim));
                var t2 = Txt(T("2. Jednostka"), 17, Fg, true); t2.Margin = new Thickness(0, 22, 0, 0); l.Children.Add(t2); var u = Wybor(new[] { "mmol/L", "mg/dL" }, MgDl ? 1 : 0, i => { Dane.Put("mgdl", i == 1 ? "1" : "0"); Buduj(); }); u.Margin = new Thickness(0, 10, 0, 0); l.Children.Add(u);
                var lk = Karta(l, new Thickness(18)); lk.Margin = new Thickness(0, 0, 20, 0); g.Children.Add(lk);
                var p = new StackPanel(); p.Children.Add(Txt(T("3. Konto LibreLinkUp"), 17, Fg, true));
                var op = Txt(T("To samo konto co w aplikacji LibreLink / LibreLinkUp. Hasło zostaje zaszyfrowane na tym komputerze (Windows DPAPI) i służy tylko do logowania w LibreLinkUp."), 12.5, Dim); op.Margin = new Thickness(0, 6, 0, 10); p.Children.Add(op);
                p.Children.Add(Txt(T("E-mail"), 11.5, Dim)); var em = new TextBox { Text = Dane.Get("email") ?? "", Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 3, 0, 10), FontSize = 14 }; p.Children.Add(em);
                p.Children.Add(Txt(T("Hasło"), 11.5, Dim)); var pw = new PasswordBox { Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(8, 6, 40, 6), FontSize = 14 };
                var jawne = new TextBox { Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(8, 6, 40, 6), FontSize = 14, Visibility = Visibility.Collapsed };   // 👁 podgląd hasła - to samo pole widoczne jako tekst
                var oko = new Border { Width = 32, HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = Txt("👁", 15, Dim), ToolTip = T("Pokaż / ukryj hasło") }; ((TextBlock)oko.Child).VerticalAlignment = VerticalAlignment.Center; ((TextBlock)oko.Child).HorizontalAlignment = HorizontalAlignment.Center;
                oko.MouseLeftButtonUp += (a, e) => { bool pokaz = jawne.Visibility != Visibility.Visible; if (pokaz) jawne.Text = pw.Password; else pw.Password = jawne.Text; jawne.Visibility = pokaz ? Visibility.Visible : Visibility.Collapsed; pw.Visibility = pokaz ? Visibility.Collapsed : Visibility.Visible; ((TextBlock)oko.Child).Foreground = pokaz ? Tq : Dim; };
                p.Children.Add(new Grid { Margin = new Thickness(0, 3, 0, 12), Children = { pw, jawne, oko } });
                var info = Txt("", 12.5, Hi); var przy = new StackPanel { Orientation = Orientation.Horizontal };
                Border zal = null; zal = Przycisk(T("Zaloguj i zacznij"), async () =>
                {
                    string e1 = em.Text.Trim(), h1 = jawne.Visibility == Visibility.Visible ? jawne.Text : pw.Password; if (e1.Length < 3 || h1.Length == 0) { info.Text = T("Wpisz e-mail i hasło LibreLinkUp."); return; }
                    info.Text = T("Łączę z LibreLinkUp…"); info.Foreground = Dim; zal.IsEnabled = false;
                    var test = new Libre(); bool ok = await Task.Run(() => { try { return test.Zaloguj(e1, h1); } catch (Exception ex) { test.Blad = T("Brak połączenia z LibreLinkUp – ") + ex.Message; return false; } });
                    zal.IsEnabled = true;
                    if (!ok) { info.Text = test.Blad; info.Foreground = Hi; return; }
                    Dane.Put("email", e1); Dane.Haslo = h1; w.Close();
                    if (Dane.Get("widzet") != "0") Widzet(); Pokaz(); if (zegar == null) Zegar(); else { zegar.Start(); Odswiez(); }
                }, true);
                przy.Children.Add(zal); p.Children.Add(przy); info.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(info);
                var pk = Karta(p, new Thickness(18)); Grid.SetColumn(pk, 1); g.Children.Add(pk);
                w.Content = g;
            }
            Buduj(); w.Show(); w.Activate();
        }
    }
}
