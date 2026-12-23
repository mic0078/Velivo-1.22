using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace VelivoPulpit
{
    // 🪐 cały ekran w kręgach: środek (pulpit użytkownika albo tytuł miejsca) i koła wokół niego. Bez okien, siatek i list Windows.
    sealed class Okno : Window
    {
        enum Typ { Srodek, Miejsce, Folder, Dostosuj, Ustawienia }
        sealed class Widok { internal Typ T; internal string Id = "", Tytul = "", Sciezka; internal int Obrot; internal List<Rzecz> Tresc; internal string Blad; }

        internal readonly Uklad U; readonly Czytnik cz; internal List<Rzecz> Wszystko = new List<Rzecz>();
        readonly Stack<Widok> droga = new Stack<Widok>(); Widok w = new Widok(); int obrotSrodka; bool czyta = true;
        readonly Canvas pole = new Canvas { Background = Brushes.Transparent, ClipToBounds = true }, nakladka = new Canvas { Background = Kolo.B(0xB30A0B18), Visibility = Visibility.Collapsed };
        readonly TextBlock stan = Kolo.T("", 15, FontWeights.Normal, Kolo.Szary), dymekT = Kolo.T("", 16); readonly Border dymek; readonly TextBox szukaj; readonly StackPanel wyniki = new StackPanel(); readonly Border wynikiR;
        readonly Dictionary<string, Point> gdzie = new Dictionary<string, Point>(); readonly Dictionary<string, ImageSource> rysunki = new Dictionary<string, ImageSource>();
        Dictionary<string, List<IntPtr>> dziala = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }, dymekZ = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) }, zmiana = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        readonly List<FileSystemWatcher> nasluch = new List<FileSystemWatcher>(); TextBlock godzina; Border tarczaSrodka; double srSrodka; IInputElement przedNakladka;

        internal Okno(Czytnik c, Uklad u)
        {
            cz = c; U = u; Title = "Velivo Pulpit"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; Background = Velivo.VelivoTlo.Tlo(); FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; UseLayoutRounding = true;
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/VelivoPulpit;component/pulpit.ico"));
            var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var gora = new DockPanel { Margin = new Thickness(20, 14, 20, 0), LastChildFill = true }; Pigulka(gora, Tr("Wróć do zwykłego Windows"), Close); Pigulka(gora, Tr("Dostosuj"), () => Wejdz(new Widok { T = Typ.Dostosuj, Tytul = Tr("Dostosuj") }, null));
            stan.TextAlignment = TextAlignment.Left; stan.HorizontalAlignment = HorizontalAlignment.Left; stan.VerticalAlignment = VerticalAlignment.Center; stan.TextTrimming = TextTrimming.CharacterEllipsis; stan.TextWrapping = TextWrapping.NoWrap; gora.Children.Add(stan); g.Children.Add(gora);
            Grid.SetRow(pole, 1); g.Children.Add(pole);
            szukaj = new TextBox { FontSize = 19, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Kolo.Czcionka }; System.Windows.Automation.AutomationProperties.SetName(szukaj, Tr("Napisz, czego szukasz"));
            var podp = Kolo.T(Tr("Napisz, czego szukasz"), 19, FontWeights.Normal, Kolo.Szary); podp.HorizontalAlignment = HorizontalAlignment.Left; podp.VerticalAlignment = VerticalAlignment.Center; podp.IsHitTestVisible = false; podp.Margin = new Thickness(3, 0, 0, 0);
            var sg = new Grid(); sg.Children.Add(podp); sg.Children.Add(szukaj); var linia = new Border { MaxWidth = 600, Height = 54, CornerRadius = new CornerRadius(27), Background = Kolo.B(0xD90C0E1A), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(24, 0, 24, 0), Margin = new Thickness(20, 4, 20, 18), Child = sg };
            szukaj.GotKeyboardFocus += (s, e) => linia.BorderBrush = Kolo.Mieta; szukaj.LostKeyboardFocus += (s, e) => linia.BorderBrush = Kolo.Linia; Grid.SetRow(linia, 2); g.Children.Add(linia);
            wynikiR = new Border { MaxWidth = 600, CornerRadius = new CornerRadius(26), Background = Kolo.B(0xF715172A), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(20, 0, 20, 8), VerticalAlignment = VerticalAlignment.Bottom, Child = wyniki, Visibility = Visibility.Collapsed }; Grid.SetRow(wynikiR, 1); g.Children.Add(wynikiR);
            Grid.SetRowSpan(nakladka, 3); g.Children.Add(nakladka);
            dymekT.MaxWidth = 640; dymek = new Border { CornerRadius = new CornerRadius(22), Background = Kolo.B(0xF715172A), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1), Padding = new Thickness(22, 10, 22, 11), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20, 64, 20, 0), Child = dymekT, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Grid.SetRowSpan(dymek, 3); g.Children.Add(dymek);
            Content = g; Velivo.VelivoTlo.Podpis(this);

            szukaj.TextChanged += (s, e) => { podp.Visibility = szukaj.Text == "" ? Visibility.Visible : Visibility.Collapsed; Szukaj(); };
            szukaj.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && wyniki.Children.Count > 0) { e.Handled = true; ((Button)wyniki.Children[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); } else if (e.Key == Key.Down && wyniki.Children.Count > 0) { e.Handled = true; ((Button)wyniki.Children[0]).Focus(); } };
            pole.SizeChanged += (s, e) => { gdzie.Clear(); Rysuj(null, false); };
            pole.MouseWheel += (s, e) => Obroc(e.Delta < 0 ? 1 : -1, e.GetPosition(pole));
            pole.PreviewMouseMove += (s, e) => Ciagnij(e); pole.PreviewMouseLeftButtonUp += (s, e) => Pusc(e); pole.LostMouseCapture += (s, e) => { if (ciagniete != null && pole.IsMouseCaptured == false && ruch) Porzuc(); };
            pole.MouseRightButtonUp += (s, e) => { if (ReferenceEquals(e.OriginalSource, pole) || e.OriginalSource is Shape) { e.Handled = true; Przejdz(e.GetPosition(Ekran)); } };
            nakladka.MouseLeftButtonUp += (s, e) => { if (ReferenceEquals(e.OriginalSource, nakladka)) ZamknijNakladke(); }; nakladka.MouseRightButtonUp += (s, e) => { e.Handled = true; ZamknijNakladke(); };
            PreviewKeyDown += Klawisz; PreviewTextInput += (s, e) => { if (nakladka.Visibility != Visibility.Visible && !szukaj.IsKeyboardFocused && e.Text.Length > 0 && char.IsLetterOrDigit(e.Text[0])) { szukaj.Focus(); szukaj.Text += e.Text; szukaj.CaretIndex = szukaj.Text.Length; e.Handled = true; } };
            dymekZ.Tick += (s, e) => { dymekZ.Stop(); dymek.Visibility = Visibility.Collapsed; }; int tyk = 0; zegar.Tick += (s, e) => { if (godzina != null && godzina.Text != Godzina()) godzina.Text = Godzina(); if (IsActive && ++tyk % 3 == 0) SprawdzDziala(); }; zmiana.Tick += (s, e) => { zmiana.Stop(); Wczytaj(); };
            Activated += (s, e) => { zegar.Start(); SprawdzDziala(); }; Deactivated += (s, e) => zegar.Stop();   // w tle program nie robi nic
            Loaded += (s, e) => { Focus(); Wczytaj(); Nasluchuj(); }; Closed += (s, e) => { foreach (var n in nasluch) n.Dispose(); zegar.Stop(); zmiana.Stop(); ikony.Set(); };
            Dopowiedz();
        }
        static string Godzina() => DateTime.Now.ToString("HH:mm");
        bool Anim => !U.BezAnimacji && SystemParameters.ClientAreaAnimation;

        void Pigulka(DockPanel p, string t, Action a) { var b = Przycisk(t, 15, a, false); b.Height = 44; b.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); p.Children.Add(b); }
        static readonly ControlTemplate _pigulka = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='b' CornerRadius='22' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#FF3F3870'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#FF5FE3C0'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        static Button Przycisk(string t, double pismo, Action a, bool mieta) { var n = Kolo.T(t, pismo); n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; var b = new Button { Template = _pigulka, Content = n, Background = Kolo.TloProgram, BorderBrush = mieta ? Kolo.Mieta : Kolo.Linia, Padding = new Thickness(18, 4, 18, 5), Foreground = Kolo.Napis, Cursor = Cursors.Hand, FocusVisualStyle = null }; b.Click += (s, e) => a(); return b; }

        // ---------- odczyt ----------
        void Wczytaj()
        {
            var t = new Thread(() =>
            {
                List<Rzecz> l; string[] bl; lock (cz) { cz.Bledy.Clear(); l = cz.Czytaj(); bl = cz.Bledy.ToArray(); }
                Dispatcher.BeginInvoke(new Action(() => { var st = new Dictionary<string, Rzecz>(); foreach (var r in Wszystko) st[r.Id] = r; foreach (var r in l) if (st.TryGetValue(r.Id, out var s)) r.Ikona = s.Ikona; Wszystko = l; bool pierwszy = czyta; czyta = false; if (bl.Length > 0) Powiedz(Tr("Nie udało się odczytać: ") + string.Join(", ", bl)); SprawdzDziala(); Rysuj(null, pierwszy); Szukaj(); }));
            }) { IsBackground = true, Name = "Velivo-odczyt" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Nasluchuj()
        {
            foreach (var f in cz.Pulpity.Concat(cz.MenuStart).Distinct(StringComparer.OrdinalIgnoreCase))
                try
                {
                    if (!Directory.Exists(f)) continue; var n = new FileSystemWatcher(f) { IncludeSubdirectories = cz.MenuStart.Contains(f), NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    void Z() => Dispatcher.BeginInvoke(new Action(() => { zmiana.Stop(); zmiana.Start(); })); n.Created += (s, e) => Z(); n.Deleted += (s, e) => Z(); n.Renamed += (s, e) => Z(); n.EnableRaisingEvents = true; nasluch.Add(n);
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, f); }
        }
        void SprawdzDziala()
        {
            var d = Win.Dzialajace(); bool inne = d.Count != dziala.Count || d.Keys.Any(k => !dziala.ContainsKey(k)); dziala = d; if (!inne) return;
            foreach (var k in pole.Children.OfType<Kolo>()) Obwod(k);
        }
        bool Dziala(Rzecz r) => r.Program && r.Cel != "" && dziala.ContainsKey(r.Cel);
        void Obwod(Kolo k) { bool z = k.R != null ? Dziala(k.R) : k.Miejsce != null && k.Miejsce != "programy" && Wszystko.Any(r => Dziala(r) && U.Miejsce(r) == k.Miejsce); k.BorderBrush = z ? Kolo.Mieta : k.Srodkowe ? Brushes.Transparent : Kolo.Linia; k.Tag = z ? k.Srodkowe ? 2.0 : 3.0 : 1.0; }

        // ikony: jeden wątek, tylko te, które widać; najnowsza prośba pierwsza
        readonly Stack<Rzecz> kolejka = new Stack<Rzecz>(); readonly AutoResetEvent ikony = new AutoResetEvent(false); Thread watekIkon; readonly HashSet<string> bezIkony = new HashSet<string>();
        void ChceIkone(Rzecz r)
        {
            if (r.Ikona != null || r.Otworz == "" || bezIkony.Contains(r.Id)) return; lock (kolejka) kolejka.Push(r); ikony.Set();
            if (watekIkon != null) return;
            watekIkon = new Thread(() =>
            {
                while (true)
                {
                    Rzecz x = null; lock (kolejka) if (kolejka.Count > 0) x = kolejka.Pop();
                    if (x == null) { ikony.WaitOne(); if (Dispatcher.HasShutdownStarted) return; continue; }
                    if (x.Ikona != null) continue; ImageSource i = null; try { i = Ikony.Pobierz(x); } catch (Exception ex) { Dziennik.Blad(ex, "ikona"); }
                    Dispatcher.BeginInvoke(new Action(() => { if (i == null) { bezIkony.Add(x.Id); return; } x.Ikona = i; foreach (var k in pole.Children.OfType<Kolo>()) if (k.R != null && k.R.Id == x.Id) { k.R.Ikona = i; k.Obraz(i); } }), DispatcherPriority.Background);
                }
            }) { IsBackground = true, Name = "Velivo-ikony", Priority = ThreadPriority.BelowNormal }; watekIkon.SetApartmentState(ApartmentState.STA); watekIkon.Start();
        }

        // ---------- widoki ----------
        void Wejdz(Widok n, Point? skad) { if (w.T != Typ.Srodek || droga.Count == 0) droga.Push(w); w = n; ZamknijNakladke(); szukaj.Text = ""; if (n.T == Typ.Folder && n.Tresc == null) CzytajFolder(n); Rysuj(skad, true); if (skad != null) Fala(skad.Value); }
        // miękka fala od klikniętego koła
        void Fala(Point p)
        {
            if (!Anim) return; double d = Najwieksze(9); var s = new ScaleTransform(0.6, 0.6); var e = new Ellipse { Width = d, Height = d, Stroke = Kolo.Mieta, StrokeThickness = 2.5, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = s }; Canvas.SetLeft(e, p.X - d / 2); Canvas.SetTop(e, p.Y - d / 2); pole.Children.Insert(0, e);
            var t = TimeSpan.FromMilliseconds(620); var q = new CubicEase { EasingMode = EasingMode.EaseOut }; s.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(3.2, t) { EasingFunction = q }); s.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(3.2, t) { EasingFunction = q }); var o = new DoubleAnimation(0.7, 0, t); o.Completed += (x, y) => pole.Children.Remove(e); e.BeginAnimation(OpacityProperty, o);
        }
        void Wstecz() { if (droga.Count == 0) return; w = droga.Pop(); if (w.T == Typ.Srodek) droga.Clear(); Rysuj(null, true); }
        void DoSrodka() { droga.Clear(); w = new Widok(); szukaj.Text = ""; Rysuj(null, true); }
        internal void OtworzMiejsce(string m, Point? skad = null) => Wejdz(new Widok { T = Typ.Miejsce, Id = m, Tytul = U.Nazwa(m) }, skad);

        void CzytajFolder(Widok n)
        {
            var t = new Thread(() =>
            {
                List<Rzecz> l = null; string b = null; try { l = new Czytnik().Folder(n.Sciezka); }
                catch (UnauthorizedAccessException) { b = Tr("Brak dostępu do tego folderu"); } catch (DirectoryNotFoundException) { b = Tr("Tego folderu już nie ma"); } catch (IOException) { b = Tr("Dysk niedostępny"); }
                Dispatcher.BeginInvoke(new Action(() => { n.Tresc = l ?? new List<Rzecz>(); n.Blad = b; if (w == n) Rysuj(null, true); }));
            }) { IsBackground = true, Name = "Velivo-folder" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        internal List<Rzecz> Lista()
        {
            if (w.T == Typ.Folder) { if (w.Tresc == null) return new List<Rzecz>(); var f = w.Tresc.OrderByDescending(r => r.Folder); return (U.Sort == 0 ? f.ThenByDescending(r => r.Ostatnio) : U.Sort == 1 ? f.ThenByDescending(r => r.Dodano) : f.ThenBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase)).ToList(); }
            if (w.T != Typ.Miejsce) return new List<Rzecz>();
            var l = Wszystko.Where(r => w.Id == "programy" ? r.Program : U.Miejsce(r) == w.Id);
            return (U.Sort == 0 ? l.OrderByDescending(r => r.Ile).ThenByDescending(r => r.Ostatnio) : U.Sort == 1 ? l.OrderByDescending(r => r.Ostatnio) : l.OrderBy(r => Krotka(r.Nazwa), StringComparer.CurrentCultureIgnoreCase)).ToList();
        }
        string NazwaSort() => Tr(w.T == Typ.Folder ? new[] { "Najnowsze", "Ostatnio dodane", "Nazwa A–Z" }[U.Sort % 3] : new[] { "Najczęściej używane", "Ostatnio używane", "Nazwa A–Z" }[U.Sort % 3]);
        static string Krotka(string n) => n.StartsWith("Velivo ", StringComparison.Ordinal) ? n.Substring(7) : n;

        double Najwieksze(int n) { double m = Math.Min(pole.ActualWidth, pole.ActualHeight); return Math.Max(84, Math.Min(210, m * (n <= 9 ? 0.225 : 0.185))) * new[] { 0.84, 1, 1.16 }[Math.Max(0, Math.Min(2, U.Wielkosc))]; }

        void Rysuj(Point? skad, bool rozwin)
        {
            double W = pole.ActualWidth, H = pole.ActualHeight; if (W < 200 || H < 200) return; if (ciagniete != null) Porzuc();
            var stare = new Dictionary<string, Point>(gdzie); gdzie.Clear(); pole.Children.Clear(); godzina = null; var c = new Point(W / 2, H / 2); var start = skad ?? c;
            var kola = new List<Kolo>(); double d0; int ile = 0, wszystkich = 0; Tarcza t;
            Kolo Dodaj(string kl, double d, Brush tlo) { var k = new Kolo(d, tlo, Kolo.Linia) { Klucz = kl }; kola.Add(k); return k; }

            if (w.T == Typ.Srodek)
            {
                var m = U.Kregi(Wszystko); t = Tarcza.Zewnetrzna(W, H, m.Count, Najwieksze(m.Count), Math.Min(W, H) * 0.56); d0 = 2 * t.R; Tlo(t, c, t.Srednica);
                for (int i = 0; i < m.Count; i++) { var k = Dodaj("m:" + m[i], d0, Kolo.TloMiejsce); k.Miejsce = m[i]; if (!rysunki.TryGetValue(m[i], out var r)) rysunki[m[i]] = r = Kolo.Rysunek(m[i]); k.Tresc(r, U.Nazwa(m[i]), d0 * 0.56, Math.Max(13, d0 * 0.115), d0 * 0.88, 1); k.Postaw(pole, t.Punkty[i]); string id = m[i]; Podlacz(k, () => OtworzMiejsce(id, k.Srodek)); }
                var s = U.Srodkowe(Wszystko).ToList(); double q = t.Srednica * 0.355; int na = Math.Max(4, Math.Min(12, (int)(2 * Math.PI * q / Math.Max(86, t.Srednica * 0.185)))); wszystkich = s.Count; if (obrotSrodka >= s.Count) obrotSrodka = 0; var wid = Okienko(s, na, obrotSrodka); ile = wid.Count;
                double ds = Math.Min(Math.Max(t.Srednica * 0.2, 80), wid.Count > 1 ? 2 * q * Math.Sin(Math.PI / Math.Max(4, wid.Count)) - 4 : 200), io = ds * 0.52;
                for (int i = 0; i < wid.Count; i++) { double a = 2 * Math.PI * i / wid.Count - Math.PI / 2; var r = wid[i]; var k = Dodaj("s:" + r.Id, ds, Kolo.Pusty); k.R = r; k.Srodkowe = true; k.Tresc(r.Ikona, Krotka(r.Nazwa), io, Math.Max(12, ds * 0.125), ds * 0.98, 2); k.Postaw(pole, new Point(c.X + q * Math.Cos(a), c.Y + q * Math.Sin(a))); Podlacz(k, () => Otworz(r, k.Srodek)); }
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; godzina = Kolo.T(Godzina(), t.Srednica * 0.115); sp.Children.Add(godzina); sp.Children.Add(Kolo.T(czyta ? Tr("Czytam, co masz na komputerze…") : wszystkich == 0 ? Tr("Przeciągnij tu, co chcesz mieć pod ręką") : ile < wszystkich ? ile + Tr(" z ") + wszystkich + Tr(", obróć kółkiem") : Tr("Twój pulpit"), Math.Max(12, t.Srednica * 0.034), FontWeights.Normal, Kolo.Szary)); sp.Width = t.Srednica * 0.4; tarczaSrodka.Child = sp;
            }
            else
            {
                var p = Punkty(); int na = Tarcza.Ile(W, H, Najwieksze(p.Count)); if (w.Obrot >= p.Count) w.Obrot = 0; var wid = Okienko(p, na, w.Obrot); ile = wid.Count; wszystkich = p.Count;
                t = Tarcza.Zewnetrzna(W, H, wid.Count, Najwieksze(wid.Count), Math.Min(W, H) * 0.42); d0 = 2 * t.R; t.Srednica = Math.Min(t.Srednica, Math.Min(W, H) * 0.52); Tlo(t, c, t.Srednica);
                for (int i = 0; i < wid.Count; i++) { var x = wid[i]; var k = Dodaj((x.R != null ? "r:" + x.R.Id : "x:" + x.T), d0, x.R != null ? Kolo.TloProgram : Kolo.TloMiejsce); k.R = x.R; if (x.R != null) k.Tresc(x.R.Ikona, Krotka(x.R.Nazwa), d0 * 0.42, Math.Max(12.5, d0 * 0.105), d0 * 0.8); else k.Sam(x.T, Math.Max(13, d0 * 0.12)); k.Postaw(pole, t.Punkty[i]); Podlacz(k, () => x.A(k.Srodek)); }
                Srodkowy(t.Srednica, ile, wszystkich);
            }
            srSrodka = t.Srednica;
            for (int i = 0; i < kola.Count; i++)
            {
                var k = kola[i]; gdzie[k.Klucz] = k.Srodek; if (k.R != null || k.Miejsce != null) Obwod(k); if (k.R != null) ChceIkone(k.R);
                bool znane = stare.TryGetValue(k.Klucz, out var z); if (!Anim) continue; if (znane) { if ((z - k.Srodek).Length > 1) k.Wplyn(z, true, 0); } else if (rozwin || skad != null) k.Wplyn(start, false, i * 14);
            }
            Dopowiedz(); if (szukaj.Text != "") Przygas();
        }
        static List<T> Okienko<T>(List<T> l, int n, int od) => l.Count <= n ? l : Enumerable.Range(0, n).Select(i => l[(od + i) % l.Count]).ToList();

        void Tlo(Tarcza t, Point c, double d)
        {
            void E(double rx, double ry, Brush o, double g, Brush f = null) { var e = new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = o, StrokeThickness = g, Fill = f, IsHitTestVisible = false }; Canvas.SetLeft(e, c.X - rx); Canvas.SetTop(e, c.Y - ry); pole.Children.Add(e); }
            E(t.Rx, t.Ry, Kolo.B(0x38FFFFFF), 2); E(t.Rx * 0.82, t.Ry * 0.86, Kolo.B(0x14FFFFFF), 1.5); E(d / 2 + 11, d / 2 + 11, null, 0, Kolo.B(0x0FFFFFFF));
            tarczaSrodka = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Background = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.25), Center = new Point(0.35, 0.25), RadiusX = 0.95, RadiusY = 0.95, GradientStops = { new GradientStop(Color.FromRgb(0x4A, 0x3F, 0x8A), 0), new GradientStop(Color.FromRgb(0x1B, 0x1C, 0x3A), 0.8) } } };
            tarczaSrodka.MouseRightButtonUp += (s, e) => { if (!e.Handled) { e.Handled = true; Przejdz(e.GetPosition(Ekran)); } }; Canvas.SetLeft(tarczaSrodka, c.X - d / 2); Canvas.SetTop(tarczaSrodka, c.Y - d / 2); pole.Children.Add(tarczaSrodka);
        }
        void Srodkowy(double d, int ile, int z)
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = d * 0.76 }; var ty = Kolo.T(w.Tytul, Math.Max(18, d * 0.09)); ty.MaxHeight = d * 0.24; ty.MaxWidth = d * 0.76; ty.TextTrimming = TextTrimming.CharacterEllipsis; sp.Children.Add(ty);
            void P(string t, Action a, bool m) { var b = Przycisk(t, Math.Max(13, Math.Min(17, d * 0.04)), a, m); b.HorizontalAlignment = HorizontalAlignment.Center; b.MaxWidth = d * 0.76; b.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(b); }
            string op = w.Blad ?? (w.T == Typ.Folder && w.Tresc == null ? Tr("Czytam…") : ile < z ? ile + Tr(" z ") + z + Tr(", obróć kółkiem") : z == 0 ? w.T == Typ.Folder ? Tr("Ten folder jest pusty") : Tr("Pusto. Przeciągnij coś na ten krąg z pulpitu") : null);
            if ((w.T == Typ.Miejsce || w.T == Typ.Folder) && z > 1) P(NazwaSort(), () => { U.Sort = (U.Sort + 1) % 3; w.Obrot = 0; Zapisz(); Rysuj(null, false); }, false);
            if (op != null) { var o = Kolo.T(op, Math.Max(12.5, Math.Min(16, d * 0.036)), FontWeights.Normal, Kolo.Szary); o.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(o); }
            if (droga.Count > 1) P(Tr("Wstecz"), Wstecz, false); P(Tr("Pulpit"), DoSrodka, true); tarczaSrodka.Child = sp;
        }
        void Dopowiedz() => stan.Text = czyta ? Tr("Czytam programy i pulpit…") : w.T == Typ.Srodek ? Tr("Prawy przycisk pokazuje, co można zrobić. Koła przeciągasz tam, gdzie chcesz") : w.T == Typ.Miejsce || w.T == Typ.Folder ? Tr("Przeciągnij coś na środek, żeby mieć to na pulpicie") : "";

        // ---------- treść kręgów ----------
        sealed class Punkt { internal Rzecz R; internal string T; internal Action<Point> A; }
        List<Punkt> Punkty()
        {
            if (w.T == Typ.Dostosuj) return new List<Punkt>
            {
                new Punkt { T = Tr("Koła: ") + Tr(new[] { "małe", "średnie", "duże" }[Math.Max(0, Math.Min(2, U.Wielkosc))]), A = p => { U.Wielkosc = (U.Wielkosc + 1) % 3; Zapisz(); Rysuj(null, false); } },
                new Punkt { T = Tr("Animacje: ") + Tr(U.BezAnimacji ? "wyłączone" : "włączone"), A = p => { U.BezAnimacji = !U.BezAnimacji; Zapisz(); Rysuj(null, false); } },
                new Punkt { T = Tr("Nowy krąg"), A = p => NowyKrag() },
                new Punkt { T = Tr("Ukryte kręgi: ") + U.Ukryte.Count, A = p => { if (U.Ukryte.Count == 0) { Powiedz(Tr("Żaden krąg nie jest ukryty.")); return; } Krag(Srodek(), Tr("Pokaż znów"), U.Ukryte.Select(k => (U.Nazwa(k), (Action)(() => { U.Ukryte.Remove(k); Zapisz(); Rysuj(null, false); }))).ToList()); } },
                new Punkt { T = Tr("Układ od nowa"), A = p => Pytanie(Tr("Ułożyć wszystko od nowa? Zniknie tylko Twoje układanie w kręgach, pliki zostają."), Tr("Ułóż od nowa"), () => { U.Miejsca.Clear(); U.Przypiete.Clear(); U.Zdjete.Clear(); U.Nazwy.Clear(); U.Kolejnosc.Clear(); U.Ukryte.Clear(); Zapisz(); DoSrodka(); }) },
                new Punkt { T = Tr("Ustawienia Windows"), A = p => Ustawienia(p) }
            };
            if (w.T == Typ.Ustawienia) return new[] { ("Ekran", "display"), ("Dźwięk", "sound"), ("Sieć", "network"), ("Bluetooth", "bluetooth"), ("Drukarki", "printers"), ("Aplikacje", "appsfeatures"), ("Konta", "yourinfo"), ("Zasilanie", "powersleep"), ("Aktualizacje", "windowsupdate"), ("Wszystkie", "") }.Select(x => new Punkt { T = Tr(x.Item1), A = p => Puszczaj("ms-settings:" + x.Item2, Tr(x.Item1), false) }).ToList();
            return Lista().Select(r => new Punkt { R = r, A = p => Otworz(r, p) }).ToList();
        }
        void Ustawienia(Point p) => Wejdz(new Widok { T = Typ.Ustawienia, Tytul = Tr("Ustawienia Windows") }, p);

        // ---------- otwieranie ----------
        internal void Otworz(Rzecz r, Point p)
        {
            if (r.Id == "sys:komputer") { Wejdz(new Widok { T = Typ.Folder, Tytul = r.Nazwa, Tresc = Czytnik.Dyski() }, p); return; }
            if (r.Id == "sys:ustawienia") { Ustawienia(p); return; }
            if (r.Id == "sys:wylacz") { Wylaczanie(); return; }
            if (r.Folder && r.Id != "sys:kosz") { Wejdz(new Widok { T = Typ.Folder, Tytul = r.Nazwa.Split('\n')[0], Sciezka = r.Cel != "" ? r.Cel : r.Otworz }, p); return; }
            if (Dziala(r) && !r.Argumenty()) { Win.Pokaz(dziala[r.Cel][0]); return; }   // już działa - przejście do niego
            Puszczaj(r.Otworz, r.Nazwa, false);
        }
        void Puszczaj(string co, string nazwa, bool admin, string arg = null) { Powiedz(Tr("Otwieram: ") + nazwa); Win.Uruchom(co, admin, p => Dispatcher.BeginInvoke(new Action(() => { if (p == "") dymek.Visibility = Visibility.Collapsed; else if (p != null) Powiedz(Tr("Nie otwarto: ") + nazwa + ". " + p); })), arg); }
        void Wylaczanie() => Krag(Srodek(), Tr("Wyłączanie"), new List<(string, Action)> { (Tr("Uśpij"), () => Pytanie(Tr("Uśpić komputer?"), Tr("Uśpij"), Win.Uspij)), (Tr("Uruchom ponownie"), () => Zasilanie(Tr("Uruchomić komputer ponownie?"), Tr("Uruchom ponownie"), "shutdown.exe", "/r /t 0")), (Tr("Wyłącz"), () => Zasilanie(Tr("Wyłączyć komputer?"), Tr("Wyłącz"), "shutdown.exe", "/s /t 0")), (Tr("Wyloguj"), () => Zasilanie(Tr("Wylogować?"), Tr("Wyloguj"), "shutdown.exe", "/l")) });
        void Zasilanie(string pyt, string tak, string co, string arg) => Pytanie(pyt, tak, () => Puszczaj(co, tak, false, arg));

        // ---------- menu prawego przycisku ----------
        internal void Menu(Kolo k, Point p)
        {
            var l = new List<(string, Action)>(); var r = k.R;
            if (r != null)
            {
                l.Add((Tr(Dziala(r) ? "Przejdź" : "Otwórz"), () => Otworz(r, k.Srodek)));
                if (r.Program && Dziala(r)) l.Add((Tr("Nowe okno"), () => Puszczaj(r.Otworz, r.Nazwa, false)));
                bool zFolderu = w.T == Typ.Folder && !Wszystko.Any(x => x.Id == r.Id);
                if (!zFolderu) l.Add(U.Srodek(r) ? (Tr("Zdejmij z pulpitu"), (Action)(() => { U.Zdejmij(r); Zapisz(); Rysuj(null, false); })) : (Tr("Na pulpit"), () => NaPulpit(r)));
                if (!zFolderu && !r.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr("Zmień krąg"), () => ZmienKrag(r)));
                if (r.Program && !r.Otworz.StartsWith("ms-", StringComparison.Ordinal)) l.Add((Tr("Jako administrator"), () => Puszczaj(r.Cel != "" && !r.Cel.Contains("://") ? r.Cel : r.Otworz, r.Nazwa, true, r.Arg)));
                var plik = r.Program && r.Cel.Length > 2 && r.Cel[1] == ':' ? r.Cel : r.Otworz; if (plik.Length > 3 && (plik[1] == ':' || plik.StartsWith(@"\\", StringComparison.Ordinal))) l.Add((Tr("Gdzie leży"), () => { string f = null; try { f = Path.GetDirectoryName(plik); } catch (ArgumentException) { } if (f != null) Wejdz(new Widok { T = Typ.Folder, Tytul = Path.GetFileName(f) == "" ? f : Path.GetFileName(f), Sciezka = f }, null); }));
                if (Dziala(r)) l.Add((Tr("Zamknij"), () => { Win.Zamknij(dziala[r.Cel]); Powiedz(Tr("Zamykam: ") + r.Nazwa); }));
                if (!r.Program && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && r.Otworz.Length > 3) l.Add((Tr("Do kosza"), () => Pytanie(Tr("Przenieść do kosza: ") + r.Nazwa + "?", Tr("Do kosza"), () => { var b = Win.DoKosza(r.Otworz); Powiedz(b ?? Tr("W koszu: ") + r.Nazwa); if (b == null) { if (w.T == Typ.Folder) w.Tresc?.Remove(r); Wszystko.Remove(r); Rysuj(null, false); } })));
                Krag(p, Krotka(r.Nazwa).Split('\n')[0], l); return;
            }
            string m = k.Miejsce; if (m == null) return;
            l.Add((Tr("Otwórz"), () => OtworzMiejsce(m, k.Srodek))); l.Add((Tr("Zmień nazwę"), () => Wpisz(Tr("Nazwa kręgu"), U.Nazwa(m), n => { U.Nazwy[m] = n; Zapisz(); Rysuj(null, false); })));
            if (m.StartsWith("w:", StringComparison.Ordinal)) l.Add((Tr("Usuń krąg"), () => Pytanie(Tr("Usunąć krąg ") + U.Nazwa(m) + Tr("? Programy i pliki zostają, wrócą na swoje miejsca."), Tr("Usuń krąg"), () => { U.UsunKrag(m); Zapisz(); Rysuj(null, false); })));
            else if (m != "programy" && m != "komputer") l.Add((Tr("Ukryj"), () => { U.Ukryte.Add(m); Zapisz(); Rysuj(null, false); Powiedz(Tr("Ukryty krąg wróci z menu Dostosuj.")); }));
            l.Add((Tr("Nowy krąg"), NowyKrag)); Krag(p, U.Nazwa(m), l);
        }
        void Przejdz(Point p) { var l = U.Kregi(Wszystko).Where(m => w.T != Typ.Miejsce || m != w.Id).Select(m => (U.Nazwa(m), (Action)(() => OtworzMiejsce(m)))).ToList(); if (w.T != Typ.Srodek) l.Insert(0, (Tr("Pulpit"), DoSrodka)); Krag(p, Tr("Dokąd?"), l); }
        void ZmienKrag(Rzecz r) { var l = U.Kregi(Wszystko).Where(m => m != "programy" && m != U.Miejsce(r)).Select(m => (U.Nazwa(m), (Action)(() => Przenies(r, m)))).ToList(); l.Add((Tr("Nowy krąg"), () => Wpisz(Tr("Nazwa kręgu"), "", n => Przenies(r, U.Nowy(n))))); Krag(Srodek(), Tr("Gdzie ma mieszkać?"), l); }
        internal void Przenies(Rzecz r, string m) { U.Miejsca[r.Id] = m; Zapisz(); Rysuj(null, false); Powiedz(Krotka(r.Nazwa) + Tr(" jest teraz w kręgu ") + U.Nazwa(m)); }
        internal void NaPulpit(Rzecz r) { if (U.Srodek(r)) { Powiedz(Krotka(r.Nazwa) + Tr(" już jest na pulpicie")); return; } if (!Wszystko.Any(x => x.Id == r.Id)) { Powiedz(Tr("To leży w folderze. Na pulpit połóż cały folder z pulpitu Windows albo program.")); return; } U.Poloz(r); Zapisz(); if (w.T == Typ.Srodek) Rysuj(null, false); Powiedz(Krotka(r.Nazwa) + Tr(" jest teraz na Twoim pulpicie")); }
        void NowyKrag() => Wpisz(Tr("Nazwa kręgu"), "", n => { U.Nowy(n); Zapisz(); DoSrodka(); Powiedz(Tr("Nowy krąg czeka. Przeciągnij na niego programy z pulpitu.")); });
        void Zapisz() { if (!U.Zapisz()) Powiedz(Tr("Nie zapisano układu – sprawdź miejsce na dysku.")); }
        FrameworkElement Ekran => (FrameworkElement)nakladka.Parent;   // sama nakładka, dopóki ukryta, nie ma wymiarów
        Point Srodek() => new Point(Ekran.ActualWidth / 2, Ekran.ActualHeight / 2);

        // ---------- nakładka: menu, pytania, wpisywanie ----------
        void Nakladka() { if (nakladka.Visibility != Visibility.Visible) przedNakladka = Keyboard.FocusedElement; nakladka.Children.Clear(); nakladka.Visibility = Visibility.Visible; if (Anim) nakladka.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))); }
        void ZamknijNakladke() { if (nakladka.Visibility != Visibility.Visible) return; nakladka.Visibility = Visibility.Collapsed; nakladka.Children.Clear(); przedNakladka?.Focus(); przedNakladka = null; }
        void Krag(Point p, string tytul, List<(string t, Action a)> l)
        {
            Nakladka(); double W = Ekran.ActualWidth, H = Ekran.ActualHeight, d = Math.Max(92, Math.Min(124, Math.Min(W, H) * 0.125)), r = Math.Max(d * 1.12, l.Count * (d + 12) / (2 * Math.PI)); double z = Math.Min(1, (Math.Min(W, H) / 2 - 8) / (r + d / 2)); d *= z; r *= z; double o = r + d / 2 + 8;
            p = new Point(Math.Max(o, Math.Min(W - o, p.X)), Math.Max(o, Math.Min(H - o, p.Y))); double s = Math.Max(60, 2 * (r - d / 2) - 14); Dysk(p, s, tytul, Math.Max(12, Math.Min(20, s * 0.13)));
            for (int i = 0; i < l.Count; i++) { double a = 2 * Math.PI * i / l.Count - Math.PI / 2; var x = l[i]; var k = new Kolo(d, Kolo.TloMenu, Kolo.Linia).Sam(x.t, Math.Max(12, d * 0.135)); k.Click += (q, e) => { ZamknijNakladke(); x.a(); }; k.Postaw(nakladka, new Point(p.X + r * Math.Cos(a), p.Y + r * Math.Sin(a))); if (Anim) k.Wplyn(p, false, i * 12); if (i == 0) k.Focus(); }
        }
        Border Dysk(Point p, double s, string t, double pismo) { var n = Kolo.T(t, pismo); n.VerticalAlignment = VerticalAlignment.Center; n.MaxWidth = s * 0.8; n.MaxHeight = s * 0.8; n.TextTrimming = TextTrimming.CharacterEllipsis; var b = new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s / 2), Background = Kolo.B(0xF01B1C3A), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = n }; Canvas.SetLeft(b, p.X - s / 2); Canvas.SetTop(b, p.Y - s / 2); nakladka.Children.Add(b); return b; }
        void Pytanie(string t, string tak, Action a)
        {
            Nakladka(); var c = Srodek(); double s = Math.Min(400, Math.Min(Ekran.ActualWidth, Ekran.ActualHeight) * 0.6), d = s * 0.36; Dysk(c, s, t, Math.Max(15, s * 0.055)); double dx = Math.Min(s / 2 + d * 0.28, Ekran.ActualWidth / 2 - d / 2 - 6);
            var n = new Kolo(d, Kolo.TloMenu, Kolo.Linia).Sam(Tr("Nie"), d * 0.13); var y = new Kolo(d, Kolo.Mieta, Kolo.Mieta).Sam(tak, d * 0.13); ((TextBlock)y.Content).Foreground = Kolo.Ciemny; n.Click += (q, e) => ZamknijNakladke(); y.Click += (q, e) => { ZamknijNakladke(); a(); };
            n.Postaw(nakladka, new Point(c.X - dx, c.Y + s * 0.38)); y.Postaw(nakladka, new Point(c.X + dx, c.Y + s * 0.38)); if (Anim) { n.Wplyn(c, false, 0); y.Wplyn(c, false, 40); } n.Focus();
        }
        void Wpisz(string t, string bylo, Action<string> a)
        {
            Nakladka(); var c = Srodek(); double s = Math.Min(400, Math.Min(Ekran.ActualWidth, Ekran.ActualHeight) * 0.6); var d = Dysk(c, s, t, s * 0.06); var n = (TextBlock)d.Child; d.Child = null; n.VerticalAlignment = VerticalAlignment.Top; var x = new TextBox { Text = bylo, MaxLength = 24, FontSize = 21, FontFamily = Kolo.Czcionka, TextAlignment = TextAlignment.Center, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(x, t);
            void Ok() { var v = x.Text.Trim(); if (v == "") { Powiedz(Tr("Wpisz nazwę.")); return; } ZamknijNakladke(); a(v); }
            x.PreviewKeyDown += (q, e) => { if (e.Key == Key.Enter) { e.Handled = true; Ok(); } }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = s * 0.72 }; sp.Children.Add(n); sp.Children.Add(new Border { Height = 50, CornerRadius = new CornerRadius(25), Background = Kolo.B(0xFF0C0E1A), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 12, 0, 12), Padding = new Thickness(14, 0, 14, 0), Child = x }); var b = Przycisk(Tr("Gotowe"), 16, Ok, true); b.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(b); d.Child = sp; x.Focus(); x.SelectAll();
        }
        internal void Powiedz(string t) { dymekT.Text = t; dymek.Visibility = Visibility.Visible; dymekZ.Stop(); dymekZ.Start(); }

        // ---------- szukanie: niepasujące przygasa ----------
        void Przygas() { var q = szukaj.Text.Trim(); foreach (var k in pole.Children.OfType<Kolo>()) k.Przygas(q != "" && !(k.R != null ? Ma(k.R.Nazwa, q) : k.Miejsce != null ? Ma(U.Nazwa(k.Miejsce), q) || Wszystko.Any(r => U.Miejsce(r) == k.Miejsce && Ma(r.Nazwa, q)) : true)); }
        static bool Ma(string t, string q) => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(t, q, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        internal void Szukaj()
        {
            Przygas(); wyniki.Children.Clear(); var q = szukaj.Text.Trim(); if (q == "") { wynikiR.Visibility = Visibility.Collapsed; return; }
            void D(string t, string o, Action a)
            {
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var n = Kolo.T(t, 16); n.HorizontalAlignment = HorizontalAlignment.Left; n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; g.Children.Add(n); var m = Kolo.T(o, 14, FontWeights.Normal, Kolo.Szary); m.Margin = new Thickness(12, 0, 0, 0); m.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(m, 1); g.Children.Add(m);
                var b = Przycisk("", 16, () => { szukaj.Text = ""; a(); }, false); b.Content = g; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Height = 46; b.BorderBrush = Brushes.Transparent; b.Background = Kolo.B(0x18FFFFFF); b.Margin = new Thickness(0, wyniki.Children.Count == 0 ? 0 : 4, 0, 0); wyniki.Children.Add(b);
            }
            foreach (var m in U.Kregi(Wszystko).Where(m => Ma(U.Nazwa(m), q)).Take(2)) D(U.Nazwa(m), Tr("krąg"), () => OtworzMiejsce(m));
            var z = w.T == Typ.Folder && w.Tresc != null ? w.Tresc.Concat(Wszystko) : Wszystko;
            foreach (var r in z.Where(r => Ma(r.Nazwa, q)).OrderByDescending(r => Krotka(r.Nazwa).StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(r => r.Ile).Take(6 - wyniki.Children.Count)) D(r.Nazwa.Split('\n')[0], r.Program ? U.Miejsce(r) == "" ? Tr("Programy") : U.Nazwa(U.Miejsce(r)) : Tr(r.Folder ? "folder" : "plik"), () => Otworz(r, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)));
            if (wyniki.Children.Count == 0) D(Tr("Szukaj w internecie: ") + q, "", () => Puszczaj("https://www.google.com/search?q=" + Uri.EscapeDataString(q), q, false));
            wynikiR.Visibility = Visibility.Visible;
        }

        // ---------- mysz i klawisze ----------
        void Obroc(int k, Point p)
        {
            if (ciagniete != null) return;
            if (w.T == Typ.Srodek) { int n = U.Srodkowe(Wszystko).Count(); if ((p - new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)).Length > srSrodka / 2 || pole.Children.OfType<Kolo>().Count(x => x.Srodkowe) >= n) return; obrotSrodka = ((obrotSrodka + k * 2) % n + n) % n; Rysuj(null, true); return; }
            int l = Punkty().Count; if (pole.Children.OfType<Kolo>().Count() >= l) return; w.Obrot = ((w.Obrot + k * 2) % l + l) % l; Rysuj(null, true);
        }
        Kolo ciagniete; Point chwyt; bool ruch;
        void Podlacz(Kolo k, Action klik)
        {
            k.Click += (s, e) => klik(); k.MouseRightButtonUp += (s, e) => { e.Handled = true; if (k.R != null || k.Miejsce != null) Menu(k, e.GetPosition(Ekran)); };
            k.PreviewMouseLeftButtonDown += (s, e) => { if (k.R == null && k.Miejsce == null) return; ciagniete = k; chwyt = e.GetPosition(pole); ruch = false; };
        }
        void Ciagnij(MouseEventArgs e)
        {
            if (ciagniete == null) return; if (e.LeftButton != MouseButtonState.Pressed) { Porzuc(); return; }
            var d = e.GetPosition(pole) - chwyt; if (!ruch) { if (d.Length < 9) return; ruch = true; var k = ciagniete; pole.CaptureMouse(); ciagniete = k; ruch = true; Panel.SetZIndex(k, 50); k.IsHitTestVisible = false; }
            ciagniete.Przesun(d.X, d.Y); var c = Cel(e.GetPosition(pole)); foreach (var k in pole.Children.OfType<Kolo>()) if (k.Miejsce != null && k != ciagniete) k.Background = c == k.Miejsce ? Kolo.B(0xFF3D7F86) : Kolo.TloMiejsce; tarczaSrodka.BorderBrush = c == "" ? Kolo.Mieta : Kolo.Linia; tarczaSrodka.BorderThickness = new Thickness(c == "" ? 4 : 1); e.Handled = true;
        }
        // "" = środek, nazwa kręgu, null = poza wszystkim
        string Cel(Point p) { foreach (var k in pole.Children.OfType<Kolo>()) if (k.Miejsce != null && k != ciagniete && (p - k.Srodek).Length <= k.D / 2 + 8) return k.Miejsce; return (p - new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)).Length <= srSrodka / 2 ? "" : null; }
        void Pusc(MouseButtonEventArgs e)
        {
            if (ciagniete == null) return; if (!ruch) { ciagniete = null; return; }
            e.Handled = true; var k = ciagniete; var cel = Cel(e.GetPosition(pole)); gdzie[k.Klucz] = e.GetPosition(pole); ciagniete = null; ruch = false; pole.ReleaseMouseCapture(); Upusc(k, cel);
        }
        internal void Upusc(Kolo k, string cel)
        {
            if (k.Miejsce != null) { if (!string.IsNullOrEmpty(cel)) { U.Przestaw(Wszystko, k.Miejsce, cel); Zapisz(); } }
            else if (w.T != Typ.Srodek) { if (cel == "") NaPulpit(k.R); }
            else if (cel == "programy") Powiedz(Tr("W Programach i tak są wszystkie. Wybierz inny krąg."));
            else if (!string.IsNullOrEmpty(cel)) { if (k.R.Id.StartsWith("sys:", StringComparison.Ordinal)) Powiedz(Tr("To zostaje w kręgu Komputer.")); else { U.Zdejmij(k.R); Przenies(k.R, cel); return; } }
            else if (cel == null) { U.Zdejmij(k.R); Zapisz(); Powiedz(Krotka(k.R.Nazwa) + Tr(" zdjęte ze środka. Na dysku nic się nie zmieniło")); }
            Rysuj(null, false);
        }
        void Porzuc() { var k = ciagniete; ciagniete = null; if (!ruch) return; ruch = false; if (pole.IsMouseCaptured) pole.ReleaseMouseCapture(); k.Przesun(0, 0); k.IsHitTestVisible = true; Panel.SetZIndex(k, 0); }

        void Klawisz(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; if (nakladka.Visibility == Visibility.Visible) ZamknijNakladke(); else if (szukaj.Text != "") szukaj.Text = ""; else if (w.T != Typ.Srodek) Wstecz(); return; }
            if (nakladka.Visibility == Visibility.Visible || szukaj.IsKeyboardFocused) return;
            if (e.Key == Key.PageDown || e.Key == Key.PageUp) { e.Handled = true; Obroc(e.Key == Key.PageDown ? 2 : -2, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)); }
            else if (e.Key == Key.Back && w.T != Typ.Srodek) { e.Handled = true; Wstecz(); }
            else if (e.Key == Key.Apps && Keyboard.FocusedElement is Kolo k) { e.Handled = true; Menu(k, k.TranslatePoint(new Point(k.D / 2, k.D / 2), Ekran)); }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            using (var jeden = new Mutex(true, "Velivo.Pulpit", out bool pierwszy)) using (var pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, "Velivo.Pulpit.Pokaz"))
            {
                if (!pierwszy) { pokaz.Set(); return; }
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Dziennik.Blad(e.ExceptionObject as Exception ?? new Exception("?"), "awaria");
                var a = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; var o = new Okno(new Czytnik(), Uklad.Wczytaj());
                a.DispatcherUnhandledException += (s, e) => { Dziennik.Blad(e.Exception, "okno"); e.Handled = true; o.Powiedz(Tr("Coś się nie udało: ") + e.Exception.Message); };
                var czek = ThreadPool.RegisterWaitForSingleObject(pokaz, (s, e) => o.Dispatcher.BeginInvoke(new Action(() => o.Activate())), null, -1, false);
                a.Run(o); czek.Unregister(null);
            }
        }
    }
}
