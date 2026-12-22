using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using D = System.Drawing;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 🗣 Velivo Asystent – krok 1: ikona B przy zegarze (stan „czeka”), start z Windows, okno 16:9 z dużymi kafelkami, PL / EN, powiększenie.
    // Krok 2 (po pomiarze polskiego modelu mowy bez chmury): słowo „Velivo” i komendy głosem, czytanie odpowiedzi głosem Velivo.
    partial class App : Application
    {
        const string RunNazwa = "VelivoAsystent";
        static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
        Window win; System.Windows.Forms.NotifyIcon tray; ScaleTransform skala; TextBlock proc; double powieksz = 1;

        [STAThread]
        static void Main(string[] args)
        {
            using (var m = new System.Threading.Mutex(true, @"Local\Velivo.Asystent", out bool pierwszy))
            {
                if (!pierwszy) { Pokaz(); return; }   // drugi start (skrót) - pokaż okno działającego
                Jezyk.Ustal();
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Startup += (s, e) => app.Start(Array.Exists(args, a => a == "--autostart") && Velivo.StartZWindows.Zminimalizowany(RunNazwa));
                app.Run();
            }
        }

        // 📣 drugi egzemplarz prosi pierwszy o pokazanie okna (zdarzenie nazwane, bez sieci)
        static void Pokaz() { try { using (var z = System.Threading.EventWaitHandle.OpenExisting(@"Local\Velivo.Asystent.Pokaz")) z.Set(); } catch (Exception) { } }

        void Start(bool autostart)
        {
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) powieksz = Math.Max(1, Math.Min(3, Convert.ToDouble(r?.GetValue("powieksz") ?? "1", System.Globalization.CultureInfo.InvariantCulture))); } catch (Exception) { }
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Programy\VelivoAsystent")) { r.SetValue("Exe", Exe); r.SetValue("Nazwa", "Velivo Asystent"); } } catch (Exception) { }
            tray = new System.Windows.Forms.NotifyIcon { Icon = IkonaB(), Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Otworz(); };
            Napisy();
            var pokaz = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\Velivo.Asystent.Pokaz");
            new System.Threading.Thread(() => { while (pokaz.WaitOne()) Dispatcher.BeginInvoke(new Action(Otworz)); }) { IsBackground = true }.Start();
            MowaPodlacz();
            StrazStart();   // 🔔 przypomnienia i alarmy cukru głosem
            if (!autostart) Otworz();
            if (Sluch.Znane == 0 && Ust("nauka-pytano") == null) { Ust("nauka-pytano", "1"); Otworz(); NaukaGlosu(false); }   // pierwsze uruchomienie: sam prowadzi przez naukę głosu, bez klikania
        }

        // 🎨 ikona B: V z mikrofonem w ramce fiolet → turkus (makieta-velivo-asystent-ikona.html); poświata: fiolet = słucha, turkus = mówi; skreślona = nie słucha słowa „Velivo”
        static D.Icon IkonaB(D.Color? poswiata = null, bool skreslona = false)
        {
            using (var bmp = new D.Bitmap(64, 64))
            {
                using (var g = D.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = D.Drawing2D.SmoothingMode.AntiAlias;
                    using (var tlo = new D.Drawing2D.LinearGradientBrush(new D.Point(0, 0), new D.Point(64, 64), D.Color.FromArgb(0x1E, 0x3A, 0x5F), D.Color.FromArgb(0x4B, 0x2A, 0x6B)))
                    using (var gr = new D.Drawing2D.LinearGradientBrush(new D.Point(0, 0), new D.Point(64, 64), D.Color.FromArgb(0x7C, 0x5C, 0xFF), D.Color.FromArgb(0x2E, 0xD3, 0xC6)))
                    using (var ramka = new D.Pen(gr, 3))
                    using (var v = new D.Pen(gr, 7) { StartCap = D.Drawing2D.LineCap.Round, EndCap = D.Drawing2D.LineCap.Round, LineJoin = D.Drawing2D.LineJoin.Round })
                    using (var p = Zaokr(2, 2, 60, 60, 14))
                    using (var mik = Zaokr(27, 12, 10, 20, 5))
                    {
                        g.FillPath(tlo, p); g.DrawPath(ramka, p);
                        if (poswiata is D.Color pc) using (var pp = new D.Pen(pc, 6)) g.DrawPath(pp, p);
                        g.DrawLines(v, new[] { new D.Point(13, 15), new D.Point(32, 52), new D.Point(51, 15) });
                        g.FillPath(D.Brushes.White, mik);
                        if (skreslona) using (var kr = new D.Pen(D.Color.FromArgb(0xF8, 0x71, 0x71), 6) { StartCap = D.Drawing2D.LineCap.Round, EndCap = D.Drawing2D.LineCap.Round }) g.DrawLine(kr, 10, 54, 54, 10);
                    }
                }
                using (var mala = new D.Bitmap(bmp, 32, 32)) return D.Icon.FromHandle(mala.GetHicon());
            }
        }

        static D.Drawing2D.GraphicsPath Zaokr(float x, float y, float w, float h, float r)
        {
            var p = new D.Drawing2D.GraphicsPath(); float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        // 🌐 napisy przy zegarze i menu w bieżącym języku (po przełączeniu PL / EN budowane od nowa)
        void Napisy()
        {
            tray.Text = T("Velivo Asystent – czeka (kliknij, aby otworzyć)");
            var menu = new System.Windows.Forms.ContextMenuStrip { Renderer = new MenuVelivo(), ShowImageMargin = false, BackColor = D.Color.FromArgb(0x1A, 0x1C, 0x2E), ForeColor = D.Color.FromArgb(0xEC, 0xE8, 0xFF), Font = new D.Font("Segoe UI", 11f) };
            menu.Items.Add(T("Otwórz"), null, (s, e) => Otworz());
            var auto = new System.Windows.Forms.ToolStripMenuItem((Velivo.StartZWindows.Wlaczony(RunNazwa) ? "✓  " : "      ") + T("Uruchamiaj z Windows"));
            auto.Click += (s, e) => { PrzelaczAutostart(); Napisy(); };
            menu.Items.Add(auto);
            bool zMini = Velivo.StartZWindows.Zminimalizowany(RunNazwa); menu.Items.Add((zMini ? "✓  " : "      ") + T("Uruchamiaj zminimalizowany"), null, (s, e) => { Velivo.StartZWindows.UstawZminimalizowany(RunNazwa, !zMini); Napisy(); });
            menu.Items.Add((Mowa.WTle ? "🔇  " + T("Nie słuchaj słowa „Velivo”") : "🎤  " + T("Słuchaj słowa „Velivo”")), null, (s, e) => { Mowa.UstawWTle(!Mowa.WTle); Napisy(); PokazStan(); });   // wyciszenie: ikona skreślona, mikrofon zamknięty (Spacja dalej działa)
            menu.Items.Add(T("Język") + ": " + (En ? "English → Polski" : "Polski → English"), null, (s, e) => ZmienJezyk());
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(T("Zamknij Velivo Asystent"), null, (s, e) => { tray.Visible = false; tray.Dispose(); Shutdown(); });
            var stare = tray.ContextMenuStrip; tray.ContextMenuStrip = menu; stare?.Dispose();
        }

        void PrzelaczAutostart() => Velivo.StartZWindows.Ustaw(RunNazwa, Velivo.StartZWindows.Wlaczony(RunNazwa) ? null : "\"" + Exe + "\" --autostart");

        bool zamknij;   // zmiana języka zamyka okno naprawdę
        void ZmienJezyk()
        {
            Jezyk.Zapisz(!En); Napisy(); Mowa.NowyJezyk(); NauczVox();   // model mowy w nowym języku
            if (win != null) { bool widac = win.IsVisible; var w = win; win = null; zamknij = true; w.Close(); zamknij = false; if (widac) Otworz(); }   // okno od nowa - wszystkie napisy w nowym języku (stare naprawdę zamknięte, nie schowane)
        }

        // 🪟 okno 16:9 (1120 × 630): pasek z tytułem i A− A+, karta mowy, duże kafelki; Esc chowa do ikony przy zegarze
        void Otworz()
        {
            if (win == null) Zbuduj();
            win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate();
        }

        void Zbuduj()
        {
            win = new Window { Title = "Velivo Asystent", Width = Math.Min(1266, SystemParameters.WorkArea.Width * 0.96), Height = Math.Min(922, SystemParameters.WorkArea.Height * 0.96), MinWidth = 800, MinHeight = 450, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { win.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(IkonaB().Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); } catch (Exception) { }
            win.Closing += (s, e) => { if (zamknij) return; e.Cancel = true; ((Window)s).Hide(); };   // zamknięcie okna = do ikony przy zegarze; program zamyka menu ikony
            win.PreviewKeyDown += (s, e) =>   // Spacja = mów (przed kafelkiem, który Spacją by się kliknął), Esc = przerwij słuchanie albo schowaj okno
            {
                if (e.Key == Key.Space) { e.Handled = true; Glos.Stop(); glos?.SpeakAsyncCancelAll(); Mowa.Sluchaj(); }
                else if (e.Key == Key.Escape) { e.Handled = true; if (OdwolajPomoc()) return; if (Mowa.Teraz == Mowa.Stan.Slucha) Mowa.Stop(); else win.Hide(); }
            };

            var g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.9, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var prawe = new StackPanel { Orientation = Orientation.Horizontal };
            prawe.Children.Add(Maly("A−", T("Mniejsze kafelki"), () => Powieksz(-0.25)));
            prawe.Children.Add(Maly("A+", T("Większe kafelki (do 300 %)"), () => Powieksz(0.25)));
            proc = new TextBlock { FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC) };
            prawe.Children.Add(proc);
            var kontr = Maly("◐ " + T("kontrast"), T("Wysoki kontrast Windows – otwiera ustawienia kontrastu"), () => Otworz("ms-settings:easeofaccess-highcontrast", T("kontrast"))); kontr.Width = double.NaN; kontr.Padding = new Thickness(12, 0, 12, 0);
            prawe.Children.Add(kontr);
            DockPanel.SetDock(prawe, Dock.Right); gora.Children.Add(prawe);
            var tyt = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            tyt.Children.Add(new TextBlock { Text = T("🗣 Velivo Asystent"), FontSize = 26, FontWeight = FontWeights.SemiBold });
            tyt.Children.Add(new TextBlock { Text = T(" · Windows dla słabo widzących · mówisz – asystent robi"), FontSize = 15, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 5), Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC) });
            gora.Children.Add(tyt);
            g.Children.Add(gora);

            // 🎤 makieta: po lewej mikrofon i stan, po prawej rozmowa (co mówisz i co robi asystent)
            var srodek = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            srodek.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.42, GridUnitType.Star) });
            srodek.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.58, GridUnitType.Star) });
            var mik = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var kolo = new Border { Width = 90, Height = 90, CornerRadius = new CornerRadius(45), Background = Velivo.VelivoTlo.K(0xFF, 0x6A, 0x4A, 0xC8), Child = new TextBlock { Text = "🎤", FontSize = 40, FontFamily = new FontFamily("Segoe UI Emoji"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            poswiata = new Border { Width = 118, Height = 118, CornerRadius = new CornerRadius(59), Background = Velivo.VelivoTlo.K(0x40, 0x7C, 0x5C, 0xFF), HorizontalAlignment = HorizontalAlignment.Center, Child = kolo, Cursor = Cursors.Hand, ToolTip = T("Kliknij albo naciśnij Spację i powiedz polecenie") };   // poświata jak w makiecie
            poswiata.MouseLeftButtonUp += (s, e) => { if (Mowa.Teraz == Mowa.Stan.Slucha) Mowa.Stop(); else Mowa.Sluchaj(); };
            mik.Children.Add(poswiata);
            stanMik = new TextBlock { FontSize = 19, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            mik.Children.Add(stanMik);
            paski = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 34, Margin = new Thickness(0, 6, 0, 0), Opacity = 0.35 };   // poziom głosu - pełny, gdy słucha
            foreach (var h in new[] { 12, 22, 32, 18, 26, 14 }) paski.Children.Add(new Border { Width = 7, Height = h, CornerRadius = new CornerRadius(3), Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Bottom, Background = Velivo.VelivoTlo.K(0xFF, 0x2E, 0xD3, 0xC6) });
            mik.Children.Add(paski);
            mik.Children.Add(new TextBlock { Text = T("Spacja albo „Velivo” – mów · Esc – stop"), FontSize = 13, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 0), Foreground = Velivo.VelivoTlo.K(0xFF, 0xA9, 0xA3, 0xCC) });
            var lewa = Karta(T("🎤 Komendy głosem"), mik); lewa.Margin = new Thickness(0, 0, 12, 0); srodek.Children.Add(lewa);
            dymki = new StackPanel();   // dymki jak w makiecie: polecenie po prawej (fiolet), odpowiedź po lewej (ciemna)
            Dymek(T("Powiedz na przykład: cukier, filmy, poczta, lupa."), false, false);
            dymkiSv = new ScrollViewer { Content = dymki, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var rozm = Karta(T("💬 Co mówisz i co robi asystent"), dymkiSv);
            Grid.SetColumn(rozm, 1); srodek.Children.Add(rozm);
            Grid.SetRow(srodek, 1); g.Children.Add(srodek);

            var kaf = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };   // kafelki na środku ramki - bez pustego pasa z prawej
            KeyboardNavigation.SetDirectionalNavigation(kaf, KeyboardNavigationMode.Cycle);   // strzałki chodzą po kafelkach, Enter otwiera
            skala = new ScaleTransform(powieksz, powieksz); kaf.LayoutTransform = skala; proc.Text = Math.Round(powieksz * 100) + " %";
            // kolejność jak w makiecie; tylko kafelki, które już naprawdę coś robią (Muzyka, Przypomnienia, Zadzwoń, Pomoc – w następnych krokach)
            // kolejność i 12 kafelków jak w makiecie
            kaf.Children.Add(Kafel("📧", 0x3A7BD5, T("Poczta"), T("Otwiera Twoją pocztę w przeglądarce – otwarty list przeczyta, gdy powiesz: przeczytaj"), () => OtworzPoczte()));
            kaf.Children.Add(Kafel("🌐", 0x00A6A6, T("Internet"), T("Otwiera Velivo Przeglądarkę"), () => Uruchom(Program("VelivoPrzegladarka") ?? Program("Velivo"), "Velivo Przeglądarka")));
            kaf.Children.Add(Kafel("🩸", 0xE0475B, T("Cukier"), T("Otwiera Velivo Glucose Monitor"), () => Uruchom(Program("VelivoGlukoza"), "Velivo Glucose Monitor")));
            kaf.Children.Add(Kafel("🎬", 0x7F5AF0, T("Filmy"), T("Otwiera Velivo Odtwarzacz (filmy i kanały TV)"), () => Uruchom(Program("VelivoOdtwarzacz") ?? Program("Velivo"), "Velivo Odtwarzacz")));
            kaf.Children.Add(Kafel("🎵", 0xC2410C, T("Muzyka"), T("Otwiera Velivo Odtwarzacz (gra też pliki muzyczne)"), () => Uruchom(Program("VelivoOdtwarzacz") ?? Program("Velivo"), "Velivo Odtwarzacz")));
            kaf.Children.Add(Kafel("💬", 0x11998E, T("Rozmowy"), T("Otwiera Velivo Komunikator"), () => Uruchom(Program("VelivoKomunikator") ?? Program("Velivo"), "Velivo Komunikator")));
            kaf.Children.Add(Kafel("📖", 0xF59F00, T("Czytaj"), T("Czyta głosem Velivo zaznaczony tekst albo tekst pod myszą (z każdego okna: Ctrl + Alt + R)"), CzytajTekst));
            kaf.Children.Add(Kafel("🔍", 0x0891B2, T("Lupa"), T("Powiększa ekran w miejscu kursora (Lupa Windows; Win + Esc zamyka)"), () => Uruchom(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\Magnify.exe"), "Magnify.exe")));
            kaf.Children.Add(Kafel("⏰", 0x8B5CF6, T("Przypomnienia"), T("Czyta najbliższe przypomnienia z Velivo Glucose Monitor"), () => Dymek(Przypomnienia(), false, true)));
            kaf.Children.Add(Kafel("📞", 0x2F9E44, T("Zadzwoń"), T("Rozmowa przez Velivo Komunikator – powiedz imię, na przykład: zadzwoń do mamy"), () => { Dymek(T("Powiedz: zadzwoń do – i imię, na przykład: zadzwoń do mamy."), false, false); Mowa.Sluchaj(); }));
            kaf.Children.Add(Kafel("🆘", 0xD6336C, T("Pomoc"), T("Wysyła prośbę o pomoc wybranej osobie przez Velivo Komunikator (5 s na odwołanie – Esc)"), Pomoc));
            kaf.Children.Add(Kafel("⚙", 0x64748B, T("Ustawienia"), T("Język, start z Windows"), Ustawienia));
            var sv = new ScrollViewer { Content = kaf, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var kk = Karta(T("Duże kafelki – kliknij albo strzałki i Enter"), sv);
            Grid.SetRow(kk, 2); g.Children.Add(kk);

            win.Content = g;
            Velivo.VelivoTlo.Podpis(win);   // ✍ podpis autora
            win.Loaded += (s, e) => (kaf.Children[0] as UIElement)?.Focus();
        }

        void Powieksz(double o)
        {
            powieksz = Math.Max(1, Math.Min(3, powieksz + o)); skala.ScaleX = skala.ScaleY = powieksz; proc.Text = Math.Round(powieksz * 100) + " %";
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Asystent")) r.SetValue("powieksz", powieksz.ToString(System.Globalization.CultureInfo.InvariantCulture)); } catch (Exception) { }
        }

        // ⚙ ustawienia: wiersz = nazwa po lewej, wybór po prawej (makieta-velivo-asystent-prosty.html); klik w wiersz zmienia
        static string TakNie(bool b) => b ? "✓ " + T("Tak") : T("Nie");

        // wiersz ustawień: nazwa z lewej, wybór z prawej, cały wiersz do kliknięcia
        static TextBlock Wiersz(Panel gdzie, string nazwa, string wartosc, Action akcja, bool wazny = false)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = nazwa, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, FontWeight = wazny ? FontWeights.SemiBold : FontWeights.Normal });
            var w = new TextBlock { Text = wartosc, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210 };
            var pig = new Border { Child = w, Background = wazny ? Velivo.VelivoTlo.K(0xFF, 0xC9, 0x2A, 0x3A) : Velivo.VelivoTlo.K(0x33, 0xFF, 0xFF, 0xFF), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(pig, 1); g.Children.Add(pig);
            var b = Szeroki("", akcja); b.Content = g; b.Height = 72; b.FontSize = 19; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(8, 0, 4, 0); b.Margin = new Thickness(0, 0, 12, 10); b.ToolTip = nazwa + ": " + wartosc;
            gdzie.Children.Add(b); return w;
        }

        // okno z wierszami w dwóch kolumnach - wszystko widać naraz (właściciel 2026-12-22: dolne wiersze, w tym SOS, były ucięte)
        Window OknoWierszy(string tytul, string opis, Action<Panel, Window> wiersze)
        {
            var o = new Window { Title = tytul, Owner = win, Width = 1120, Height = 630, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 20 };
            var sp = new StackPanel { Margin = new Thickness(30, 22, 18, 16) };
            sp.Children.Add(new TextBlock { Text = tytul, FontSize = 28, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = opis, FontSize = 17, Opacity = 0.8, Margin = new Thickness(0, 2, 0, 16) });
            var k = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; sp.Children.Add(k); wiersze(k, o);
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            return o;
        }

        void Ustawienia() => OknoWierszy(T("⚙ Ustawienia"), T("Kliknij wiersz, aby zmienić."), (k, o) =>
        {
            TextBlock auto = null, wtle = null, dzwon = null;
            Wiersz(k, "🆘  " + T("Pomoc SOS – do kogo"), (Ust("pomoc-nazwa") ?? T("nikogo – wybierz")) + " ▾", () => { o.Close(); WybierzPomoc(null); }, true);
            dzwon = Wiersz(k, "📞  " + T("Pomoc SOS – także dzwoń"), TakNie(SosDzwoni), () => { Ust("pomoc-dzwon", SosDzwoni ? "0" : "1"); dzwon.Text = TakNie(SosDzwoni); }, true);
            Wiersz(k, "🎙  " + T("Mój głos i nauka"), Sluch.Znane + " / " + Sluch.Zdania.Count + " ▾", () => { o.Close(); MojGlos(); });
            wtle = Wiersz(k, "👂  " + T("Słuchaj słowa „Velivo” w tle"), TakNie(Mowa.WTle), () => { Mowa.UstawWTle(!Mowa.WTle); wtle.Text = TakNie(Mowa.WTle); PokazStan(); });
            Wiersz(k, "🗣  " + T("Kto czyta (głos)"), NazwaCzytajacego() + " ▾", () => { o.Close(); WybierzCzytajacego(); });
            Wiersz(k, "📧  " + T("Moja poczta"), (KontaPoczty().Count switch { 0 => Dostawcy.FirstOrDefault(d => d.url == Ust("poczta-www")).nazwa ?? (Ust("poczta-www") != null ? T("w przeglądarce") : T("nie ustawiona – ustaw")), 1 => KontaPoczty()[0].Adres, int n => n + T(" konta") }) + " ▾", () => { o.Close(); WybierzPoczte(); });
            auto = Wiersz(k, "🚀  " + T("Uruchamiaj z Windows"), TakNie(Velivo.StartZWindows.Wlaczony(RunNazwa)), () => { PrzelaczAutostart(); Napisy(); auto.Text = TakNie(Velivo.StartZWindows.Wlaczony(RunNazwa)); });
            Wiersz(k, "🌐  " + T("Język"), (En ? "English" : "Polski") + " ▾", () => { o.Close(); ZmienJezyk(); });
        }).ShowDialog();

        void MojGlos() => OknoWierszy("🎙 " + T("Mój głos i nauka"), T("Uczę się tylko Twojego głosu. Wszystko zostaje na tym komputerze."), (k, o) =>
        {
            Wiersz(k, T("Naucz słowo „Velivo” (Twój głos)"), (Slowo.Gotowe ? "✓ " : "") + T("Zacznij"), () => { o.Close(); NaukaGlosu(true); });
            Wiersz(k, T("Naucz mnie zdań"), Sluch.Znane + " / " + Sluch.Zdania.Count, () => { o.Close(); NaukaGlosu(false); });
            Wiersz(k, T("Zdania, które słyszę"), T("Lista i własne") + " ▾", () => { o.Close(); ListaZdan(); });
            Wiersz(k, T("Moja nauka"), T("Postęp") + " ▾", () => { o.Close(); MojaNauka(); });
            Wiersz(k, T("Moje polecenia (nauczone)"), Moich().Count + " ▾", () => { o.Close(); MojePolecenia(); });
        }).ShowDialog();

        static string Program(string pid)
        {
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Programy\" + pid)) { var e = r?.GetValue("Exe") as string; return e != null && System.IO.File.Exists(e) ? e : null; } } catch (Exception) { return null; }
        }

        void Uruchom(string exe, string nazwa, string arg = null)
        {
            if (exe == null || !System.IO.File.Exists(exe)) { Komunikat(T("Nie znaleziono programu: ") + nazwa + T(" – zainstaluj go z pakietu Velivo.")); return; }
            try { Process.Start(new ProcessStartInfo(exe, arg ?? "") { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) }); }
            catch (Exception ex) { Komunikat(T("Nie udało się otworzyć: ") + nazwa + " (" + ex.Message + ")"); }
        }

        // adres powłoki Windows (mailto:, ms-settings:) - program domyślny użytkownika
        void Otworz(string uri, string nazwa)
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
            catch (Exception ex) { Komunikat(T("Nie udało się otworzyć: ") + nazwa + " (" + ex.Message + ")"); }
        }

        void Komunikat(string t) => MessageBox.Show(win, t, "Velivo Asystent", MessageBoxButton.OK, MessageBoxImage.Warning);

        // 🔲 wygląd: karty półprzezroczyste, kafelki z żółtą ramką na wybranym (klawiatura) i jaśniejszym tłem po najechaniu - bez domyślnych kolorów Windows
        static Border Karta(string tytul, UIElement tresc)
        {
            var sp = new DockPanel();
            var t = new TextBlock { Text = tytul, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(t, Dock.Top); sp.Children.Add(t); sp.Children.Add(tresc);
            return new Border { Background = Velivo.VelivoTlo.Karta, BorderBrush = Velivo.VelivoTlo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 14, 18, 14), Child = sp };
        }

        static ControlTemplate Szablon(double promien)
        {
            var t = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border), "b");
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(promien));
            b.SetValue(Border.BorderThicknessProperty, new Thickness(3));
            b.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            b.SetValue(Border.BackgroundProperty, Velivo.VelivoTlo.K(0x99, 0x22, 0x26, 0x34));
            b.SetValue(Border.PaddingProperty, new Thickness(10, 3, 10, 3));   // w pionie mało - duży tekst nie może być ucięty
            var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty)); c.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty)); c.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(c); t.VisualTree = b;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Velivo.VelivoTlo.K(0xCC, 0x3A, 0x34, 0x5C), "b")); t.Triggers.Add(h);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Velivo.VelivoTlo.K(0xFF, 0xFC, 0xD3, 0x4D), "b")); t.Triggers.Add(f);
            var p = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true }; p.Setters.Add(new Setter(Border.BackgroundProperty, Velivo.VelivoTlo.K(0xFF, 0x2E, 0x6E, 0x6A), "b")); t.Triggers.Add(p);
            return t;
        }

        static Button Kafel(string ikona, int kolor, string nazwa, string podp, Action akcja)
        {
            var sp = new StackPanel();
            // 🎨 WPF rysuje emoji jednym kolorem (białe) - ikona na kolorowym kółku, kolor = rodzaj czynności
            var ik = new TextBlock { Text = ikona, FontSize = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Segoe UI Emoji") };
            sp.Children.Add(new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(27), Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Center, Background = Velivo.VelivoTlo.K(0xFF, (byte)(kolor >> 16), (byte)(kolor >> 8), (byte)kolor), Child = ik });
            sp.Children.Add(new TextBlock { Text = nazwa, FontSize = 20, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            var b = new Button { Content = sp, Width = 160, Height = 120, Margin = new Thickness(6, 0, 6, 10), Template = Szablon(14), Foreground = Brushes.White, ToolTip = podp, FocusVisualStyle = null, Cursor = Cursors.Hand };
            b.Click += (s, e) => akcja();
            return b;
        }

        static Button Maly(string tekst, string podp, Action akcja)
        {
            var b = new Button { Content = tekst, Width = 56, Height = 44, Margin = new Thickness(8, 0, 0, 0), FontSize = 18, FontWeight = FontWeights.SemiBold, Template = Szablon(10), Foreground = Brushes.White, ToolTip = podp, FocusVisualStyle = null, Cursor = Cursors.Hand };
            b.Click += (s, e) => akcja();
            return b;
        }

        static Button Szeroki(string tekst, Action akcja)
        {
            var b = new Button { Content = tekst, Height = 52, Margin = new Thickness(0, 0, 0, 10), HorizontalContentAlignment = HorizontalAlignment.Left, Template = Szablon(10), Foreground = Brushes.White, FocusVisualStyle = null, Cursor = Cursors.Hand };
            b.Click += (s, e) => akcja();
            return b;
        }
    }

    // 🎨 menu ikony przy zegarze w kolorach Velivo (najechanie fioletem, nie domyślny błękit Windows)
    class MenuVelivo : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(System.Windows.Forms.ToolStripRenderEventArgs e) { using (var b = new D.SolidBrush(D.Color.FromArgb(0x1A, 0x1C, 0x2E))) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e) { using (var p = new D.Pen(D.Color.FromArgb(0x7C, 0x5C, 0xFF))) e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1); }
        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var c = e.Item.Selected ? D.Color.FromArgb(0x4B, 0x3A, 0x8C) : D.Color.FromArgb(0x1A, 0x1C, 0x2E);
            using (var b = new D.SolidBrush(c)) e.Graphics.FillRectangle(b, new D.Rectangle(D.Point.Empty, e.Item.Size));
        }
        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e) { e.TextColor = D.Color.FromArgb(0xEC, 0xE8, 0xFF); base.OnRenderItemText(e); }
        protected override void OnRenderSeparator(System.Windows.Forms.ToolStripSeparatorRenderEventArgs e) { using (var p = new D.Pen(D.Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF))) e.Graphics.DrawLine(p, 6, e.Item.Height / 2, e.Item.Width - 6, e.Item.Height / 2); }
    }
}
