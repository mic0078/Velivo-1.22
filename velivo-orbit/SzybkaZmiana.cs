using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ⚡ szybkie przyciski (właściciel 2026-12-25: „zrobić z tych przycisków jeden, ale rozwijany” i własne): jedna kula na środku u góry, po najechaniu rozwija rząd pod sobą. Kosmos zostaje widoczny, więc skutek widać od razu.
    // Na start: poprzedni dźwięk, muzyka, następny dźwięk, animacje, następne tło. Dodać można gotowe czynności, każde ustawienie Orbita, program, plik i folder; wszystko da się przestawić i usunąć
    sealed partial class Okno
    {
        const string Pauza = "M7,5 H10 V19 H7 Z M14,5 H17 V19 H14 Z", Graj = "M7,5 L18,12 L7,19 Z", Poprz = "M17,5 L9,12 L17,19 Z M6,5 H8 V19 H6 Z", Nast = "M7,5 L15,12 L7,19 Z M16,5 H18 V19 H16 Z";

        static int Kolejny(int teraz, int ile, int o) => ((teraz + o) % ile + ile) % ile;
        // muzyka: nasze, a na końcu własne pliki; z wyłączonej strzałka włącza pierwszy albo ostatni
        int DzwiekObok(int o) { var l = Podklad.Nasze.Concat(Podklad.Moje.Select(Podklad.Numer)).ToList(); int i = l.IndexOf(U.Podklad == Podklad.Wlasny ? Podklad.Numer(U.PodkladPlik) : U.Podklad); return l[Kolejny(i < 0 && o < 0 ? 0 : i, l.Count, o)]; }
        (int nr, string plik) TloObok() { var m = MojeTla(); var l = TloKosmosu.Kolej.Where(i => i != TloKosmosu.Wlasne).Select(i => (i, "")).Concat(m.Select(p => (TloKosmosu.Wlasne, p))).ToList(); return l[Kolejny(l.FindIndex(x => x.Item1 == U.Tlo && (x.Item2 == "" || WlasnePliki.TenSam(x.Item2, U.TloPlik))), l.Count, 1)]; }
        static string NazwaDzwieku(int i, string plik) => Podklad.Moj(i) ? NazwaPliku(i == Podklad.Wlasny ? plik : Podklad.Sciezka(i) ?? "") : Tr(Podklad.Nazwy[i]);

        // dwa osobne zatrzymania (właściciel 2026-12-24); wybrany dźwięk i efekty zostają zapamiętane
        void ZatrzymajMuzyke(bool stoj) { U.PodkladStoi = U.TonStoi = stoj; if (U.Podklad == Podklad.Bez) U.Podklad = Podklad.NaStart; Zapisz(); WlaczPodklad(); Rysuj(null, false); Powiedz(stoj ? Tr("Muzyka zatrzymana") : Tr("Muzyka w tle: ") + NazwaDzwieku(U.Podklad, U.PodkladPlik)); }
        // meldunki o ruchu u góry, jak przy plikach (właściciel 2026-12-27); na słabszym komputerze od razu uczciwie, że może być ciężko
        void RuchWlaczony()
        {
            if (!SystemParameters.ClientAreaAnimation) { MeldujZmiane(Meldunki.Blad, Tr("Ruch jest wyłączony w Windows"), Tr("Włączysz go w Ułatwieniach dostępu"), Tr("Otwórz"), () => Strona("easeofaccess-visualeffects")); return; }
            ThreadPool.QueueUserWorkItem(_ => { bool slaby = false; try { slaby = Komputer.Rozpoznaj().Moc == Komputer.Slaby; } catch (Exception ex) { Dziennik.Blad(ex, "komputer"); } Dispatcher.BeginInvoke(new Action(() => { if (RuchuNieMa) return; if (slaby) MeldujZmiane(Meldunki.Nowe, Tr("Ruch włączony"), Tr("Komputer może mieć z tym problem"), Tr("Wyłącz"), () => { if (!RuchuNieMa) WszystkieAnimacje(false); }); else MeldujZmiane(Meldunki.Gotowe, Tr("Ruch włączony"), Tr("Kosmos znowu żyje")); })); });
        }
        // najpierw lżejsza rada: mniej klatek filmu; dopiero gdy to nie pomoże, wyłączenie ruchu. Najwyżej dwa razy na uruchomienie i nie częściej niż co dwie minuty
        int ciezkoIle; DateTime ciezkoPo;
        void CiezkiRuch(string tytul)
        {
            if (RuchuNieMa || ciezkoIle >= 2 || DateTime.Now < ciezkoPo) return; ciezkoIle++; ciezkoPo = DateTime.Now.AddMinutes(2);
            if (naZywo.Count > 0 && U.Filmy == 0) Melduj(Meldunki.Nowe, tytul, Tr("Może pomóc mniej klatek filmu"), Tr("15 klatek"), () => { UstawFilmy(1); Melduj(Meldunki.Gotowe, Tr("Filmy w kulach: ") + Tr(JakieFilmy[1]), Tr("Zmienisz to w Ustawieniach")); });
            else Melduj(Meldunki.Nowe, tytul, Tr("Komputer może mieć z tym problem"), Tr("Wyłącz"), () => { if (!RuchuNieMa) WszystkieAnimacje(false); });
        }
        // ---------- przycisk i rząd ----------
        Kolo szybki; readonly Border szybkiRzad = new Border { CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(1.5), Padding = new Thickness(14, 12, 14, 10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed }; System.Windows.Threading.DispatcherTimer szybkiZ; int szybkiPoza, szybkiNad; bool szybkiUklada;
        const double SzybkiD = 46, SzybkaD = 56, SzybkaW = 94; internal const int NajwiecejSzybkich = 16; internal const string ZnakBlysk = "M13,3 L5,14 H11 L10,21 L18,10 H12 Z";
        internal static readonly string[] SzybkieNaStart = { "poprz", "muzyka", "nast", "ruch", "tlo" };
        internal List<string> Szybkie => U.Szybkie ?? (U.Szybkie = SzybkieNaStart.ToList());

        // gotowe czynności: krótka nazwa mówi, co zrobi kliknięcie
        internal static readonly string[] SzybkieGotowe = { "poprz", "muzyka", "nast", "ruch", "tlo", "wyglad", "cisza", "wifi", "bt", "minutnik", "noc", "pulpit", "reka", "historia", "zrzut", "kokpit", "ton", "zarzadca", "programyz" };
        (string nazwa, ImageSource obraz, Action a)? Szybki(string id)
        {
            bool gra = U.Podklad != Podklad.Bez && !U.PodkladStoi; void InnyDzwiek(int o) { if (gra && unchecked(Environment.TickCount - Podklad.Od) < 180000) OcenMuzyke(Podklad.Teraz, -1); int n = DzwiekObok(o); if (Podklad.Moj(n)) { GrajMoj(Podklad.Sciezka(n)); return; } UstawPodklad(n); Powiedz(Tr("Muzyka w tle: ") + NazwaDzwieku(U.Podklad, U.PodkladPlik)); }
            switch (id)
            {
                case "poprz": return (Tr("Poprzedni dźwięk"), PanelWindows.Obraz(Poprz, Fiol), () => InnyDzwiek(-1));
                case "nast": return (Tr("Następny dźwięk"), PanelWindows.Obraz(Nast, Fiol), () => InnyDzwiek(1));
                case "muzyka": return (Tr(gra ? "Zatrzymaj muzykę" : "Włącz muzykę"), PanelWindows.Obraz(gra ? Pauza : Graj, gra ? Fiol : Ziel), () => ZatrzymajMuzyke(gra));
                case "ton": bool ton = U.TonGra && !U.TonStoi; return (Tr(ton ? "Wyłącz ton do relaksu" : "Włącz ton do relaksu"), Kolo.Rysunek(ton ? "a-ton" : "a-ton-stoi"), PrzelaczTon);
                case "ruch": bool stoi = RuchuNieMa && !U.RuchMimo.Any(MaRuch); return (Tr(!RuchuNieMa ? "Zatrzymaj animacje" : stoi ? "Włącz animacje" : "Animacje"), Kolo.Rysunek(stoi ? "ruch-graj" : "ruch-stoj"), PrzyciskRuchu);
                case "tlo": var (t, plik) = TloObok(); return (Tr("Następne tło"), Kolo.Rysunek("t-" + t), () => { if (t == TloKosmosu.Wlasne) { UstawMojeTlo(plik); return; } UstawWybraneTlo(t); Powiedz(Tr("Tło: ") + Tr(TloKosmosu.Nazwy[t])); });
                case "wyglad": return (Tr(U.Jasny ? "Ciemny wygląd" : "Jasny wygląd"), Kolo.Rysunek("u-wyglad"), ZmienWyglad);
                case "cisza": return (Tr("Wycisz komputer"), PanelWindows.Obraz("M4,9 V15 H8 L13,19 V5 L8,9 Z M17,9 L22,15 M22,9 L17,15", Pom), () => Sterowanie.PrzelaczCisze(c => Dispatcher.BeginInvoke(new Action(() => { Powiedz(Tr(c == null ? "Nie widzę głośników. Sprawdź, czy są podłączone i włączone" : c.Value ? "Komputer wyciszony" : "Dźwięk włączony")); if (w.T == Typ.Reka) CzytajReke(); }))));
                case "wifi": return ("Wi-Fi", PanelWindows.Obraz(PanelWindows.T("Internet i sieć").Znak, Ziel), () => Radio(true));
                case "bt": return ("Bluetooth", PanelWindows.Obraz(PanelWindows.Bt, Nieb), () => Radio(false));
                case "minutnik": return (Tr("Minutnik"), Kolo.Rysunek("z-minutnik"), () => Zegar(ZMinutnik));
                case "noc": return (Tr("Nocne światło"), PanelWindows.Obraz(PanelWindows.Noc, Zol), () => Strona("nightlight"));
                case "pulpit": return (Tr("Pulpit Windows"), Kolo.Rysunek("pulpit-w"), PokazPulpitWindows);
                case "reka": return (Tr("Pod ręką"), Kolo.Rysunek("joystick"), () => PodReka(IntPtr.Zero));
                case "zarzadca": return (Tr("Zarządca plików"), Kolo.Rysunek("zarzadca"), () => OtworzZarzadce());
                case "programyz": return (Tr("Zarządca programów"), Kolo.Rysunek("odinstaluj"), OtworzProgramy);
                case "historia": return (Tr("Ostatnie miejsca"), Kolo.Rysunek("u-ostatnio"), OstatnieMiejsca);
                case "kokpit": int ko = (U.Kokpit + 1) % Kokpity.Length; return (Tr("Kokpit: ") + Tr(Kokpity[ko]), ObrazKokpitu(ko), () => UstawKokpit(ko));
                case "zrzut": return (Tr("Zrzut ekranu"), PanelWindows.Obraz("M4,8 V4 H8 M16,4 H20 V8 M20,16 V20 H16 M8,20 H4 V16 M9,12 H15 M12,9 V15", Nieb), () => Puszczaj("ms-screenclip:", Tr("Zrzut ekranu"), false));
            }
            if (id.StartsWith("u:", StringComparison.Ordinal)) { var p = WszystkieUstawienia().FirstOrDefault(x => KluczUstawienia(x) == id); if (p != null) return (p.T, p.Obraz, () => p.A(Srodek())); }
            if (id.StartsWith("r:", StringComparison.Ordinal)) { var r = Wszystko.FirstOrDefault(x => x.Id == id.Substring(2)); if (r != null) return (Krotka(r.Nazwa).Split('\n')[0], r.Ikona, () => Otworz(r, Srodek())); }
            return null;   // program odinstalowany, plik usunięty: przycisk się nie pokazuje, ale wraca razem z nimi
        }
        // nazwa ustawienia bez bieżącej wartości („Małe planety: bardzo powoli” to dalej „Małe planety”)
        static string KluczUstawienia(Punkt p) { int i = p.T.IndexOf(": ", StringComparison.Ordinal); return "u:" + (i > 0 ? p.T.Substring(0, i) : p.T); }
        // stan prosto z Windows, dalej tak samo jak w „Pod ręką”
        void Radio(bool wifi) => Sterowanie.Czytaj(s => Dispatcher.BeginInvoke(new Action(() => PrzelaczRadio(wifi, wifi ? s.WiFi : s.Bluetooth))));

        void SzybkiDoOkna(Grid g)
        {
            szybki = new Kolo(SzybkiD, Kolo.TloProgram, Kolo.Linia) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; szybki.Sama(PanelWindows.Obraz(ZnakBlysk, Ziel), Tr("Szybkie przyciski"), SzybkiD * 0.56); g.Children.Add(szybki); Z(szybkiRzad, Border.BackgroundProperty, "TloDymka"); Z(szybkiRzad, Border.BorderBrushProperty, "Mieta"); Grid.SetRowSpan(szybki, 3); szybki.ToolTip = Listwa.Dymek(Tr("Szybkie przyciski") + "\n" + Tr("Przeciągnij: przestaw")); PrzeciagajBlyskawice(); Grid.SetRowSpan(szybkiRzad, 3); Grid.SetRowSpan(meteory, 3); g.Children.Add(szybkiRzad); g.Children.Add(meteory);
            szybkiZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; szybkiZ.Tick += Dziennik.Pewnie(PilnujSzybkich); szybki.MouseEnter += (s, e) => { szybkiNad = unchecked(Environment.TickCount - blyskKiedy) < 500 || NaEkranie() == myszKosmosu ? -1 : 0; szybkiZ.Start(); }; szybki.Click += (s, e) => { if (SzybkieWidac && szybkiNad < 0) ZwinSzybkie(); else { RozwinSzybkie(); szybkiNad = -1; if (padUzyty || Keyboard.PrimaryDevice.IsKeyDown(Key.Enter) || Keyboard.PrimaryDevice.IsKeyDown(Key.Space)) ((WrapPanel)szybkiRzad.Child).Children.OfType<Panel>().SelectMany(p => p.Children.OfType<Kolo>()).FirstOrDefault()?.Focus(); } };
        }
        // ⚡ błyskawicę można położyć, gdzie się chce (właściciel 2026-12-25): przeciągnięcie przestawia, puszczona przy swoim zwykłym miejscu wraca na nie
        bool blyskRusza; int blyskKiedy = Environment.TickCount - 60000; Point blyskOd; Point? blyskTeraz;
        void PrzeciagajBlyskawice()
        {
            bool wcisnieta = false; szybki.PreviewMouseLeftButtonDown += (s, e) => { wcisnieta = true; blyskOd = e.GetPosition(szybki); };
            szybki.PreviewMouseMove += (s, e) =>
            {
                if (!wcisnieta) return; if (e.LeftButton != MouseButtonState.Pressed) { wcisnieta = false; KoniecPrzeciagania(); return; } var g = (Grid)szybki.Parent; if (!blyskRusza) { if (!GoraGlowna) return; if ((e.GetPosition(szybki) - blyskOd).Length < 6) return; blyskRusza = true; ZwinSzybkie(); szybki.CaptureMouse(); }
                var p = e.GetPosition(g); double x = p.X - blyskOd.X, y = p.Y - blyskOd.Y, sr = g.ActualWidth / 2 - SzybkiD / 2; var z = ZwykleMiejsceB(g); if (Math.Abs(x - sr) < 10) x = sr; if ((new Point(x, y) - z).Length < 22) { x = z.X; y = z.Y; } blyskTeraz = WOknie(g, new Point(x, y)); szybki.Margin = new Thickness(blyskTeraz.Value.X, blyskTeraz.Value.Y, 0, 0); e.Handled = true;
            };
            szybki.PreviewMouseLeftButtonUp += (s, e) => { wcisnieta = false; if (!blyskRusza) return; e.Handled = true; KoniecPrzeciagania(); }; szybki.LostMouseCapture += (s, e) => KoniecPrzeciagania();
            szybki.MouseRightButtonUp += (s, e) => { e.Handled = true; var l = new List<(string, Action)> { (Tr("Układaj"), UkladajSzybkie) }; if (U.BlyskX != null) l.Add((Tr("Domyślne miejsce"), BlyskawicaNaMiejsce)); Krag(Srodek(), Tr("Szybkie przyciski"), l, true, "obok-poziom", "u-odnowa"); };
        }
        void KoniecPrzeciagania()
        {
            if (!blyskRusza) return; blyskRusza = false; blyskKiedy = Environment.TickCount; szybkiNad = -1; if (szybki.IsMouseCaptured) szybki.ReleaseMouseCapture(); if (!(blyskTeraz is Point p)) return; blyskTeraz = null; var g = (Grid)szybki.Parent; bool wraca = (p - ZwykleMiejsceB(g)).Length < 1;
            U.BlyskX = wraca ? (double?)null : (p.X + SzybkiD / 2) / g.ActualWidth; U.BlyskY = wraca ? (double?)null : (p.Y + SzybkiD / 2) / g.ActualHeight; Dzwiek.Graj("odlozenie"); Zapisz(); RysujSzybka(); if (w.T == Typ.Dostosuj) Rysuj(null, false);
        }
        void BlyskawicaNaMiejsce() { U.BlyskX = U.BlyskY = null; Zapisz(); Dzwiek.Graj("odlozenie"); RysujSzybka(); if (w.T == Typ.Dostosuj) Rysuj(null, false); Zrobione(Tr("Błyskawica wróciła na swoje miejsce")); }
        void UkladajSzybkie() { RozwinSzybkie(); szybkiUklada = true; RysujSzybkie(); szybkiPoza = -40; Powiedz(Tr("Kliknij przycisk, żeby go przesunąć albo usunąć")); }
        // na środku u góry; na węższym oknie tuż przed pierwszym przyciskiem z prawej
        double PierwszyZPrawej(Grid g) { double lewo = g.ActualWidth; foreach (var b in gorne.Where(b => b.IsVisible && b.ActualWidth > 0)) lewo = Math.Min(lewo, b.TranslatePoint(new Point(0, 0), g).X); return lewo; }
        Point ZwykleMiejsceB(Grid g) => new Point(Math.Max(8, Math.Min(g.ActualWidth / 2 - SzybkiD / 2, PierwszyZPrawej(g) - (polowa < 0 ? SzybkiD + 12 : GornyW))), 13);
        // zawsze w oknie i nad dolnym paskiem, także po zmianie ekranu
        Point WOknie(Grid g, Point p) => new Point(Math.Max(8, Math.Min(g.ActualWidth - SzybkiD - 8, p.X)), Math.Max(8, Math.Min(g.ActualHeight - dolny.ActualHeight - SzybkiD - 8, p.Y)));
        bool szybkieOtwarte; bool SzybkieWidac => szybkieOtwarte;
        // rozwija po chwili nad kulą, zwija po zjechaniu; kontrolerem i klawiaturą zostaje, dopóki się po nim chodzi, a pod menu czeka na wybór
        void PilnujSzybkich()
        {
            if (blyskRusza) return;             if (!SzybkieWidac) { if (!szybki.IsMouseOver) { szybkiZ.Stop(); return; } if (nakladka.Visibility != Visibility.Visible && szybkiNad >= 0 && ++szybkiNad >= 2) RozwinSzybkie(); return; }
            bool nad = szybki.IsMouseOver || szybkiRzad.IsMouseOver || nakladka.Visibility == Visibility.Visible || (padUzyty || InputManager.Current.MostRecentInputDevice is KeyboardDevice) && (szybkiRzad.IsKeyboardFocusWithin || szybki.IsKeyboardFocused); if (nad) szybkiPoza = 0; else if (++szybkiPoza > 6) ZwinSzybkie();
        }
        void RozwinSzybkie()
        {
            szybkiPoza = 0; bool byl = szybkieOtwarte; szybkieOtwarte = true; szybkiRzad.Visibility = Visibility.Visible; szybkiRzad.IsHitTestVisible = true; RysujSzybkie(); szybkiZ.Start(); if (!byl) { Dzwiek.Graj("menu"); Meteoryty(true); } UstawMiniatury();
        }
        void ZwinSzybkie() { if (!szybkieOtwarte) return; szybkieOtwarte = false; szybkiUklada = false; szybkiNad = 0; szybkiZ.Stop(); szybkiRzad.IsHitTestVisible = false; Meteoryty(false); }

        // ☄ przyciski wylatują z błyskawicy jak meteoryty: po łuku, ze świetlistym ogonem, jeden po drugim; przy zwijaniu wracają. Zawsze, także przy wyłączonych animacjach (życzenie właściciela 2026-12-25)
        readonly Canvas meteory = new Canvas { IsHitTestVisible = false }; int meteoryNr; bool leca, poLocie;   // w trakcie lotu rząd nie jest rysowany od nowa (przyciski stanęłyby od razu na miejscu), dopiero po nim
        static readonly Brush[] _ogon = { Zar(0xFFFFF3C4), Zar(0xFFFFB45E), Zar(0xFFFF7A5C) };
        static Brush Zar(uint k) { var c = Color.FromRgb((byte)(k >> 16), (byte)(k >> 8), (byte)k); var b = new RadialGradientBrush { GradientStops = { new GradientStop(c, 0), new GradientStop(Color.FromArgb(150, c.R, c.G, c.B), 0.45), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) } }; b.Freeze(); return b; }
        void Meteoryty(bool wylot)
        {
            int nr = ++meteoryNr; leca = poLocie = false; meteory.Children.Clear(); if (!(szybkiRzad.Child is WrapPanel wr)) { if (!wylot) szybkiRzad.Visibility = Visibility.Collapsed; return; } var g = (Grid)szybki.Parent; szybkiRzad.UpdateLayout(); var skad = szybki.TranslatePoint(new Point(SzybkiD / 2, SzybkiD / 2), g); var l = wr.Children.OfType<Panel>().ToList(); leca = wylot && l.Count > 0; 
            Lot(szybkiRzad, meteory, g, l, skad, wylot, () => nr == meteoryNr, () => { if (!wylot) { if (szybkieOtwarte) return; szybkiRzad.Visibility = Visibility.Collapsed; szybkiRzad.Child = null; UstawMiniatury(); return; } leca = false; if (poLocie && SzybkieWidac) RysujSzybkie(); poLocie = false; });
        }
        // ten sam lot w Kosmosie i w oprawie programu
        internal static void Lot(Border rzad, Canvas niebo, UIElement g, List<Panel> l, Point skad, bool wylot, Func<bool> aktualny, Action koniec)
        {
            double lot = wylot ? 460 : 240, co = wylot ? 38 : 14;
            rzad.BeginAnimation(OpacityProperty, new DoubleAnimation(wylot ? 0 : 1, wylot ? 1 : 0, TimeSpan.FromMilliseconds(wylot ? 180 : lot + 60)));
            for (int i = 0; i < l.Count; i++)
            {
                var p = l[i]; var cel = p.TranslatePoint(new Point(SzybkaW / 2, SzybkaD / 2), g); var d = skad - cel; var za = TimeSpan.FromMilliseconds(i * co); var ile = TimeSpan.FromMilliseconds(lot);
                var t = new TranslateTransform(); var s = new ScaleTransform(1, 1, SzybkaW / 2, SzybkaD / 2); p.RenderTransform = new TransformGroup { Children = { s, t } };
                // w bok od razu, w dół z rozpędem - razem daje łuk
                DoubleAnimation A(double od, double dokad, EasingFunctionBase e) => new DoubleAnimation(wylot ? od : dokad, wylot ? dokad : od, ile) { BeginTime = za, EasingFunction = e, FillBehavior = wylot ? FillBehavior.Stop : FillBehavior.HoldEnd };
                var bok = new SineEase { EasingMode = EasingMode.EaseOut }; var dol = new BackEase { EasingMode = wylot ? EasingMode.EaseOut : EasingMode.EaseIn, Amplitude = 0.45 }; if (wylot) { t.X = d.X; t.Y = d.Y; s.ScaleX = s.ScaleY = 0.15; p.Opacity = 0; }
                var ax = A(d.X, 0, bok); if (wylot) ax.Completed += (q, e) => { if (!aktualny()) return; t.X = t.Y = 0; s.ScaleX = s.ScaleY = 1; p.Opacity = 1; p.RenderTransform = null; }; else if (i == l.Count - 1) ax.Completed += (q, e) => { if (aktualny()) koniec(); };
                t.BeginAnimation(TranslateTransform.XProperty, ax); t.BeginAnimation(TranslateTransform.YProperty, A(d.Y, 0, dol)); var sk = A(0.15, 1, bok); s.BeginAnimation(ScaleTransform.ScaleXProperty, sk); s.BeginAnimation(ScaleTransform.ScaleYProperty, sk); if (wylot) p.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)) { BeginTime = za });
                if (!wylot) continue;
                for (int k = 0; k < 6; k++)
                {
                    double w1 = 30 - 4 * k; var tt = new TranslateTransform(d.X, d.Y); var e1 = new System.Windows.Shapes.Ellipse { Width = w1, Height = w1, Fill = _ogon[k / 2], Opacity = 0, RenderTransform = tt }; Canvas.SetLeft(e1, cel.X - w1 / 2); Canvas.SetTop(e1, cel.Y - w1 / 2); niebo.Children.Add(e1); var pz = za + TimeSpan.FromMilliseconds(22 * (k + 1));
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(d.X, 0, ile) { BeginTime = pz, EasingFunction = bok }); tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(d.Y, 0, ile) { BeginTime = pz, EasingFunction = dol });
                    var gasnie = new DoubleAnimationUsingKeyFrames { BeginTime = pz }; gasnie.KeyFrames.Add(new LinearDoubleKeyFrame(0.95 - 0.12 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40)))); gasnie.KeyFrames.Add(new LinearDoubleKeyFrame(0.7 - 0.1 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(lot * 0.6)))); gasnie.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(ile)));
                    if (i == l.Count - 1 && k == 5) gasnie.Completed += (q, e) => { if (!aktualny()) return; niebo.Children.Clear(); koniec(); }; e1.BeginAnimation(OpacityProperty, gasnie);
                }
            }
        }

        void RysujSzybka()
        {
            if (szybki == null || blyskRusza) return; double wielkosc = GoraGlowna && (polowa < 0 || U.BlyskX != null) ? 1 : GornyD / SzybkiD; if (!(szybki.LayoutTransform is ScaleTransform sk0) || sk0.ScaleX != wielkosc) szybki.LayoutTransform = new ScaleTransform(wielkosc, wielkosc); var g = (Grid)szybki.Parent; var m = !GoraGlowna ? MiejsceBlysku(g) : U.BlyskX is double bx && U.BlyskY is double by ? WOknie(g, new Point(bx * g.ActualWidth - SzybkiD / 2, by * g.ActualHeight - SzybkiD / 2)) : ZwykleMiejsceB(g);
            szybki.Margin = new Thickness(m.X, m.Y, 0, 0); double wolne = !GoraGlowna ? Math.Max(0, (tytulW.IsVisible ? (g.ActualWidth - tytulW.ActualWidth) / 2 : widokP.TranslatePoint(new Point(0, 0), g).X) - 50) : Math.Max(0, (m.Y < 62 ? Math.Min(m.X, PierwszyZPrawej(g)) : PierwszyZPrawej(g)) - 30); stanOslona.MaxWidth = Math.Max(0, wolne - UlozPrzyciskiKosmosu(wolne)); szybki.BorderBrush = SzybkieWidac ? Kolo.Mieta : Kolo.Linia; szybki.Background = Kolo.TloProgram; if (leca) poLocie = true; else if (SzybkieWidac) RysujSzybkie();
        }
        static Kolo PoleSzybkie(Panel wr, string nazwa, ImageSource obraz, Action a, bool zmiana = false)
        {
            var s = new StackPanel { Width = SzybkaW, Margin = new Thickness(0, 0, 0, 4) }; var k = new Kolo(SzybkaD, Kolo.TloMenu, zmiana ? Kolo.Mieta : Kolo.Linia, zmiana ? 2.5 : 1) { HorizontalAlignment = HorizontalAlignment.Center }; k.Sama(obraz, nazwa, SzybkaD * 0.6); k.Click += (q, e) => a();
            var t = Kolo.T(nazwa, 12.5); s.Children.Add(k); s.Children.Add(new Przewijany(t, SzybkaW - 8, 36, true) { Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center }); wr.Children.Add(s); return k;
        }
        void IkonaSzybkiego(string id, ImageSource jest, Kolo k) { if (jest == null && id.StartsWith("r:", StringComparison.Ordinal)) DajIkone(Wszystko.First(q => q.Id == id.Substring(2)), i => k.Obraz(i)); }

        // ⚡ ten sam rząd w oprawie programu (właściciel 2026-12-25). Czynność robi się od razu, bez wychodzenia z programu; to, co ma swoje menu albo miejsce w Kosmosie, najpierw tam przechodzi
        IntPtr szybkieNad1; internal IntPtr SzybkieNad { get => szybkieNad1; set { szybkieNad1 = value; if (value == IntPtr.Zero) { ukladaNad = false; wzietySzybki = null; } } }   // przy którym programie rząd jest otwarty - oprawa rysuje się od nowa przy każdej zmianie tytułu i tła
        // układanie na miejscu, nad programem (właściciel 2026-12-28: „kliknięcie układaj cofa niepotrzebnie na sam początek”): klikasz przycisk, a potem ten, na którego miejscu ma stanąć
        bool ukladaNad; string wzietySzybki;
        void KlikNad(string id)
        {
            if (wzietySzybki == null || wzietySzybki == id) { wzietySzybki = wzietySzybki == id ? null : id; Dzwiek.Graj("menu"); return; } int j = Szybkie.IndexOf(id); if (j < 0 || !Szybkie.Remove(wzietySzybki)) { wzietySzybki = null; return; } Szybkie.Insert(j, wzietySzybki); wzietySzybki = null; Dzwiek.Graj("odlozenie"); Zapisz();
        }
        internal WrapPanel RzadWOprawie(IntPtr h, double szer, Action poKliknieciu)
        {
            var wr = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; void Kosmos(Action a) { SzybkieNad = IntPtr.Zero; DoKregow(); a(); }
            foreach (var id in Szybkie.ToList())
            {
                if (!(Szybki(id) is ValueTuple<string, ImageSource, Action> x)) continue; string d = id;
                bool tam = d == "minutnik" || d == "historia" || d.StartsWith("u:", StringComparison.Ordinal) || d.StartsWith("r:", StringComparison.Ordinal) && Wszystko.First(q => q.Id == d.Substring(2)).Folder;
                var kn = PoleSzybkie(wr, x.Item1, x.Item2, () => { if (ukladaNad) KlikNad(d); else if (d == "reka") { SzybkieNad = IntPtr.Zero; PodReka(h); } else if (tam) Kosmos(x.Item3); else { if (d == "pulpit" || d.StartsWith("r:", StringComparison.Ordinal)) SzybkieNad = IntPtr.Zero; x.Item3(); } poKliknieciu(); }, ukladaNad); if (ukladaNad && d == wzietySzybki) { kn.BorderBrush = PanelWindows.Barwa(Pom); kn.Tag = 5.0; } IkonaSzybkiego(d, x.Item2, kn);
            }
            if (wzietySzybki != null) PoleSzybkie(wr, Tr("Usuń stąd"), Kolo.Rysunek("o-zdejmij"), () => { Szybkie.Remove(wzietySzybki); wzietySzybki = null; if (Szybkie.Count == 0) ukladaNad = false; Dzwiek.Graj("odlozenie"); Zapisz(); poKliknieciu(); }); else
                PoleSzybkie(wr, Tr("Dodaj"), PanelWindows.Obraz("M12,5 V19 M5,12 H19", Ziel), () => { Kosmos(DodajSzybki); poKliknieciu(); }); 
            if (Szybkie.Count > 0) PoleSzybkie(wr, Tr(ukladaNad ? "Gotowe" : "Układaj"), PanelWindows.Obraz(ukladaNad ? "M5,13 L10,18 L19,7" : "M4,12 H20 M8,8 L4,12 L8,16 M16,8 L20,12 L16,16", ukladaNad ? Ziel : Zol), () => { ukladaNad = !ukladaNad; wzietySzybki = null; if (ukladaNad) Powiedz(Tr("Kliknij przycisk, a potem ten, na którego miejscu ma stanąć")); poKliknieciu(); });
            wr.Width = Math.Max(2, Math.Min(wr.Children.Count, (int)((szer - 32) / SzybkaW))) * SzybkaW; return wr;
        }
        void RysujSzybkie()
        {
            var g = (Grid)szybki.Parent; var wr = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; int bylo = szybkiRzad.IsKeyboardFocusWithin && szybkiRzad.Child is WrapPanel st ? st.Children.OfType<Panel>().ToList().FindIndex(p => p.IsKeyboardFocusWithin) : -1;
            Kolo K(string nazwa, ImageSource obraz, Action a, bool zmiana = false) => PoleSzybkie(wr, nazwa, obraz, a, zmiana);
            foreach (var id in Szybkie.ToList())
            {
                if (!(Szybki(id) is ValueTuple<string, ImageSource, Action> x)) continue; string d = id; var k = K(x.Item1, x.Item2, () => { if (szybkiUklada) ZmienSzybki(d); else x.Item3(); }, szybkiUklada); k.MouseRightButtonUp += (s, e) => { e.Handled = true; ZmienSzybki(d); };
                IkonaSzybkiego(d, x.Item2, k);
            }
            K(Tr("Dodaj"), PanelWindows.Obraz("M12,5 V19 M5,12 H19", Ziel), DodajSzybki); if (Szybkie.Count > 0) K(Tr(szybkiUklada ? "Gotowe" : "Układaj"), PanelWindows.Obraz(szybkiUklada ? "M5,13 L10,18 L19,7" : "M4,12 H20 M8,8 L4,12 L8,16 M16,8 L20,12 L16,16", szybkiUklada ? Ziel : Zol), () => { szybkiUklada = !szybkiUklada; RysujSzybkie(); if (szybkiUklada) Powiedz(Tr("Kliknij przycisk, żeby go przesunąć albo usunąć")); }); if (szybkiUklada && U.BlyskX != null) K(Tr("Domyślne miejsce"), Kolo.Rysunek("u-odnowa"), BlyskawicaNaMiejsce);
            double naj = Math.Max(3 * SzybkaW, g.ActualWidth - (g.ActualWidth > 1500 && rogi.Count > 0 ? 560 : 60)); int wRzedzie = Math.Min(wr.Children.Count, (int)((naj - 32) / SzybkaW)); wr.Width = wRzedzie * SzybkaW; szybkiRzad.Child = wr; double sz = wr.Width + 31, x0 = szybki.Margin.Left + SzybkiD / 2 - sz / 2; szybkiRzad.Margin = new Thickness(0); szybkiRzad.Measure(new Size(g.ActualWidth, double.PositiveInfinity)); double wz = szybkiRzad.DesiredSize.Height, dolE = g.ActualHeight - dolny.ActualHeight - 8, y0 = szybki.Margin.Top + SzybkiD + 7; if (y0 + wz > dolE) y0 = Math.Max(8, szybki.Margin.Top - 7 - wz);   // nisko położona rozwija się w górę
            szybkiRzad.Margin = new Thickness(Math.Max(8, Math.Min(g.ActualWidth - sz - 8, x0)), y0, 0, 0);
            if (bylo >= 0) { szybkiRzad.UpdateLayout(); wr.Children.OfType<Panel>().ElementAtOrDefault(Math.Min(bylo, wr.Children.Count - 1))?.Children.OfType<Kolo>().First().Focus(); }
        }

        // ---------- dodawanie, przestawianie, usuwanie ----------
        internal void DodajSzybki(string id) { if (Szybkie.Contains(id)) return; if (Szybkie.Count >= NajwiecejSzybkich) { Powiedz(Tr("Rząd jest pełny. Usuń coś, żeby zrobić miejsce")); return; } Szybkie.Add(id); Dzwiek.Graj("odlozenie"); Zapisz(); RozwinSzybkie(); if (Szybki(id) is ValueTuple<string, ImageSource, Action> x) Zrobione(Tr("Szybki przycisk gotowy: ") + x.Item1); }
        void DodajSzybki()
        {
            Krag(Srodek(), Tr("Co dodać do szybkich?"), new List<(string, Action)> { (Tr("Gotowy przycisk"), GotoweSzybkie), (Tr("Ustawienie Orbita"), () => Krag(Srodek(), Tr("Z której grupy?"), _grupyUstawien.Select(g => (Tr(g.nazwa), (Action)(() => UstawienieDoSzybkich(g.id)))).ToList(), true, _grupyUstawien.Select(g => g.rys).ToArray())),
                (Tr("Program"), () => { ZwinSzybkie(); DodajDo(DoSzybkich); }), (Tr("Plik albo folder"), () => { ZwinSzybkie(); ZDysku(DoSzybkich); }) }, true, "u-jak", "u-wyglad", "programy", "pliki");
        }
        const string DoSzybkich = "szybkie";
        void GotoweSzybkie()
        {
            var l = SzybkieGotowe.Where(id => !Szybkie.Contains(id)).ToList(); if (l.Count == 0) { Powiedz(Tr("Wszystkie gotowe przyciski już tu są")); return; }
            Krag(Srodek(), Tr("Który przycisk?"), l.Select(id => (Szybki(id).Value.nazwa, (Action)(() => DodajSzybki(id)))).ToList(), true, "bez"); int i = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { var x = Szybki(l[i++]).Value; k.Tresc(x.obraz, x.nazwa, k.D * 0.48, Math.Max(12, k.D * 0.105), k.D * 0.8); }
        }
        void UstawienieDoSzybkich(string grupa)
        {
            var l = WszystkieUstawienia().Where(p => p.G == grupa && !Szybkie.Contains(KluczUstawienia(p))).ToList(); if (l.Count == 0) { Powiedz(Tr("Wszystko z tej grupy już tu jest")); return; }
            Krag(Srodek(), Tr("Które ustawienie?"), l.Select(p => (KluczUstawienia(p).Substring(2), (Action)(() => DodajSzybki(KluczUstawienia(p))))).ToList(), true, "bez"); int i = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { var p = l[i++]; k.Tresc(p.Obraz, KluczUstawienia(p).Substring(2), k.D * 0.48, Math.Max(12, k.D * 0.105), k.D * 0.8); }
        }
        void ZmienSzybki(string id)
        {
            int i = Szybkie.IndexOf(id); if (i < 0 || !(Szybki(id) is ValueTuple<string, ImageSource, Action> x)) return; void Na(int j) { Szybkie.RemoveAt(i); Szybkie.Insert(j, id); Dzwiek.Graj("odlozenie"); Zapisz(); RozwinSzybkie(); }
            var l = new List<(string, Action)>(); var r = new List<string>(); void P(string t, string rys, Action a) { l.Add((Tr(t), a)); r.Add(rys); } if (i > 0) P("W lewo", "obok-poziom", () => Na(i - 1)); if (i < Szybkie.Count - 1) P("W prawo", "obok-poziom", () => Na(i + 1)); P("Usuń stąd", "o-zdejmij", () => { Szybkie.RemoveAt(i); Zapisz(); RozwinSzybkie(); Zrobione(Tr("Usunięte z szybkich: ") + x.Item1); });
            if (!Szybkie.SequenceEqual(SzybkieNaStart)) P("Jak na początku", "u-odnowa", () => { U.Szybkie = null; Zapisz(); RozwinSzybkie(); }); Krag(Srodek(), x.Item1, l, true, r.ToArray());
        }
    }
}
