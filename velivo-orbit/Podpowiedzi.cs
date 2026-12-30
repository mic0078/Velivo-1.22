using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 👋 nauka przez pokazywanie (filozofia Velivo Orbit): strzałka na ekranie wykonuje ruch, użytkownik robi to samo na prawdziwych kołach, a następna rzecz pojawia się dopiero,
    // gdy mu się uda. Jedna czynność naraz, kilka prostych słów, nic nie jest zablokowane - można robić co innego albo pominąć. Wraca z Ustawień („Jak to działa”)
    sealed partial class Okno
    {
        enum Rada { Brak, Kliknij, Wroc, Ukladaj, Wybierz, Poloz, Napisz, Uklad, Ostatnie, Zegar, Ustawienia, Programy, Program, Otwarte, Dyski, Dysk, Kosz, Reka, Siec, Tarcza, ZarzadcaP, Pulpity, Koniec }
        Rada rada; readonly Canvas pokaz = new Canvas { IsHitTestVisible = false }; readonly Canvas pokazPrzyciski = new Canvas();

        // krótkie lekcje, każda osobno; pierwsza sama po pierwszym uruchomieniu
        static readonly Rada[] _pierwsze = { Rada.Kliknij, Rada.Wroc, Rada.Ukladaj, Rada.Wybierz, Rada.Poloz, Rada.Napisz }; Rada[] lekcja = _pierwsze; int krokLekcji;
        internal void Podpowiedzi() => Lekcja(_pierwsze);
        void Lekcja(params Rada[] l) { ZamknijNakladke(); DoSrodka(); szukaj.Text = ""; lekcja = l; krokLekcji = 0; rada = l[0]; PokazRade(); }
        void WybierzLekcje() => Krag(Srodek(), Tr("Co pokazać?"), new List<(string, Action)> { (Tr("Pierwsze kroki"), Podpowiedzi), (Tr(U.Prowadz ? "Nie prowadź mnie" : "Prowadź mnie"), () => Prowadzenie(!U.Prowadz)), (Tr("Inaczej niż w Windows"), InaczejNizWindows), (Tr("Programy i Stery"), () => Lekcja(Rada.Programy, Rada.Program, Rada.Wroc, Rada.Otwarte)), (Tr("Dwa pulpity obok siebie"), () => Lekcja(Rada.Otwarte, Rada.Pulpity)), (Tr("Kilka programów naraz"), LekcjaZestawow), (Tr("Zarządca programów"), () => Lekcja(Rada.Programy, Rada.ZarzadcaP)), (Tr("Pliki i dyski"), () => Lekcja(Rada.Dyski, Rada.Dysk, Rada.Wroc)), (Tr("Foldery: planety albo Ładownia"), () => Lekcja(Rada.Dyski, Rada.Uklad)), (Tr("Kosz to czarna dziura"), () => Lekcja(Rada.Kosz, Rada.Wroc)), (Tr("Głośność i internet"), () => Lekcja(Rada.Reka, Rada.Wroc)), (Tr("Internet i Tarcza"), () => Lekcja(Rada.Siec, Rada.Tarcza)), (Tr("Inny układ planety"), () => Lekcja(Rada.Kliknij, Rada.Uklad)), (Tr("Powrót tam, gdzie się było"), () => Lekcja(Rada.Ostatnie)), (Tr("Alarmy i kalendarz"), () => Lekcja(Rada.Zegar)), (Tr("Tło, ruch i dźwięki"), () => Lekcja(Rada.Ustawienia)) }, true, "u-jak", "o-planeta", "o-zamien", "programy", "obok-pion", "u-okna", "odinstaluj", "dyski", "pliki", "o-oko", "o-glos", "p-tarcza", "duzo-1", "u-ostatnio", "o-zegar", "u-panel");
        // zgubienie poznaje się po klikaniu w puste miejsce: trzy razy w osiem sekund. Także klawisz F1
        readonly List<DateTime> puste = new List<DateTime>();
        void PusteKlikniecie() { if (!U.Pomoc || U.Rady == 0 || rada != Rada.Brak || uklada || nakladka.Visibility == Visibility.Visible) return; var t = DateTime.Now; puste.RemoveAll(x => (t - x).TotalSeconds > 8); puste.Add(t); if (puste.Count < 3) return; puste.Clear(); Pomoc(); }
        internal void Pomoc()
        {
            var l = new List<(string, Action)>(); var r = new List<string>(); void D(string t, string rys, Action a) { l.Add((Tr(t), a)); r.Add(rys); } if (w.T != Typ.Srodek) D("Początek", "o-planeta", DoSrodka); D("Ostatnie miejsca", "u-ostatnio", OstatnieMiejsca); D("Szukaj", "o-lupa", () => { ZamknijNakladke(); szukaj.Focus(); }); D("Jak to działa", "u-jak", WybierzLekcje); if (U.Pomoc) D("Nie pokazuj tego więcej", "u-ukryte", () => { U.Pomoc = false; Zapisz(); Powiedz(Tr("Dobrze. Pomoc wróci po klawiszu F1 albo z Ustawień")); }); Krag(Srodek(), Tr("W czym pomóc?"), l, true, r.ToArray());
        }
        DispatcherTimer lekcjaDalej; DispatcherTimer Potem1(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); return t; }
        void KoniecRad() { rada = Rada.Brak; pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (!U.Poznane) { U.Poznane = U.Prowadz = true; Zapisz(); } Prowadz(); }

        void InaczejNizWindows()
        {
            var co = new[] { ("p-mysz", "Jedno kliknięcie, nie dwa", "Tak otwierasz programy, pliki i planety."), ("o-planeta", "Planety zamiast pulpitu", "Leżą na nich Twoje programy i pliki, ułożone tematami."), ("joystick", "Stery zamiast paska", "Są na dole. „Kosmos” zawsze wraca na początek i niczego nie zamyka."), ("dziura", "Czarna dziura zamiast kosza", "Trafia do niej to, co usuwasz. Dopóki jej nie opróżnisz, wszystko odda."), ("okna", "Windows jest cały czas pod spodem", "Wracasz do niego przyciskiem „Wróć do zwykłego Windows” u góry.") };
            Dzwiek.Graj("menu"); Nakladka(); if (WElipsie) { InaczejWElipsie(co); return; } const double W = 1100, H = 780; PanelSieci(W, H, Tr("Inaczej niż w Windows"), Tr("Pięć rzeczy, które warto wiedzieć na start."), Kolo.Rysunek("o-zamien"), ZamknijNakladke, out var Na); double y = 140;
            foreach (var (rys, t, o) in co)
            {
                var g = new Border { Width = W - 104, Height = 96, CornerRadius = new CornerRadius(48), Background = Kolo.TloProgram, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }; Na(g, 52, y, false); var im = new Image { Source = ObrazInaczej(rys), Width = 56, Height = 56 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Na(im, 80, y + 20, false);
                Na(NapisOkna(Tr(t), 21, true, Kolo.Napis, 0), 160, y + 20, false); Na(new Przewijany(NapisOkna(Tr(o), 17, false, Kolo.Szary, 0), W - 104 - 150), 160, y + 51, false); y += 108;
            }
        }
        // krok zrobiony poznaje się po tym, gdzie użytkownik jest, więc każda droga do celu jest dobra
        bool JestTam(Rada r) => r == Rada.Programy ? w.T == Typ.Miejsce && w.Id == "programy" : r == Rada.Otwarte ? w.T == Typ.Otwarte : r == Rada.Dyski ? w.T == Typ.Folder : r == Rada.Dysk ? w.T == Typ.Folder && w.Sciezka != null : r == Rada.Kosz ? w.T == Typ.Kosz : r == Rada.Reka ? w.T == Typ.Reka : r == Rada.Siec && w.T == Typ.Temat && w.Id == "Internet i sieć";
        FrameworkElement Nazwany(string nazwa) => Potomne<Button>(this).FirstOrDefault(x => x.IsVisible && (System.Windows.Automation.AutomationProperties.GetName(x) ?? "").StartsWith(nazwa, StringComparison.CurrentCulture));

        // wywoływane po każdej czynności użytkownika: czy właśnie zrobił to, co pokazujemy
        void Zrobil(Rada co)
        {
            if (rada == Rada.Brak || co != rada) return; rada = ++krokLekcji < lekcja.Length ? lekcja[krokLekcji] : Rada.Koniec;
            if (rada == Rada.Koniec) { PokazRade(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; t.Tick += (s, e) => { t.Stop(); if (rada == Rada.Koniec) { szukaj.Text = ""; KoniecRad(); } }; t.Start(); return; }
            PokazRade();
        }

        void PokazRade() { if (rada != Rada.Brak && JestTam(rada)) { Zrobil(rada); return; } pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (rada != Rada.Brak) Dispatcher.BeginInvoke(new Action(RysujRade), DispatcherPriority.Loaded); Prowadz(); }   // po ułożeniu kół
        void RysujRade()
        {
            pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (rada == Rada.Brak || nakladka.Visibility == Visibility.Visible) return; double W = Ekran.ActualWidth, H = Ekran.ActualHeight; if (W < 200) return;
            Point N(FrameworkElement e) => e.TranslatePoint(new Point(e.ActualWidth / 2, e.ActualHeight / 2), Ekran); Point K(Kolo k) => pole.TranslatePoint(k.Srodek, Ekran);
            var m = pole.Children.OfType<Kolo>().Where(k => k.Miejsce != null).ToList(); Point? cel = null; double d = 0; string t = null;
            if (rada == Rada.Kliknij) { var k = m.FirstOrDefault(x => x.Miejsce == "programy") ?? m.FirstOrDefault(); if (k == null) { t = null; } else { cel = K(k); d = k.D; t = Tr("Kliknij tę planetę"); } }
            else if (rada == Rada.Wroc) { if (poczatek == null) return; cel = N(poczatek); d = 0; t = Tr("A tak wracasz"); }
            else if (rada == Rada.Ukladaj) { cel = N(przUkladaj); t = Tr("Chcesz coś przełożyć? Kliknij tu"); }
            else if (rada == Rada.Wybierz) { var k = pole.Children.OfType<Kolo>().FirstOrDefault(x => x.R != null) ?? m.FirstOrDefault(); if (k == null) return; cel = K(k); d = k.D; t = Tr("A teraz to, co przekładasz"); }
            else if (rada == Rada.Poloz) { if (wziete == null) return; var k = m.FirstOrDefault(x => !Trzymane(x) && x.Miejsce != "programy" && x.Miejsce != "dyski"); if (k == null) return; cel = K(k); d = k.D; t = Tr("I tam, gdzie ma być"); }
            else if (rada == Rada.Napisz) { cel = szukaj.TranslatePoint(new Point(szukaj.ActualWidth * 0.3, szukaj.ActualHeight / 2), Ekran); t = Tr("Szukasz czegoś? Napisz"); }
            else if (rada == Rada.Uklad) { var b = Potomne<Button>(pole).FirstOrDefault(x => (x.Content as Przewijany)?.Child is TextBlock y && y.Text == Tr("Układ")) ?? Nazwany(Tr("Układ")) as Button; if (b == null) { cel = poczatek == null ? (Point?)null : N(poczatek); t = Tr("Na tej planecie jest za mało rzeczy na inny układ"); } else { cel = N(b); t = Tr(w.T == Typ.Folder ? "Tu przełączysz widok: planety, kafle albo Ładownia z listą plików" : "Tu zmienisz, jak wygląda ta planeta"); } }
            else if (rada == Rada.Ostatnie) { cel = N(dolny.Historia1); t = Tr("Tu są miejsca, które były ostatnio otwarte"); }
            else if (rada == Rada.Programy || rada == Rada.Dyski) { var k = m.FirstOrDefault(x => x.Miejsce == (rada == Rada.Programy ? "programy" : "dyski")); if (k == null) { Zrobil(rada); return; } cel = K(k); d = k.D; t = Tr(rada == Rada.Programy ? "Tu są wszystkie programy. Kliknij" : "Tu są dyski, a na nich Twoje pliki. Kliknij"); }
            else if (rada == Rada.Program) { cel = new Point(W / 2, H / 2); t = Tr("Kliknij nazwę, a program się otworzy. Na razie wróćmy"); lekcjaDalej?.Stop(); lekcjaDalej = Potem1(4500, () => Zrobil(Rada.Program)); }
            else if (rada == Rada.Dysk) { var k = pole.Children.OfType<Kolo>().FirstOrDefault(x => x.R != null); if (k == null) { cel = new Point(W / 2, H / 2); t = Tr("Kliknij dysk albo folder, żeby zajrzeć do środka"); } else { cel = K(k); d = k.D; t = Tr("Kliknij dysk, żeby zajrzeć do środka"); } }
            else if (rada == Rada.Otwarte || rada == Rada.Kosz || rada == Rada.Reka || rada == Rada.Siec) { var k = rada == Rada.Otwarte ? dolny.Otwarte1 : rada == Rada.Siec ? dolny.Siec1 : rada == Rada.Kosz && dziura != null ? null : Nazwany(Tr(rada == Rada.Kosz ? "Kosz" : "Pod ręką")); if (k == null && rada == Rada.Kosz && dziura != null) { cel = K(dziura); d = dziura.D; } else if (k == null) { Zrobil(rada); return; } else cel = N(k); t = Tr(rada == Rada.Otwarte ? "Tu widać, co jest otwarte. Kliknij" : rada == Rada.Kosz ? "Tu trafia to, co usuwasz. Kliknij" : rada == Rada.Reka ? "Głośność, internet i jasność są tutaj. Kliknij" : "Wszystko o internecie jest tutaj. Kliknij"); }
            else if (rada == Rada.Pulpity) { var k = Nazwany(Tr("Dwa pulpity obok siebie")) ?? Nazwany(Tr("Nowy pulpit")); if (k == null) { Zrobil(rada); return; } cel = N(k); t = Tr("Pulpit to osobne miejsce na programy. Tu zrobisz drugi, a potem pokażesz oba obok siebie na jednym ekranie. Każdy pulpit może mieć swoje tło i swoją kulę: wybierz je w Ustawieniach, gdy na nim jesteś. Przełączysz je też klawiszami Ctrl + Windows + strzałka"); }
            else if (rada == Rada.ZarzadcaP) { var k = Nazwany(Tr("Zarządca programów")); if (k == null) { Zrobil(rada); return; } cel = N(k); t = Tr("Tu odinstalujesz niepotrzebne programy. Kliknij, gdy zechcesz"); }
            else if (rada == Rada.Tarcza) { var k = Nazwany(Tr("Tarcza")) as Kolo; if (k == null) { Zrobil(rada); return; } cel = K(k); d = k.D; t = Tr("Tarcza odcina wybrany program od internetu. Kliknij, gdy zechcesz"); }
            else if (rada == Rada.Zegar) { cel = N(dolny.Zegar1); t = Tr("Kliknij godzinę: kalendarz, alarmy, minutnik i stoper. Te same cztery kółka są pod kulą w środku"); }
            else if (rada == Rada.Ustawienia) { var b = Potomne<Button>(this).FirstOrDefault(x => (x.Content as Przewijany)?.Child is TextBlock y && y.Text == Tr("Ustawienia")); if (b == null) return; cel = N(b); t = Tr("Tu wybierzesz tło, ruch planet, kursor i dźwięki"); }
            else { Dymek_(Tr("I to wszystko. Miłego dnia!"), new Point(W / 2, H * 0.12)); return; }
            if (cel == null) return; var c = cel.Value; if (d > 0) Pierscien(c, d + 20);
            // napis tuż przy miejscu, po stronie środka ekranu, żeby nic nie wyszło poza ekran
            double dy = Math.Max(d / 2, 24) + 44; Dymek_(t, new Point(c.X, c.Y + (c.Y > H / 2 ? -dy : dy))); Strzalka(c, new Point(W / 2 + (c.X > W / 2 ? -60 : 60), H * 0.62));
            var p = Przycisk(Tr("Pomiń"), 15, KoniecRad, false); p.Height = 44; p.Background = Kolo.TloDymka; pokazPrzyciski.Children.Add(p); Canvas.SetLeft(p, 24); Canvas.SetBottom(p, Pasek.Wys + 14);
        }

        void Dymek_(string t, Point p)
        {
            var b = new Border { CornerRadius = new CornerRadius(24), Background = Kolo.Mieta, Padding = new Thickness(22, 9, 22, 11), Child = Kolo.T(t, 20, null, Kolo.Ciemny) }; b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var s = b.DesiredSize;
            Canvas.SetLeft(b, Math.Max(10, Math.Min(Ekran.ActualWidth - s.Width - 10, p.X - s.Width / 2))); Canvas.SetTop(b, Math.Max(10, Math.Min(Ekran.ActualHeight - s.Height - 10, p.Y - s.Height / 2))); pokaz.Children.Add(b);
        }
        void Pierscien(Point p, double d)
        {
            var e = new Ellipse { Width = d, Height = d, Stroke = Kolo.Mieta, StrokeThickness = 4, RenderTransformOrigin = new Point(0.5, 0.5) }; Canvas.SetLeft(e, p.X - d / 2); Canvas.SetTop(e, p.Y - d / 2); pokaz.Children.Add(e);
            var s = new ScaleTransform(1, 1); e.RenderTransform = s; var a = new DoubleAnimation(1, 1.05, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        // strzałka podpływa i naciska (fala); pętla 3 s. Zawsze pojedyncze kliknięcie lewym przyciskiem - przeciągania ani skrótów nikt nie musi znać
        void Strzalka(Point cel, Point start)
        {
            const double C = 3.0;
            var f = new Path { Data = new EllipseGeometry(new Point(0, 0), 26, 26), Stroke = Kolo.Mieta, StrokeThickness = 4, Opacity = 0 }; Canvas.SetLeft(f, cel.X); Canvas.SetTop(f, cel.Y); pokaz.Children.Add(f);
            var a = new Path { Data = Geometry.Parse("M0,0 L0,30 L7,23 L12,34 L18,31 L13,21 L23,21 Z"), Fill = Brushes.White, Stroke = Kolo.Ciemny, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round }; Canvas.SetLeft(a, cel.X); Canvas.SetTop(a, cel.Y); pokaz.Children.Add(a);
            var tr = new TranslateTransform(); var sk = new ScaleTransform(1, 1); a.RenderTransform = new TransformGroup { Children = { sk, tr } }; var e = new CubicEase { EasingMode = EasingMode.EaseInOut };
            DoubleAnimationUsingKeyFrames R(params (double t, double v)[] k) { var x = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(C), RepeatBehavior = RepeatBehavior.Forever }; foreach (var z in k) x.KeyFrames.Add(new EasingDoubleKeyFrame(z.v, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(z.t)), e)); return x; }
            tr.BeginAnimation(TranslateTransform.XProperty, R((0, start.X - cel.X), (0.9, 0), (C, 0))); tr.BeginAnimation(TranslateTransform.YProperty, R((0, start.Y - cel.Y), (0.9, 0), (C, 0)));
            var n = R((0, 1), (0.95, 1), (1.1, 0.75), (1.3, 1), (C, 1)); sk.BeginAnimation(ScaleTransform.ScaleXProperty, n); sk.BeginAnimation(ScaleTransform.ScaleYProperty, n);
            a.BeginAnimation(OpacityProperty, R((0, 0), (0.25, 1), (2.7, 1), (C, 0)));
            var fs = new ScaleTransform(0.4, 0.4); f.RenderTransform = fs; var fa = R((0, 0.4), (1.05, 0.4), (1.7, 1.7), (C, 1.7)); fs.BeginAnimation(ScaleTransform.ScaleXProperty, fa); fs.BeginAnimation(ScaleTransform.ScaleYProperty, fa); f.BeginAnimation(OpacityProperty, R((0, 0), (1.04, 0), (1.1, 1), (1.7, 0), (C, 0)));
        }
    }
}
