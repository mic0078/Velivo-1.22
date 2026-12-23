using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 〰 listwa pod programem zamiast paska Windows: powrót do kręgów, koła działających programów, obok siebie, zamknij. Widać ją tylko, gdy na wierzchu jest program; klawiatura zostaje w programie
    sealed class Listwa : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);

        readonly Okno o; readonly Przestrzen p; readonly StackPanel kola = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBlock godzina = Kolo.T("", 17); readonly Button czas, otwarte, programy; readonly Kacik kacik; readonly StackPanel prawa = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; readonly Dictionary<IntPtr, Kolo> bylo = new Dictionary<IntPtr, Kolo>(); readonly Dictionary<string, ImageSource> ikony = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase); readonly Oprawa oprawa, pytanie; IntPtr ja; double skala = 1; int wysPx; string stan = "";
        internal const double Wys = 62; internal double Skala => skala;

        internal Listwa(Okno o, Przestrzen p)
        {
            this.o = o; this.p = p; kacik = new Kacik(44, t => { o.DoKregow(); o.OtworzTemat(t); }); oprawa = new Oprawa(o, 28); pytanie = new Oprawa(o, 18); Title = "Velivo Orbit – listwa"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Background = Kolo.Tapeta(); FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; UseLayoutRounding = true;
            var g = new Grid { Margin = new Thickness(14, 0, 14, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dom = Okno.Przycisk(Tr("Kręgi"), 16, o.DoKregow, true); dom.Height = 44; dom.VerticalAlignment = VerticalAlignment.Center; dom.ToolTip = Dymek(Tr("Wraca na początek. Nic się nie zamyka")); g.Children.Add(dom); dom.Click += (s, e) => { if (o.U.ZnaPowrot) return; o.U.ZnaPowrot = true; o.U.Zapisz(); dom.BeginAnimation(OpacityProperty, null); };
            if (!o.U.ZnaPowrot && o.Anim) dom.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });   // spokojnie pulsuje, dopóki ktoś raz nie wróci
            otwarte = Okno.Przycisk("", 15, () => { o.DoKregow(); o.Otwarte(); }, false); otwarte.Height = 44; otwarte.MaxWidth = 122; otwarte.Padding = new Thickness(14, 0, 14, 1); otwarte.Margin = new Thickness(8, 0, 0, 0); otwarte.VerticalAlignment = VerticalAlignment.Center; otwarte.ToolTip = Dymek(Tr("Otwarte programy i pulpity")); g.Children.Remove(dom); var lewa = new StackPanel { Orientation = Orientation.Horizontal }; lewa.Children.Add(dom); lewa.Children.Add(otwarte); programy = Okno.Przycisk(Tr("Programy"), 15, () => { o.DoKregow(); o.OtworzMiejsce("programy"); }, false); programy.Height = 44; programy.Padding = new Thickness(14, 0, 14, 1); programy.Margin = new Thickness(8, 0, 0, 0); programy.VerticalAlignment = VerticalAlignment.Center; programy.ToolTip = Dymek(Tr("Wszystkie programy od A do Z")); lewa.Children.Add(programy); g.Children.Add(lewa);
            Grid.SetColumn(kola, 1); kola.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(kola); Grid.SetColumn(prawa, 2); g.Children.Add(prawa);
            Content = new Border { BorderBrush = Kolo.Linia, BorderThickness = new Thickness(0, 1, 0, 0), Child = g }; czas = Okno.Przycisk("", 17, () => { o.DoKregow(); o.Kalendarz(DateTime.Today); }, false); czas.Content = godzina; czas.Height = 48; czas.Padding = new Thickness(12, 0, 12, 1); czas.VerticalAlignment = VerticalAlignment.Center; czas.BorderBrush = Brushes.Transparent; czas.Background = Brushes.Transparent; czas.ToolTip = Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(czas, Tr("Kalendarz"));
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80); };   // kliknięcie nie zabiera klawiatury programowi; listwy nie ma w Alt+Tab
            p.Tyk += Pasek; zegar.Tick += Dziennik.Pewnie(() => { if (Przestrzen.NakladkaTeraz) return; p.Pilnuj(); if (IsVisible) { Opraw(); Obejrzyj(); } Odswiez(); });
        }
        // narożniki programu oglądane 2, 6 i 20 s po wyjściu na wierzch - potem spokój, żeby nic nie zużywać
        IntPtr ogladany; int raz;
        void Obejrzyj()
        {
            var h = p.Teraz; if (h == IntPtr.Zero || p.FilmNaCalymEkranie) return; if (h != ogladany) { ogladany = h; raz = 0; } raz++; if (raz != 1 && raz != 3 && raz != 10) return; var prog = Win.Program(h); if (prog == "") return;
            Rogi.Zmierz(h, p.Pole(h), skala, r => Dispatcher.BeginInvoke(new Action(() => { var w = o.U.Rog(prog); int byl = w.R; if (Rogi.Naucz(w, r)) Opraw(); if (byl != w.R || w.Zgodnych > 0) o.U.Zapisz(); })));
        }
        internal static ToolTip Dymek(string t) => new ToolTip { Content = Kolo.T(t, 14, FontWeights.Normal), Background = Kolo.TloDymka, BorderBrush = Kolo.Linia, Padding = new Thickness(12, 6, 12, 7), Placement = System.Windows.Controls.Primitives.PlacementMode.Top };

        // wysokość listwy w punktach ekranu: zawsze zasłania cały pasek Windows, gdy jest na dole
        // przy programie bez oprawy (Luzem) tylko tyle, ile ma pasek - zmaksymalizowane okno kończy się dokładnie nad nim
        internal int Policz() { skala = PresentationSource.FromVisual(o)?.CompositionTarget?.TransformToDevice.M22 ?? 1; return Math.Max((int)Math.Round(Wys * skala), p.PasekWindows()); }

        internal void Pokaz(bool tak)
        {
            if (!tak || p.FilmNaCalymEkranie) { zegar.Stop(); oprawa.Schowaj(); pytanie.Schowaj(); if (IsVisible) Hide(); return; }
            int px = p.Teraz == IntPtr.Zero && p.PasekWindows() is int pw && pw >= 40 * skala ? pw : Policz(); if (px != wysPx && p.Teraz == IntPtr.Zero) { wysPx = px; Height = px / skala; } else if (px != wysPx) { wysPx = px; p.Listwa(px, skala); } bool nowa = !IsVisible; var e = p.Ekran();
            if (nowa) { Height = px / skala; Width = e.W / skala; Show(); if (o.Anim) { var t = new TranslateTransform(); ((UIElement)Content).RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(px / skala, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); } }
            SetWindowPos(ja, new IntPtr(-1), e.L, e.B - px, e.W, px, 0x10); zegar.Start(); Opraw(); Odswiez();   // nad paskiem Windows także wtedy, gdy ten sam się podniósł
        }

        // oprawa wokół programów i małych pytań; wołane przy zmianie i co 2 s (tytuł, przesunięte pytanie)
        void Opraw()
        {
            var e = p.Ekran(); e.B -= wysPx; var l = p.Widoczne.Select(h => new Oprawa.Otwor { H = h, P = p.Pole(h), Tytul = Win.Tytul(h), Teraz = h == p.Teraz, Rog = o.U.Rog(Win.Program(h)).R }).ToList(); if (l.Count == 0) { oprawa.Schowaj(); pytanie.Schowaj(); return; }
            oprawa.Pokaz(e, l, skala, false, o.IkonaProgramu(Win.Program(p.Teraz), i => { if (IsVisible) Opraw(); }));
            if (!p.Pytanie(out var q, out var t)) { pytanie.Schowaj(); return; } int k = (int)Math.Round(12 * skala), g = (int)Math.Round(42 * skala);
            pytanie.Pokaz(new Przestrzen.Prostokat { L = t.L - k, T = t.T - g, R = t.R + k, B = t.B + k }, new List<Oprawa.Otwor> { new Oprawa.Otwor { H = q, P = t, Tytul = Win.Tytul(q), Teraz = true, Rog = Rogi.Najmniej } }, skala, true, null);
        }
        readonly Dictionary<string, Kolo> czekaja = new Dictionary<string, Kolo>();   // koła ulubionych, które teraz nie działają
        void Odswiez()
        {
            var t = DateTime.Now.ToString("HH:mm"); if (godzina.Text != t) godzina.Text = t; kacik.Odswiez(); if (p.FilmNaCalymEkranie) { Pokaz(false); return; }
            var l = o.OtwarteTutaj().OrderBy(x => bylo.ContainsKey(x.h) ? 0 : 1).ToList(); var kolej = bylo.Keys.Where(h => l.Any(x => x.h == h)).Concat(l.Select(x => x.h)).Distinct().ToList();   // stałe miejsca: nowe dochodzą z prawej
            // ulubione stoją zawsze pierwsze i na swoich miejscach: działające jako swoje okna, reszta czeka na kliknięcie; dalej pozostałe działające
            var ul = o.NaListwie(); var wpisy = new List<(IntPtr h, Rzecz r)>(); foreach (var r in ul) { var ok = kolej.Where(h => o.ToSamo(r, l.First(x => x.h == h).prog)).ToList(); if (ok.Count == 0) wpisy.Add((IntPtr.Zero, r)); foreach (var h in ok) wpisy.Add((h, r)); } wpisy = wpisy.Concat(kolej.Select(h => (h, (Rzecz)null))).GroupBy(x => x.h != IntPtr.Zero ? x.h.ToString() : x.Item2.Id).Select(x => x.First()).ToList();
            var no = o.NapisOtwarte(l.Count); if (((TextBlock)otwarte.Content).Text != no) ((TextBlock)otwarte.Content).Text = no;
            string nowy = string.Join("|", wpisy.Select(x => x.h != IntPtr.Zero ? x.h.ToString() : x.r.Id)) + "#" + p.Biezacy + p.Para + p.Czeka; if (nowy == stan) return; stan = nowy;
            programy.Visibility = Width < 1150 ? Visibility.Collapsed : Visibility.Visible; double d = 46; int ile = Math.Max(1, (int)((Width - (Width < 1150 ? 620 : 732) - kacik.Children.Count * 52) / (d + 10))); if (wpisy.Count > ile) { var na = wpisy.FindIndex(x => x.h == p.Teraz && x.h != IntPtr.Zero); var w = wpisy.Take(ile).ToList(); if (na >= ile) w[ile - 1] = wpisy[na]; wpisy = w; }
            kola.Children.Clear(); var stareK = new Dictionary<IntPtr, Kolo>(bylo); bylo.Clear();
            foreach (var (h, r) in wpisy)
            {
                if (h == IntPtr.Zero)
                {
                    if (!czekaja.TryGetValue(r.Id, out var c)) { c = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0), R = r, Srodek = new Point(o.ActualWidth / 2, o.ActualHeight / 2) }; var ck = c; c.Sama(r.Ikona, r.Nazwa, d * 0.6); if (r.Ikona == null) o.DajIkone(r, z => ck.Obraz(z)); c.ToolTip = Dymek(r.Nazwa); c.Click += (s, e) => o.Otworz(r, ck.Srodek); c.MouseRightButtonUp += (s, e) => { e.Handled = true; o.DoKregow(); o.Menu(ck, ck.Srodek); }; czekaja[r.Id] = c; }
                    kola.Children.Add(c); continue;
                }
                var prog = l.First(x => x.h == h).prog; bool teraz = h == p.Biezacy || p.WParze(h) && p.WParze(p.Teraz); bool swieze = !stareK.TryGetValue(h, out var k);
                if (swieze) { var uch = h; k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0) }; var n = System.IO.Path.GetFileNameWithoutExtension(prog); k.Sama(o.IkonaProgramu(prog, i => { if (i != null) k.Obraz(i); }), n, d * 0.6); k.Click += (s, e) => { p.NieCzekajNaDrugi(); Win.Pokaz(uch); p.Pokaz(uch); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; o.MenuOkna(uch, prog); }; }
                k.ToolTip = Dymek(Win.Tytul(h)); k.BorderBrush = Kolo.Mieta; k.Tag = teraz ? 3.5 : 1.2; bylo[h] = k; kola.Children.Add(k);
                if (swieze && o.Anim) k.Wplyn(new Point(k.Srodek.X, k.Srodek.Y + 30), false, 0);
            }
            prawa.Children.Clear(); if (p.Teraz != IntPtr.Zero) { D(p.Para && p.WParze(p.Teraz) ? Tr("Tylko ten") : Tr("Obok"), () => { if (p.Para && p.WParze(p.Teraz)) p.Sam(); else { p.CzekajNaDrugi(); o.DoKregow(); o.Powiedz(Tr("Wybierz, co ma stanąć obok")); } }); } if (p.Biezacy != IntPtr.Zero) { var h = p.Biezacy; D(Tr("Zamknij"), () => Win.Zamknij(new[] { h })); }
            var pr = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; pr.Sama(PanelWindows.Obraz(PanelWindows.T("Dźwięk")), Tr("Pod ręką"), 24); pr.ToolTip = Dymek(Tr("Pod ręką: głośność, jasność, Wi-Fi i inne")); pr.Click += (s, e) => o.PodReka(p.Biezacy); pr.MouseWheel += (s, e) => o.GlosniejCiszej(e.Delta > 0 ? 4 : -4); prawa.Children.Add(pr);
            prawa.Children.Add(kacik); prawa.Children.Add(czas);
        }
        // kółko myszy nad „Pod ręką” zmienia głośność; wartość widać chwilę zamiast godziny
        internal void Glosnosc(int v) => godzina.Text = v + "%";
        void D(string t, Action a) { var b = Okno.Przycisk(t, 15, a, false); b.Height = 44; b.Margin = new Thickness(0, 0, 8, 0); prawa.Children.Add(b); }
        // pełny ekran (film, F11) nie zmienia okna na wierzchu, więc wejście i wyjście zauważamy sami
        void Pasek() { if (Przestrzen.NakladkaTeraz) return; if (p.Biezacy != IntPtr.Zero && p.FilmNaCalymEkranie == IsVisible) Pokaz(true); else if (IsVisible) Przestrzen.PasekPodListwe(ja); }
        protected override void OnClosed(EventArgs e) { p.Tyk -= Pasek; zegar.Stop(); kacik.Koniec(); oprawa.Close(); pytanie.Close(); base.OnClosed(e); }
    }
}
