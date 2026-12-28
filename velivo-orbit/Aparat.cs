using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📷 wybór zdjęcia i nagrania z kul oraz okienko z podglądem zaraz po nich (makiety właściciela 2026-12-28: „może to zamiast prostokątów to kule?”, „nasz też mógłby pokazywać takie okienko”, „tak samo od razu podgląd wideo”, „z nagrywaniem mikrofonu lub bez”)
    sealed partial class Okno
    {
        // zielone kule to zdjęcia, czerwone to filmy; pod nimi, skąd ma być dźwięk filmu. okna = zdjęcie samego okna, tylko w ramce programu
        internal Canvas WyborAparatu(Action zamknij, Action okna = null)
        {
            const double D = 98, Od = 112, Dz = 54; int zdj = okna == null ? 2 : 3; double lewa = zdj * Od + 34, W = lewa + 2 * Od + 34, H = 306; var pl = new Canvas { Width = W + 24, Height = H + 20 }; var kap = Kapsula(new Size(W, H)); Canvas.SetLeft(kap, 12); Canvas.SetTop(kap, 6); pl.Children.Add(kap); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c);
            void Napis(string t, double x, double y, double pt, bool gruby) { var n = Kolo.T(t, pt, gruby ? FontWeights.Bold : FontWeights.Normal, gruby ? Kolo.Napis : Kolo.Szary); n.TextWrapping = TextWrapping.NoWrap; n.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(n, x - n.DesiredSize.Width / 2); Canvas.SetTop(n, y); n.IsHitTestVisible = false; c.Children.Add(n); }
            void Kreska(double x, double y, double w1, double h1) { var r = new Rectangle { Width = w1, Height = h1, Fill = Kolo.Linia, IsHitTestVisible = false }; Canvas.SetLeft(r, x); Canvas.SetTop(r, y); c.Children.Add(r); }
            Napis(Tr("Zdjęcie"), 17 + zdj * Od / 2, 12, 15.5, true); Napis(Tr("Nagranie"), lewa + 17 + Od, 12, 15.5, true); Kreska(lewa, 20, 1.5, 122); Kreska(44, 156, W - 88, 1.5);
            void Kula(double x, string krotko, string nazwa, string opis, string znak, uint barwa, Action a)
            {
                var k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(nazwa + "\n" + opis) }; k.Tresc(PanelWindows.Obraz(znak, 0xFFFFFFFF), krotko, 32, 13.5, D * 0.8); k.Planeta(Kolo.Planeta(Kolo.B(barwa)), false, null); System.Windows.Automation.AutomationProperties.SetName(k, nazwa); k.Click += (s, e) => { zamknij(); a(); }; k.Postaw(pl, new Point(12 + x, 6 + 90));
            }
            const uint Ziel1 = 0xFF3FAE95, Czer1 = 0xFFC8573F; double x0 = 17 + Od / 2; if (okna != null) { Kula(x0, Tr("Okno"), Tr("Zdjęcie okna"), Tr("Trafi do Obrazów i do schowka"), Oprawa.ZnakFoto, Ziel1, okna); x0 += Od; }
            Kula(x0, Tr("Cały ekran"), Tr("Zdjęcie ekranu"), Tr("Cały ekran trafi do Obrazów i do schowka"), "M3,5 H21 V16 H3 Z M9,20 H15 M12,16 V20", Ziel1, () => ZdjecieEkranu(false)); Kula(x0 + Od, Tr("Fragment"), Tr("Zdjęcie fragmentu"), Tr("Zaznaczasz kawałek ekranu, trafi do Obrazów i do schowka"), Rogi4 + " M12,9.4 A2.6,2.6 0 1 1 11.99,9.4", Ziel1, () => ZdjecieEkranu(true));
            x0 = lewa + 17 + Od / 2; Kula(x0, Tr("Cały ekran"), Tr("Nagraj ekran"), Tr("Drugie kliknięcie kończy, film trafi do Wideo"), ZnakFilm, Czer1, PrzelaczNagrywanie); Kula(x0 + Od, Tr("Fragment"), Tr("Nagraj fragment"), Tr("Zaznaczasz kawałek ekranu i tylko on będzie w filmie"), Rogi4 + " M10,8.5 L16,12 L10,15.5 Z", Czer1, NagrajFragment);
            // dźwięk filmu
            double x3 = (W - 516) / 2; Napis(Tr("Dźwięk nagrania"), x3 + 195, 163, 14.5, true); Napis(Tr("Kursor"), x3 + 450, 163, 14.5, true); Kreska(x3 + 386, 172, 1.5, 96); var kule = new List<Kolo>(); var podp = new List<TextBlock>(); SluchMikrofonuNaZywo sluch = null; const double Ob = 31; double obw = 2 * Math.PI * Ob / 4;
            var tor = new Ellipse { Width = 2 * Ob + 4, Height = 2 * Ob + 4, Stroke = Kolo.Tor, StrokeThickness = 4, IsHitTestVisible = false }; var luk = new Ellipse { Width = 2 * Ob + 4, Height = 2 * Ob + 4, Stroke = Kolo.Mieta, StrokeThickness = 4, StrokeDashArray = new DoubleCollection { obw, obw }, StrokeDashOffset = obw, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90), IsHitTestVisible = false };
            foreach (var e in new[] { tor, luk }) { Canvas.SetTop(e, 6 + 222 - Ob - 2); pl.Children.Add(e); } var miernik = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; double widac = 0; pl.Unloaded += (s, e) => { miernik.Stop(); sluch?.Dispose(); sluch = null; };
            void Zaznacz()
            {
                for (int i = 0; i < 3; i++) { bool on = i == U.DzwiekNagrania; podp[i].Text = Tr(DzwiekiNagrania[i]); podp[i].Foreground = on ? Kolo.Napis : Kolo.Szary; podp[i].FontWeight = on ? FontWeights.Bold : FontWeights.Normal; podp[i].Cursor = null; System.Windows.Automation.AutomationProperties.SetItemStatus(kule[i], on ? Tr("wybrane") : ""); }
                double x = kule[U.DzwiekNagrania].Srodek.X; foreach (var e in new[] { tor, luk }) Canvas.SetLeft(e, x - Ob - 2); widac = 0; bool mik = U.DzwiekNagrania == 1; luk.StrokeDashOffset = mik ? obw : 0; sluch?.Dispose(); sluch = null; miernik.Stop(); if (mik) { sluch = new SluchMikrofonuNaZywo(); miernik.Start(); }
            }
            // pierścień rośnie od głosu; od szeptu (−54 dB) do pełnej głośności
            miernik.Tick += Dziennik.Pewnie(() => { if (sluch == null) return; double p = sluch.Szczyt, ma = p < 0.002 ? 0 : Math.Min(1, 1 + 20 * Math.Log10(p) / 54); widac = Math.Max(ma, widac - 0.045); luk.StrokeDashOffset = obw * (1 - widac); if (sluch.Blad is string b && podp[1].Text != b) { podp[1].Text = b; podp[1].Foreground = PanelWindows.Barwa(Pom); podp[1].Cursor = Cursors.Hand; } });
            for (int i = 0; i < 3; i++)
            {
                int nr = i; double x = 12 + x3 + 70 + i * 125; var k = new Kolo(Dz, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr(DzwiekiNagrania[i]) + "\n" + Tr(OpisyDzwieku[i])) }; k.Sama(PanelWindows.Obraz(new[] { Oprawa.ZnakGlosu, ZnakMikrofonu, "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,9.5 L20.5,14.5 M20.5,9.5 L15.5,14.5" }[i], 0xFF8FB4FF), Tr(DzwiekiNagrania[i]), Dz * 0.5); k.Click += (s, e) => { U.DzwiekNagrania = nr; Zapisz(); Zaznacz(); }; k.Postaw(pl, new Point(x, 6 + 222)); kule.Add(k);
                var n = Kolo.T("", 13, FontWeights.Normal); n.TextWrapping = TextWrapping.Wrap; n.TextAlignment = TextAlignment.Center; var g = new Grid { Width = i == 1 ? 142 : 112, Background = Brushes.Transparent }; g.Children.Add(n); podp.Add(n); Canvas.SetLeft(g, x - g.Width / 2); Canvas.SetTop(g, 6 + 258); pl.Children.Add(g); if (i == 1) g.MouseLeftButtonUp += (s, e) => { if (sluch?.Blad == null) return; e.Handled = true; zamknij(); if (!WidacKosmos) DoKregow(); Puszczaj(sluch?.Zabroniony != false ? "ms-settings:privacy-microphone" : "ms-settings:sound", Tr("Ustawienia mikrofonu"), false); };
            }
            KulaKursora(pl, new Point(12 + x3 + 450, 6 + 222), Dz, Ob); Zaznacz(); return pl;
        }
        // kursor na filmie: jedna kula, która włącza i wyłącza (właściciel 2026-12-28: „z kursorem albo bez kursora”)
        void KulaKursora(Canvas pl, Point p, double dz, double ob)
        {
            var kolo = new Ellipse { Width = 2 * ob + 4, Height = 2 * ob + 4, StrokeThickness = 4, IsHitTestVisible = false }; Canvas.SetLeft(kolo, p.X - ob - 2); Canvas.SetTop(kolo, p.Y - ob - 2); pl.Children.Add(kolo); var n = Kolo.T("", 13); n.TextWrapping = TextWrapping.NoWrap; n.TextAlignment = TextAlignment.Center; var g = new Grid { Width = 120, IsHitTestVisible = false }; g.Children.Add(n); Canvas.SetLeft(g, p.X - 60); Canvas.SetTop(g, p.Y + 36); pl.Children.Add(g);
            var k = new Kolo(dz, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Czy na filmie ma być widać kursor. Klikasz i zmieniasz")) }; k.Postaw(pl, p); k.Click += (s, e) => { U.KursorNagrania = !U.KursorNagrania; Zapisz(); Stan(); }; Stan();
            void Stan() { bool on = U.KursorNagrania; var t = Tr(on ? "Widoczny" : "Ukryty"); kolo.Stroke = on ? Kolo.Mieta : Kolo.Tor; n.Text = t; k.Sama(PanelWindows.Obraz("M7,3.5 L18,13.5 H12.6 L15.4,19.6 L12.9,20.7 L10.1,14.6 L7,17.6 Z" + (on ? "" : " M3.5,3.5 L20.5,20.5"), 0xFF8FB4FF), Tr("Kursor") + ": " + t, dz * 0.5); }
        }
        internal const string ZnakMikrofonu = "M12,3 A3,3 0 0 1 15,6 V11 A3,3 0 0 1 9,11 V6 A3,3 0 0 1 12,3 Z M5,11 A7,7 0 0 0 19,11 M12,18 V21 M9,21 H15";
        internal static readonly string[] DzwiekiNagrania = { "Komputer", "Komputer i mikrofon", "Bez dźwięku" }; static readonly string[] OpisyDzwieku = { "W filmie będzie to, co słychać z głośników", "Dodatkowo Twój głos. Najlepiej w słuchawkach, bo mikrofon słyszy też głośniki", "Sam obraz" };

        // ---------- podgląd od razu po zdjęciu i nagraniu ----------
        PodgladKadru podgladK;
        void ZamknijPodgladKadru() { podgladK?.Zamknij(); podgladK = null; }
        // film: czas i skąd dźwięk; zdjęcie: czy jest też w schowku
        void PokazPodglad(string plik, BitmapSource obraz, string opis)
        {
            ZamknijPodgladKadru(); if (zamyka) return; bool film = obraz == null; var r = new Rzecz { Id = plik.ToLowerInvariant(), Nazwa = System.IO.Path.GetFileName(plik), Otworz = plik, Dom = "pliki" }; Dzwiek.Graj("wiecej", 4); var co = film ? Rodzaj.Film : Rodzaj.Zdjecie; Action Z(Action a) => () => { ZamknijPodgladKadru(); a(); };
            Button P(string znak, string t, Action a, bool mieta = false, uint barwa = 0xFF5FE3C0) { var b = PrzyciskZ(znak, t, a, mieta, 13); b.Height = 38; b.Padding = new Thickness(11, 0, 12, 2); return b; }
            var l = new List<Button> { P(ZnakOka, Tr("Zobacz"), Z(() => { if (!WidacKosmos) DoKregow(); Zobacz(r); }), true), P("M9,9 H20 V20 H9 Z M15,9 V4 H4 V15 H9", Tr("Kopiuj"), Z(() => KopiujZPodgladu(r, co))), film ? P("M3,6 H9 L11,8 H21 V19 H3 Z", Tr("Folder"), Z(() => { if (!WidacKosmos) DoKregow(); PokazWZarzadcy(System.IO.Path.GetDirectoryName(plik), plik); })) : P("M4,20 L5,15 L16,4 L20,8 L9,19 Z", Tr("Edytuj"), Z(() => Edytuj(r, co))), P("M5,7 H19 M9,7 V4 H15 V7 M7,7 L8,20 H16 L17,7", Tr("Usuń"), Z(() => UsunKadr(plik)), false, 0xFFFF8F6B) };
            l[1].ToolTip = Listwa.Dymek(Tr("Kopiuj") + " (Ctrl+C)"); podgladK = new PodgladKadru(Przestrzen.EkranMyszy(), listwa?.Skala ?? PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1, Tr(film ? "Nagranie gotowe" : "Zdjęcie gotowe"), opis, plik, obraz, l, tak => Podklad.Zatrzymany(tak || U.PodkladStoi)); podgladK.Show();
        }
        // przed chwilą zrobione, więc do kosza idzie bez pytania - meldunek ma „Cofnij”; na dysku bez kosza pytanie zostaje
        void UsunKadr(string plik) => ThreadPool.QueueUserWorkItem(_ => { bool kosz = MaKosz(plik); Dispatcher.BeginInvoke(new Action(() => { var l = new List<string> { plik }; if (kosz) { Wyrzuc(l, true); return; } if (!WidacKosmos) DoKregow(); WyrzucPliki(l); })); });
    }

    // małe okno w prawym dolnym rogu, nad Sterami i nad programem; nie zabiera klawiatury. Znika po 14 sekundach, ale nie pod myszą i nie w trakcie oglądania
    sealed class PodgladKadru : OknoKadru
    {
        const double W = 420, Obraz = 206, Brzeg = 16; readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(14) }; MediaPlayer m; internal bool Leci { get; private set; }
        static Przestrzen.Prostokat Miejsce(Przestrzen.Prostokat e, double s, bool film) { int w = (int)Math.Round((W + 2 * Brzeg) * s), h = (int)Math.Round((Wys(film) + 2 * Brzeg) * s), dol = e.B - (int)Math.Round((Pasek.Wys + 2) * s); return new Przestrzen.Prostokat { L = e.R - w - (int)(6 * s), T = dol - h, R = e.R - (int)(6 * s), B = dol }; }
        static double Wys(bool film) => 66 + Obraz + (film ? 34 : 0) + 68;
        internal PodgladKadru(Przestrzen.Prostokat ekran, double skala, string tytul, string opis, string plik, BitmapSource obraz, List<Button> guziki, Action<bool> graCos) : base(Miejsce(ekran, skala, obraz == null), true, false, false)
        {
            Title = "Velivo Orbit – podgląd"; bool film = obraz == null; double H = Wys(film); var kap = Okno.Kapsula(new Size(W, H)); kap.Margin = new Thickness(Brzeg); kap.HorizontalAlignment = HorizontalAlignment.Left; kap.VerticalAlignment = VerticalAlignment.Top; var c = new Canvas(); kap.Children.Add(c); Content = kap; void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            var t = Kolo.T(tytul, 18, FontWeights.Bold); t.TextWrapping = TextWrapping.NoWrap; Na(t, 24, 12); var op = new Grid { Width = W - 90 }; op.Children.Add(new Przewijany(Kolo.T(opis, 13, FontWeights.Normal, Kolo.Szary), W - 90) { HorizontalAlignment = HorizontalAlignment.Left }); Na(op, 24, 37);
            var x1 = new Kolo(34, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Zamknij")) }; x1.Sama(PanelWindows.Obraz("M7,7 L17,17 M17,7 L7,17", 0xFFF4F2FF), Tr("Zamknij"), 18); x1.Click += (s, e) => Zamknij(); Na(x1, W - 50, 14);
            var ramka = new Border { Width = W - 36, Height = Obraz, CornerRadius = new CornerRadius(20), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Background = Kolo.B(0xFF05060F), Cursor = Cursors.Hand }; Na(ramka, 18, 66); double y = 66 + Obraz;
            if (!film) { var im = new Image { Source = obraz, Stretch = Stretch.Uniform, Margin = new Thickness(6) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); ramka.Child = im; ramka.MouseLeftButtonUp += (s, e) => guziki[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
            else { Film(plik, ramka, Na, y + 8, graCos); y += 34; }
            var rz = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var b in guziki) { b.Margin = new Thickness(3, 0, 3, 0); rz.Children.Add(b); } var vb = new Viewbox { Child = rz, StretchDirection = StretchDirection.DownOnly, MaxWidth = W - 30 }; var g = new Grid { Width = W, Height = 44 }; vb.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(vb); Na(g, 0, y + 12);
            zegar.Tick += Dziennik.Pewnie(() => { if (IsMouseOver || Leci) { zegar.Interval = TimeSpan.FromSeconds(4); return; } zegar.Stop(); var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)); a.Completed += (s, e) => Zamknij(); BeginAnimation(OpacityProperty, a); }); zegar.Start();
            SkrotKopiuj(() => guziki[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
            var wj = new TranslateTransform(); kap.RenderTransform = wj; Loaded += (s, e) => { wj.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(40, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); kap.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))); };
            Closed += (s, e) => { zegar.Stop(); if (m == null) return; if (Leci) { Leci = false; graCos(false); } m.Close(); m = null; };   // bez zamknięcia odtwarzacz trzyma plik i nie dałoby się go usunąć
        }
        // Ctrl+C należy do okienka, dopóki nie klikniesz albo nie zaczniesz pisać w innym programie; najechanie na okienko oddaje mu skrót z powrotem
        void SkrotKopiuj(Action kopiuj)
        {
            bool mam = false; var wcisniete = new bool[256]; for (int i = 1; i < 256; i++) wcisniete[i] = Wcisniety(i); var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            void Daj(bool tak) { if (tak == mam) return; if (tak) mam = RegisterHotKey(Ja, 2, 0x4002, 0x43); else { UnregisterHotKey(Ja, 2); mam = false; } }
            z.Tick += Dziennik.Pewnie(() =>
            {
                bool nowy = false; for (int i = 1; i < 256; i++) { bool w = Wcisniety(i); if (w && !wcisniete[i] && i != 0x11 && i != 0xA2 && i != 0xA3 && i != 0x43 && i != 0x56) nowy = true; wcisniete[i] = w; }
                if (IsMouseOver) Daj(true); else if (nowy) Daj(false);
            });
            SourceInitialized += (s, e) => { HwndSource.FromHwnd(Ja).AddHook((IntPtr h, int n, IntPtr w, IntPtr l, ref bool ok) => { if (n == 0x312 && w.ToInt32() == 2) { ok = true; kopiuj(); } return IntPtr.Zero; }); Daj(true); z.Start(); };
            Closing += (s, e) => { z.Stop(); Daj(false); };
        }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); static bool Wcisniety(int k) => (GetAsyncKeyState(k) & 0x8000) != 0;
        // pierwsza klatka od razu, gra po kliknięciu
        void Film(string plik, Border ramka, Action<FrameworkElement, double, double> Na, double y, Action<bool> graCos)
        {
            var g = new Grid(); ramka.Child = g; var ek = new Rectangle { Margin = new Thickness(6), IsHitTestVisible = false }; g.Children.Add(ek); var kula = new Kolo(64, Kolo.TloProgram, Kolo.Mieta, 2); g.Children.Add(kula); kula.HorizontalAlignment = HorizontalAlignment.Center; kula.VerticalAlignment = VerticalAlignment.Center; double szer = W - 150;
            var a = Kolo.T("0:00", 13, FontWeights.Normal, Kolo.Szary); var b = Kolo.T("", 13, FontWeights.Normal, Kolo.Szary); foreach (var n in new[] { a, b }) n.TextWrapping = TextWrapping.NoWrap; Na(a, 24, y); Na(b, W - 60, y); var pas = new Grid { Width = szer, Height = 20, Background = Brushes.Transparent, Cursor = Cursors.Hand }; var ile = new Border { Width = 0, Height = 6, CornerRadius = new CornerRadius(3), Background = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Left }; pas.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Kolo.Tor }); pas.Children.Add(ile); Na(pas, 75, y);
            void Znak() { kula.Sama(PanelWindows.Obraz(Leci ? "M8.5,6 V18 M15.5,6 V18" : "M8,5 L19,12 L8,19 Z", 0xFF5FE3C0), Tr(Leci ? "Zatrzymaj" : "Odtwarzaj"), 32); kula.Opacity = Leci ? 0 : 1; } Znak(); bool koniec = false; TimeSpan Cal() => m?.NaturalDuration.HasTimeSpan == true ? m.NaturalDuration.TimeSpan : TimeSpan.Zero; string C(TimeSpan t) => t.ToString(t.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
            void Gdzie() { var c = Cal(); if (m == null || c.Ticks == 0) return; ile.Width = szer * Math.Max(0, Math.Min(1, m.Position.Ticks / (double)c.Ticks)); a.Text = C(m.Position); }
            var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; z.Tick += Dziennik.Pewnie(() => { if (!Otwarte || !Leci) { z.Stop(); return; } Gdzie(); });
            void Graj() { if (m == null) return; if (koniec) { m.Position = TimeSpan.Zero; koniec = false; } Leci = !Leci; if (Leci) { m.Play(); z.Start(); } else m.Pause(); graCos(Leci); Znak(); }
            kula.Click += (s, e) => Graj(); ramka.MouseLeftButtonUp += (s, e) => { if (!e.Handled) Graj(); }; pas.MouseLeftButtonDown += (s, e) => { e.Handled = true; var c = Cal(); if (c.Ticks == 0) return; koniec = false; m.Position = TimeSpan.FromTicks((long)(c.Ticks * Math.Max(0, Math.Min(1, e.GetPosition(pas).X / szer)))); Gdzie(); }; ramka.MouseEnter += (s, e) => kula.Opacity = 1; ramka.MouseLeave += (s, e) => kula.Opacity = Leci ? 0 : 1;
            m = new MediaPlayer { ScrubbingEnabled = true }; m.MediaOpened += (s, e) => { if (m == null) return; b.Text = C(Cal()); if (!m.HasVideo) return; var br = new DrawingBrush(new VideoDrawing { Player = m, Rect = new Rect(0, 0, m.NaturalVideoWidth, m.NaturalVideoHeight) }) { Stretch = Stretch.Uniform }; ek.Fill = br; m.Pause(); m.Position = TimeSpan.FromMilliseconds(1); };
            m.MediaEnded += (s, e) => { koniec = true; if (Leci) { Leci = false; graCos(false); } Gdzie(); Znak(); }; m.MediaFailed += (s, e) => { Dziennik.Blad(e.ErrorException, "podgląd nagrania"); kula.Visibility = Visibility.Collapsed; var n = Kolo.T(Tr("Podgląd się nie udał, ale film jest zapisany"), 14, FontWeights.Normal, Kolo.B(0xFFC9C8E4)); n.VerticalAlignment = VerticalAlignment.Center; n.MaxWidth = 280; g.Children.Add(n); }; m.Open(new Uri(plik)); m.Pause();
        }
    }

    // mikrofon w wyborze nagrania: mówi tylko, jak głośno go słychać. Niczego nie zapisuje i działa wyłącznie, dopóki wybór jest otwarty
    sealed class SluchMikrofonuNaZywo : IDisposable
    {
        internal static Func<Func<double>> Zrodlo = null;   // w próbach podstawiane
        volatile bool koniec; double szczyt; internal volatile string Blad; internal bool? Zabroniony { get; private set; }
        internal double Szczyt => Interlocked.Exchange(ref szczyt, 0);
        internal SluchMikrofonuNaZywo()
        {
            new Thread(() =>
            {
                SluchGlosnikow s = null; var b = new byte[Nagranie.Hz * 4]; try
                {
                    if (Zrodlo != null) { var f = Zrodlo(); while (!koniec) { Interlocked.Exchange(ref szczyt, f()); Thread.Sleep(40); } return; }
                    s = new SluchGlosnikow(true); while (!koniec) { int n = 0, naj = 0; while (s.Czytaj(ref b, ref n)) { } for (int i = 0; i + 1 < n; i += 2) naj = Math.Max(naj, Math.Abs((int)BitConverter.ToInt16(b, i))); if (n > 0 && naj / 32768.0 > szczyt) Interlocked.Exchange(ref szczyt, naj / 32768.0); Thread.Sleep(30); }
                }
                catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is UnauthorizedAccessException) { Zabroniony = ex is UnauthorizedAccessException || ex.HResult == unchecked((int)0x80070005); if (!koniec) Dziennik.Uwaga("mikrofon: " + ex.Message + " " + ex.HResult.ToString("X8")); Blad = Tr(Zabroniony == true ? "Windows nie daje mikrofonu. Kliknij" : "Nie widzę mikrofonu. Kliknij"); }
                finally { s?.Dispose(); }
            }) { IsBackground = true, Name = "Velivo-mikrofon" }.Start();
        }
        public void Dispose() => koniec = true;
    }

    // głos dokładany do dźwięku komputera. Obie karty mają własne zegary, więc próbka mikrofonu trafia w miejsce filmu wyliczone z czasu nadejścia, z zapasem 60 ms na to, że przyjdzie później; rozjazd ponad 100 ms jest wyrównywany
    sealed class Domieszka
    {
        const int Zapas = Nagranie.Hz * 60 / 1000, Rozjazd = Nagranie.Hz / 10; readonly Queue<(byte[] b, long od)> kolej = new Queue<(byte[], long)>(); long nast = -1;
        // teraz = ramka filmu z chwili odczytu
        internal void Dodaj(byte[] b, int n, long teraz) { if (n < 4) return; long ma = teraz - n / 4 + Zapas; if (nast < 0 || Math.Abs(ma - nast) > Rozjazd) nast = ma; var k = new byte[n]; Buffer.BlockCopy(b, 0, k, 0, n); kolej.Enqueue((k, nast)); nast += n / 4; }
        internal void Przerwa() => nast = -1;
        // b - kawałek dźwięku komputera zaczynający się w ramce od
        internal void Dolacz(byte[] b, int n, long od)
        {
            long doK = od + n / 4; foreach (var (k, p) in kolej)
            {
                long a = Math.Max(od, p), z = Math.Min(doK, p + k.Length / 4); for (long i = a; i < z; i++) for (int s = 0; s < 4; s += 2) { int x = (int)(i - od) * 4 + s, y = (int)(i - p) * 4 + s, v = Math.Max(-32768, Math.Min(32767, (short)(b[x] | b[x + 1] << 8) + (short)(k[y] | k[y + 1] << 8))); b[x] = (byte)v; b[x + 1] = (byte)(v >> 8); }
            }
            while (kolej.Count > 0 && kolej.Peek().od + kolej.Peek().b.Length / 4 <= doK) kolej.Dequeue();
        }
    }
}
