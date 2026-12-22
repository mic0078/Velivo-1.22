using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Velivo;
using VelivoSaveVault;
using static VelivoSaveVault.K;

namespace VelivoGamingMachine
{
    // makieta: dokumentacja/makieta-kontroler.html
    sealed class KontrolerOkno
    {
        const string IkPad = "M7,8 H17 A5,5 0 0 1 21.6,15 L20.8,17 A2.2,2.2 0 0 1 17,17.5 L15.5,15 H8.5 L7,17.5 A2.2,2.2 0 0 1 3.2,17 L2.4,15 A5,5 0 0 1 7,8 Z M8,10 V13 M6.5,11.5 H9.5";
        static readonly Brush[] Kolory = { B(0x7C, 0x3A, 0xED), B(0x15, 0x80, 0x3D), B(0xB4, 0x53, 0x09), B(0xB4, 0x45, 0x7A), B(0x0E, 0x74, 0x90), B(0xA1, 0x62, 0x07) };
        readonly Kontroler kon = new Kontroler(); Rama rama; Window win; Zakladka zak; ProfilKontrolera prof; string przycisk = "ButtonA"; readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; bool wczytuje;
        static string NazwaPrzycisku(string p) => p == "ButtonLB" ? "LB" : p == "ButtonRB" ? "RB" : p == "LeftTrigger" ? "LT" : p == "RightTrigger" ? "RT" : p == "ButtonLStick" ? Tr("Lewa gałka – klik") : p == "ButtonRStick" ? Tr("Prawa gałka – klik") : p == "ButtonStart" ? "Menu" : p == "ButtonBack" ? Tr("Widok") : p == "DPadUp" ? Tr("Krzyżak w górę") : p == "DPadDown" ? Tr("Krzyżak w dół") : p == "DPadLeft" ? Tr("Krzyżak w lewo") : p == "DPadRight" ? Tr("Krzyżak w prawo") : p.Substring(6);
        static readonly string[] NazwyGalek = { Tr("Nic nie rób"), Tr("Kursor myszy"), Tr("Przewijanie"), "W A S D", Tr("Strzałki"), Tr("Kamera myszą") };
        static string Galka(string id) => NazwyGalek[Math.Max(0, Array.IndexOf(ProfilKontrolera.Galki, id))];

        internal void Podlacz(Rama r)
        {
            rama = r; win = r.Win; prof = kon.Teraz; zak = r.Zakladka(Tr("Kontroler"), IkPad, Widok(), Stopka2(), () => { Podglad(); Odswiez(); }); var m = r.MenuCzesci(); var st = Rama.Pozycja(m, "", null); st.Enabled = false; Rama.Linia(m); var mWl = Rama.Pozycja(m, Tr("Kontroler włączony"), () => kon.Wlacz(!kon.Wlaczony)); Rama.Pozycja(m, Tr("Otwórz"), () => { r.Pokaz(); zak.Pokaz(); });
            r.OtwieraMenu += () => { st.Text = Stan().t; mWl.Checked = kon.Wlaczony; }; r.Rusza += kon.Rusza; r.Konczy += zostaw => kon.Stop(); r.Pokazane += Podglad; win.IsVisibleChanged += (s, e) => Podglad(); win.StateChanged += (s, e) => Podglad(); win.Activated += (s, e) => Podglad(); win.Deactivated += (s, e) => Podglad(); win.PreviewKeyDown += Klawisz;
            kon.Zmiana += () => r.Watek.BeginInvoke(new Action(Odswiez)); kon.Dziennik += (t, zle) => r.Dziennik(t, zle ? Hot : Fg); kon.Powiadom += t => r.Watek.BeginInvoke(new Action(() => r.Tray.ShowBalloonTip(8000, Tr("Kontroler"), t, System.Windows.Forms.ToolTipIcon.Info)));
            zegar.Tick += (s, e) => { if (!zak.Widac) Podglad(); else NaZywo(); };
        }
        // pad jest czytany dla rysunku tylko wtedy, gdy widać tę zakładkę; w tym oknie przyciski się podświetlają, a nie klikają
        void Podglad() { bool widac = zak != null && zak.Widac && win.IsVisible && win.WindowState != WindowState.Minimized; kon.Wycisz = widac && win.IsActive; if (widac == kon.Podglad) return; kon.UstawPodglad(widac); if (widac) zegar.Start(); else { zegar.Stop(); Przypisuj(false); } }

        // ---------- układ ----------
        TextBlock stanT, stanD, bat, nazwaP, hintT; Border pasek, kolo, znakPada; Ellipse kropkaPada, srodekPada; Button bStan, bPropozycja, bKlawisz, bUsun, bNazwa, bKopiuj; StackPanel lista; UIElement wPrz, wGal, pPrz, pGal; RadioButton rPrz, rGal; readonly Dictionary<string, (Border b, TextBlock t)> etykiety = new Dictionary<string, (Border, TextBlock)>(); readonly Dictionary<string, Shape> ksztalty = new Dictionary<string, Shape>(); readonly Button[] pola = new Button[3]; UIElement poleDlugie, poleLB; StackPanel krzyz; readonly RadioButton[] rKrz = new RadioButton[4]; TextBlock lbOpis;
        Suwak[] suwaki; Button bLewa, bPrawa; CheckBox cOdwroc, cSpusty, cAktywny, cZnane; TextBlock aktT; Ellipse[] kropki = new Ellipse[2], strefy = new Ellipse[2]; TextBlock kalib; Button bKalib;
        UIElement Widok()
        {
            stanT = Linijka("", 16, Fg, FontWeights.SemiBold); stanD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(stanT); st.Children.Add(stanD); kolo = Kolo(IkPad, Turkus); bat = T("", 13.5, Fg, FontWeights.SemiBold); kropkaPada = new Ellipse { Width = 10, Height = 10, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center }; var zp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; zp.Children.Add(kropkaPada); zp.Children.Add(bat); znakPada = new Border { CornerRadius = new CornerRadius(15), Height = 30, Padding = new Thickness(12, 0, 13, 1), Margin = new Thickness(0, 0, 12, 0), BorderThickness = new Thickness(1), Child = zp }; znakPada.ToolTip = Tr("Tylko połączenie z komputerem. Czy pad steruje, mówi napis obok."); bStan = WPrawo(Btn("", () => kon.Wlacz(!kon.Wlaczony))); bStan.Margin = new Thickness(0); bPropozycja = WPrawo(Btn(Tr("Dodaj grę"), ZPropozycji, false, true));
            var pd = new DockPanel(); pd.Children.Add(bStan); pd.Children.Add(bPropozycja); pd.Children.Add(WPrawo(znakPada)); pd.Children.Add(kolo); pd.Children.Add(st); pasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            var lewa = Siatka(32, -1, 80); Dodaj(lewa, T(Tr("Gry z kontrolerem"), 16, Fg, FontWeights.SemiBold), 0); lista = new StackPanel(); Dodaj(lewa, Przewijane(lista), 1); var dol = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; dol.Children.Add(Rozwijany(Tr("Dodaj grę…"), new[] { Tr("Z uruchomionych teraz"), Tr("Wskaż plik .exe"), Tr("Lista znanych gier") }, i => { if (i == 0) DodajUruchomiony(); else if (i == 1) DodajPlik(); else Znane(); })); dol.Children.Add(Rozwijany(Tr("Gotowy zestaw…"), new[] { Tr("Pulpit i internet"), Tr("Gra na klawiaturę i mysz"), Tr("Filmy i muzyka"), Tr("Gra na samą mysz") }, Zestaw)); Dodaj(lewa, dol, 2);
            var sr = Siatka(42, -1); var seg = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top }; RadioButton Pig(string t) { var x = new RadioButton { GroupName = "kontroler-czesc", Cursor = Cursors.Hand, Height = 30, Margin = new Thickness(0, 0, 8, 0), Content = T(t, 13.5, Fg, FontWeights.SemiBold), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 15, new Thickness(14, 0, 14, 1), HorizontalAlignment.Center, Wybrane, Jasna) }; seg.Children.Add(x); return x; }
            rPrz = Pig(Tr("Przyciski")); rGal = Pig(Tr("Gałki i czułość")); Dodaj(sr, seg, 0); wPrz = RysunekPada(); wGal = Czulosc(); Dodaj(sr, wPrz, 1); Dodaj(sr, wGal, 1); var pr = new Grid(); pPrz = Wybrany(); pGal = Sprawdz(); pr.Children.Add(pPrz); pr.Children.Add(pGal);
            void Czesc() { bool p = rPrz.IsChecked == true; wPrz.Visibility = pPrz.Visibility = p ? Visibility.Visible : Visibility.Collapsed; wGal.Visibility = pGal.Visibility = p ? Visibility.Collapsed : Visibility.Visible; if (!p) Przypisuj(false); } rPrz.Checked += (s, e) => Czesc(); rGal.Checked += (s, e) => Czesc(); rPrz.IsChecked = true;
            var d = new Grid { Margin = new Thickness(18, 0, 18, 0) }; foreach (var w in new[] { 226.0, 12, -1, 12, 258 }) d.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); Dodaj(d, Karta(lewa), 0); Dodaj(d, Karta(sr), 0, 2); Dodaj(d, Karta(pr), 0, 4); var g = Siatka(71, -1); Dodaj(g, pasek, 0); Dodaj(g, d, 1); return g;
        }
        static Button Rozwijany(string t, string[] l, Action<int> a) { Button b = null; b = VelivoSaveVault.K.Lista(l, 0, i => { ((TextBlock)b.Content).Text = t + " ▾"; a(i); }); ((TextBlock)b.Content).Text = t + " ▾"; ((TextBlock)b.Content).FontSize = 13; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 6, 0, 0); return b; }
        UIElement Stopka2()
        {
            var d = Stopka(); d.LastChildFill = false; cAktywny = Ptaszek(aktT = T("", 15, Fg, FontWeights.SemiBold), true, on => { prof.Aktywny = on; kon.Zapisz(); Odswiez(); }); cZnane = Ptaszek(T(Tr("Rozpoznawaj znane gry"), 15, Fg, FontWeights.SemiBold), true, on => { kon.Rozpoznawaj = on; kon.Zapisz(); }); cZnane.ToolTip = Tr("Znaną grę bez obsługi pada program sam dopisze do listy, gdy ją uruchomisz."); foreach (var c in new[] { cAktywny, cZnane }) { c.Height = 32; c.Margin = new Thickness(0, 0, 14, 0); d.Children.Add(c); }
            bUsun = WPrawo(Btn(Tr("Usuń z listy"), Usun)); bUsun.Margin = new Thickness(0); bKopiuj = WPrawo(Btn(Tr("Skopiuj z „Poza grami”"), () => { if (Pytaj(Tr("Skopiować ustawienia z „Poza grami”?"), Tr("Obecne ustawienia zostaną zastąpione: ") + prof.Nazwa, Tr("Skopiuj"))) Podmien(kon.Profile[0].Kopia(prof.Nazwa, prof.Exe)); })); bNazwa = WPrawo(Btn(Tr("Zmień nazwę"), ZmienNazwe)); d.Children.Add(bUsun); d.Children.Add(bKopiuj); d.Children.Add(bNazwa); return d;
        }

        // ---------- rysunek pada ----------
        UIElement RysunekPada()
        {
            var c = new Canvas { Width = 560, Height = 336 }; Brush kon2 = Dim, linia = B(0x8F, 0x9A, 0xC4), srodek = VelivoTlo.K(0xFF, 0x0C, 0x12, 0x24);
            Path Sc(string d, Brush w, double gr = 1.6, Brush k = null) { var p = new Path { Data = Geometry.Parse(d), Stroke = k ?? kon2, StrokeThickness = gr, Fill = w, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; c.Children.Add(p); return p; }
            Shape Kol(double x, double y, double r, Brush w, Brush k, double gr = 1.6) { var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = w, Stroke = k, StrokeThickness = gr }; Canvas.SetLeft(e, x - r); Canvas.SetTop(e, y - r); c.Children.Add(e); return e; }
            var spodL = Sc("M186,84 C196,76 210,72 226,72", null, 9, linia); var spodR = Sc("M374,84 C364,76 350,72 334,72", null, 9, linia); ksztalty["LeftTrigger"] = spodL; ksztalty["RightTrigger"] = spodR;
            Sc("M196,98 C220,86 340,86 364,98 C408,100 424,194 420,240 C416,272 384,266 362,230 L198,230 C176,266 144,272 140,240 C136,194 152,100 196,98 Z", VelivoTlo.K(0x18, 0xFF, 0xFF, 0xFF)); ksztalty["ButtonLB"] = Sc("M184,96 q24,-14 62,-11", null, 6, kon2); ksztalty["ButtonRB"] = Sc("M376,96 q-24,-14 -62,-11", null, 6, kon2);
            ksztalty["ButtonLStick"] = Kol(196, 142, 21, srodek, Fg); Kol(196, 142, 11, null, Fg); ksztalty["ButtonRStick"] = Kol(318, 192, 21, srodek, Fg); Kol(318, 192, 11, null, Fg);
            ksztalty["DPadUp"] = Sc("M246,166 h12 v14 h-12 z", srodek, 1.6, Fg); ksztalty["DPadDown"] = Sc("M246,192 h12 v14 h-12 z", srodek, 1.6, Fg); ksztalty["DPadLeft"] = Sc("M232,180 h14 v12 h-14 z", srodek, 1.6, Fg); ksztalty["DPadRight"] = Sc("M258,180 h14 v12 h-14 z", srodek, 1.6, Fg);
            ksztalty["ButtonBack"] = Kol(258, 142, 6, srodek, Fg); ksztalty["ButtonStart"] = Kol(302, 142, 6, srodek, Fg); srodekPada = (Ellipse)Kol(280, 118, 10, VelivoTlo.K(0x40, 0xFF, 0xFF, 0xFF), kon2);
            foreach (var x in new[] { ("A", 362, 164, B(0x4A, 0xDE, 0x80)), ("B", 384, 142, B(0xF8, 0x71, 0x71)), ("X", 340, 142, B(0x38, 0xBD, 0xF8)), ("Y", 362, 120, B(0xFA, 0xCC, 0x15)) }) { ksztalty["Button" + x.Item1] = Kol(x.Item2, x.Item3, 12, srodek, x.Item4, 2.5); var t = T(x.Item1, 12, x.Item4, FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; var lit = new Grid { Width = 24, Height = 24, IsHitTestVisible = false }; lit.Children.Add(t); Canvas.SetLeft(lit, x.Item2 - 12); Canvas.SetTop(lit, x.Item3 - 12); c.Children.Add(lit); }
            void Et(string id, string nazwa, double x, double y, double x2, double y2, Action a = null, int zaczep = 0)
            {   // zaczep kreski: 0 z boku, 1 od dołu, -1 od góry
                bool lewo = x < 200; double kx = zaczep != 0 ? x + 65 : lewo ? x + 130 : x, ky = zaczep == 1 ? y + 38 : zaczep == -1 ? y : y + 19; c.Children.Add(new System.Windows.Shapes.Line { X1 = kx, Y1 = ky, X2 = x2, Y2 = y2, Stroke = linia, StrokeThickness = 1.2, IsHitTestVisible = false });
                var g = Linijka(nazwa, 11.5, Dim); var t = Linijka("", 12.5, Fg, FontWeights.SemiBold); var sp = new StackPanel(); sp.Children.Add(g); sp.Children.Add(t); var b = new Border { Width = 130, Height = 38, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), Padding = new Thickness(8, 2, 8, 2), Child = sp, Cursor = Cursors.Hand }; b.MouseLeftButtonDown += (s, e) => { if (a != null) a(); else Wybierz(id); }; b.MouseEnter += (s, e) => { if (przycisk != id) b.Background = Najechane; }; b.MouseLeave += (s, e) => Etykieta(id); Canvas.SetLeft(b, x); Canvas.SetTop(b, y); c.Children.Add(b); etykiety[id] = (b, t);
            }
            Et("LeftTrigger", "LT", 0, 0, 200, 74); Et("ButtonLB", "LB", 0, 48, 188, 93); Et("LewaGalka", Tr("Lewa gałka"), 0, 98, 174, 142, () => rGal.IsChecked = true); Et("ButtonLStick", Tr("Lewa gałka – klik"), 0, 146, 178, 150); Et("Krzyzak", Tr("Krzyżak"), 0, 194, 232, 188, () => Wybierz(przycisk.StartsWith("DPad") ? przycisk : "DPadUp"));
            Et("RightTrigger", "RT", 430, 0, 360, 74); Et("ButtonRB", "RB", 430, 48, 372, 93); Et("ButtonY", "Y", 430, 98, 374, 120); Et("ButtonB", "B", 430, 146, 396, 142); Et("ButtonA", "A", 430, 194, 374, 166); Et("PrawaGalka", Tr("Prawa gałka"), 430, 242, 338, 198, () => rGal.IsChecked = true);
            Et("ButtonBack", Tr("Widok"), 144, 0, 257, 136, null, 1); Et("ButtonStart", "Menu", 286, 0, 303, 136, null, 1); Et("ButtonRStick", Tr("Prawa gałka – klik"), 144, 282, 312, 212, null, -1); Et("ButtonX", "X", 286, 282, 342, 154, null, -1);
            var g2 = Siatka(-1, 22); Dodaj(g2, new Viewbox { Stretch = Stretch.Uniform, Child = c }, 0); hintT = T(Tr("Wciśnij przycisk na padzie, a sam się tu zaznaczy."), 12.5, Dim); hintT.HorizontalAlignment = HorizontalAlignment.Center; hintT.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g2, hintT, 1); return g2;
        }
        void Etykieta(string id) { bool on = id == przycisk || id == "Krzyzak" && przycisk.StartsWith("DPad"); var b = etykiety[id].b; b.Background = on ? Wybrane : VelivoTlo.K(0x14, 0xFF, 0xFF, 0xFF); b.BorderBrush = on ? Jasna : VelivoTlo.K(0x2B, 0xFF, 0xFF, 0xFF); }

        // ---------- wybrany przycisk ----------
        UIElement Wybrany()
        {
            var g = Siatka(34, 38, -1, 44); nazwaP = Linijka("", 17, Fg, FontWeights.SemiBold); Dodaj(g, nazwaP, 0); krzyz = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top }; var kr = new[] { "DPadUp", "DPadDown", "DPadLeft", "DPadRight" }; var zn = new[] { "M12,19 V5 M6,11 L12,5 L18,11", "M12,5 V19 M6,13 L12,19 L18,13", "M19,12 H5 M11,6 L5,12 L11,18", "M5,12 H19 M13,6 L19,12 L13,18" };
            for (int i = 0; i < 4; i++) { int n = i; rKrz[i] = new RadioButton { GroupName = "krzyzak", Cursor = Cursors.Hand, Width = 42, Height = 30, Margin = new Thickness(0, 0, 7, 0), Content = Ikona(zn[i], 15), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 10, new Thickness(8, 0, 8, 0), HorizontalAlignment.Center, Wybrane, Jasna) }; rKrz[i].Checked += (s, e) => { if (!wczytuje) Wybierz(kr[n]); }; krzyz.Children.Add(rKrz[i]); } Dodaj(g, krzyz, 1);
            var sp = new StackPanel(); UIElement Pole(int nr, string t, string pod) { var x = new StackPanel { Margin = new Thickness(0, 0, 0, 10) }; var o = T(t, 13, Dim); o.Margin = new Thickness(0, 0, 0, 4); x.Children.Add(o); var b = Btn("", () => WybierzAkcje(nr)); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0); ((TextBlock)b.Content).TextTrimming = TextTrimming.CharacterEllipsis; ((TextBlock)b.Content).TextWrapping = TextWrapping.NoWrap; b.ToolTip = pod; pola[nr] = b; x.Children.Add(b); sp.Children.Add(x); return x; }
            Pole(0, Tr("Naciśnięcie"), Tr("Krótkie naciśnięcie przycisku.")); poleDlugie = Pole(1, Tr("Przytrzymanie"), Tr("Gdy przytrzymasz przycisk dłużej niż 0,4 sekundy.")); poleLB = Pole(2, Tr("Razem z LB"), Tr("Gdy trzymasz LB i naciśniesz ten przycisk.")); lbOpis = T(Tr("LB włącza drugi zestaw. Sam działa po puszczeniu, jeśli nic z nim nie naciśniesz."), 12.5, Dim); sp.Children.Add(lbOpis); Dodaj(g, sp, 2);
            bKlawisz = Btn("", () => Przypisuj(!przypisuje), false, true); bKlawisz.HorizontalAlignment = HorizontalAlignment.Stretch; bKlawisz.Margin = new Thickness(0); bKlawisz.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, bKlawisz, 3); return g;
        }
        // na rysunku bez skrótu w nawiasie; pełna nazwa jest w podpowiedzi i po prawej
        static string Krotko(string id) { var a = Akcje.Znajdz(id); if (a.Mysz > 0 && a.Mysz < 4) return a.Mysz == 1 ? Tr("Lewy klik") : a.Mysz == 2 ? Tr("Prawy klik") : Tr("Środkowy klik"); int i = a.Nazwa.IndexOf(" ("); return i > 0 ? a.Nazwa.Substring(0, i) : a.Nazwa; }
        void Wybierz(string id) { przycisk = id; Przypisuj(false); foreach (var k in etykiety.Keys) Etykieta(k); Pokaz(); }
        void Pokaz()
        {
            wczytuje = true; nazwaP.Text = Tr("Przycisk ") + NazwaPrzycisku(przycisk); if (przycisk.StartsWith("DPad")) nazwaP.Text = NazwaPrzycisku(przycisk); krzyz.Visibility = przycisk.StartsWith("DPad") ? Visibility.Visible : Visibility.Collapsed; Grid.SetRow(krzyz, 1); ((Grid)nazwaP.Parent).RowDefinitions[1].Height = new GridLength(przycisk.StartsWith("DPad") ? 38 : 0); int kr = Array.IndexOf(new[] { "DPadUp", "DPadDown", "DPadLeft", "DPadRight" }, przycisk); if (kr >= 0) rKrz[kr].IsChecked = true;
            for (int i = 0; i < 3; i++) ((TextBlock)pola[i].Content).Text = Akcje.Znajdz(prof.Akcja(przycisk, i)).Nazwa; bool lb = przycisk == "ButtonLB"; poleLB.Visibility = lb ? Visibility.Collapsed : Visibility.Visible; poleDlugie.Visibility = lb && prof.DrugiZestaw ? Visibility.Collapsed : Visibility.Visible; lbOpis.Visibility = lb && prof.DrugiZestaw ? Visibility.Visible : Visibility.Collapsed; ((TextBlock)bKlawisz.Content).Text = przypisuje ? Tr("Naciśnij klawisz na klawiaturze…") : Tr("Przypisz klawiszem");
            foreach (var p in ProfilKontrolera.Przyciski) if (etykiety.TryGetValue(p, out var e)) { var l = new[] { 1, 2 }.Where(i => prof.Akcja(p, i) != Akcje.Brak).Select(i => (i == 1 ? Tr("Przytrzymanie") : "LB + " + NazwaPrzycisku(p)) + ": " + Akcje.Znajdz(prof.Akcja(p, i)).Nazwa); e.t.Text = Krotko(prof.Akcja(p)) + (l.Any() ? "  +" + l.Count() : ""); e.b.ToolTip = string.Join("\n", new[] { NazwaPrzycisku(p) + ": " + Akcje.Znajdz(prof.Akcja(p)).Nazwa }.Concat(l)); }
            etykiety["LewaGalka"].t.Text = Galka(prof.Lewa); etykiety["PrawaGalka"].t.Text = Galka(prof.Prawa); var d = new[] { "DPadUp", "DPadDown", "DPadLeft", "DPadRight" }.Select(x => Akcje.Znajdz(prof.Akcja(x)).Nazwa).ToArray(); etykiety["Krzyzak"].t.Text = string.Join(", ", d.Distinct()); etykiety["Krzyzak"].b.ToolTip = string.Join("\n", d); wczytuje = false;
        }
        void Ustaw(int jak, string id) { prof.Ustaw(przycisk, jak, id); kon.Zapisz(); Pokaz(); }

        // przypisanie: przycisk na padzie wybiera miejsce, klawisz na klawiaturze - czynność
        bool przypisuje; DateTime przypisujeDo;
        void Przypisuj(bool on) { if (przypisuje == on) return; przypisuje = on; przypisujeDo = DateTime.UtcNow.AddSeconds(12); Pokaz(); }
        static string ZKlawisza(KeyEventArgs e) { int vk = KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key); return Akcje.Lista.FirstOrDefault(a => a.Klawisze.Length == 1 && a.Klawisze[0] == vk && (a.Id.StartsWith("Key_") || a.Id.Length < 10))?.Id; }
        void Klawisz(object s, KeyEventArgs e) { if (!przypisuje || !zak.Widac || e.IsRepeat) return; e.Handled = true; var id = ZKlawisza(e); if (id == null) return; Przypisuj(false); Ustaw(0, id); }
        void WybierzAkcje(int jak)
        {
            Przypisuj(false); string w = prof.Akcja(przycisk, jak); var grupy = Akcje.Lista.Select(a => a.Grupa).Distinct().ToList(); var g = Siatka(44, 40, -1); var op = T(Tr("Wybierz z listy albo po prostu naciśnij klawisz na klawiaturze."), 14, Dim); Dodaj(g, op, 0); var pig = new WrapPanel(); var lst = new StackPanel(); var przew = Przewijane(lst); TextBlock teraz = T("", 15, Ok, FontWeights.SemiBold); teraz.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, teraz, 0); Dodaj(g, pig, 1); Dodaj(g, przew, 2);
            void Napisz() => teraz.Text = Tr("Wybrane: ") + Akcje.Znajdz(w).Nazwa; var rb = new List<RadioButton>();
            void Grupa(string gr) { lst.Children.Clear(); var dwie = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; foreach (var a in Akcje.Lista.Where(a => a.Grupa == gr)) { var y = a; var k = Kropka("czynnosc", a.Nazwa, null, () => { w = y.Id; Napisz(); }); k.IsChecked = a.Id == w; dwie.Children.Add(k); } lst.Children.Add(dwie); przew.ScrollToTop(); }
            foreach (var gr in grupy) { var y = gr; var x = new RadioButton { GroupName = "grupa-czynnosci", Cursor = Cursors.Hand, Height = 29, Margin = new Thickness(0, 0, 6, 6), Content = T(gr, 13, Fg, FontWeights.SemiBold), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 14, new Thickness(11, 0, 11, 1), HorizontalAlignment.Center, Wybrane, Jasna) }; x.Checked += (s, e) => Grupa(y); rb.Add(x); pig.Children.Add(x); }
            rb[Math.Max(0, grupy.IndexOf(Akcje.Znajdz(w).Grupa))].IsChecked = true; Napisz(); g.Loaded += (s, e) => { var o = Window.GetWindow(g); o.PreviewKeyDown += (a, k) => { k.Handled = true; if (k.IsRepeat) return; var id = ZKlawisza(k); if (id == null) return; w = id; var gr = grupy.IndexOf(Akcje.Znajdz(id).Grupa); if (rb[gr].IsChecked == true) Grupa(grupy[gr]); else rb[gr].IsChecked = true; Napisz(); }; };
            if (Okienko(win, rama.Nazwa, NazwaPrzycisku(przycisk) + " – " + (jak == 0 ? Tr("Naciśnięcie") : jak == 1 ? Tr("Przytrzymanie") : Tr("Razem z LB")), g, 900, 560, (Tr("Anuluj"), 0, false, false), (Tr("Nic nie rób"), 2, false, false), (Tr("Przypisz"), 1, true, false)) is int r && r > 0) Ustaw(jak, r == 2 ? Akcje.Brak : w);
        }

        // ---------- gałki i czułość ----------
        UIElement Czulosc()
        {
            suwaki = new[] { new Suwak(Tr("Szybkość kursora"), 1, 30, 1, v => prof.Kursor = v), new Suwak(Tr("Szybkość przewijania"), 100, 1000, 50, v => prof.Przewijanie = v), new Suwak(Tr("Szybkość kamery"), 1, 50, 1, v => prof.Kamera = v), new Suwak(Tr("Martwa strefa gałek"), 1000, 20000, 500, v => { prof.Martwa = v; Strefa(); }) }; var sp = new StackPanel(); foreach (var s in suwaki) { s.Koniec += kon.Zapisz; sp.Children.Add(s); }
            var dw = new Grid { Margin = new Thickness(0, 8, 0, 6) }; dw.ColumnDefinitions.Add(new ColumnDefinition()); dw.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); dw.ColumnDefinitions.Add(new ColumnDefinition());
            Button Rola(string t, int kol, Action<string> a) { var x = new StackPanel(); var o = T(t, 13, Dim); o.Margin = new Thickness(0, 0, 0, 4); x.Children.Add(o); var b = VelivoSaveVault.K.Lista(NazwyGalek, 0, i => { a(ProfilKontrolera.Galki[i]); kon.Zapisz(); Pokaz(); }); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0); x.Children.Add(b); Dodaj(dw, x, 0, kol); return b; }
            bLewa = Rola(Tr("Lewa gałka"), 0, v => prof.Lewa = v); bPrawa = Rola(Tr("Prawa gałka"), 2, v => prof.Prawa = v); sp.Children.Add(dw);
            cOdwroc = Ptaszek(T(Tr("Odwróć kamerę góra / dół"), 14.5), false, on => { prof.OdwrocKamere = on; kon.Zapisz(); }); cSpusty = Ptaszek(T(Tr("Wolny spust zmienia szybkość kursora: LT szybciej, RT wolniej"), 14.5), true, on => { prof.Spusty = on; kon.Zapisz(); }); foreach (var c in new[] { cOdwroc, cSpusty }) { c.Height = 34; sp.Children.Add(c); } return sp;
        }
        UIElement Sprawdz()
        {
            var g = Siatka(34, 120, -1, 44); Dodaj(g, T(Tr("Sprawdź gałki"), 17, Fg, FontWeights.SemiBold), 0); var dw = new Grid(); dw.ColumnDefinitions.Add(new ColumnDefinition()); dw.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 2; i++) { var c = new Canvas { Width = 104, Height = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; c.Children.Add(new Ellipse { Width = 104, Height = 104, Fill = VelivoTlo.K(0xFF, 0x0C, 0x12, 0x24), Stroke = B(0x8F, 0x9A, 0xC4), StrokeThickness = 1.6 }); strefy[i] = new Ellipse { Stroke = Warn, StrokeThickness = 1.6, StrokeDashArray = new DoubleCollection { 2, 2 } }; c.Children.Add(strefy[i]); kropki[i] = new Ellipse { Width = 12, Height = 12, Fill = Turkus }; c.Children.Add(kropki[i]); Dodaj(dw, c, 0, i); } Dodaj(g, dw, 1);
            var op = new StackPanel(); kalib = T("", 13.5, Dim); op.Children.Add(kalib); var o2 = T(Tr("Żółty okrąg to martwa strefa. Kropka w środku nie rusza kursorem."), 12.5, Dim); o2.Margin = new Thickness(0, 10, 0, 0); op.Children.Add(o2); Dodaj(g, op, 2); kalib.Text = Tr("Puść obie gałki i kliknij. Program zmierzy, czy same nie uciekają, i dobierze martwą strefę.");
            bKalib = Btn(Tr("Dopasuj do mojego pada"), () => { if (!kon.Podlaczony) { kalib.Text = Tr("Najpierw podłącz pada."); return; } pomiarDo = DateTime.UtcNow.AddSeconds(2.5); pomiarMax = 0; bKalib.IsEnabled = false; kalib.Text = Tr("Mierzę, nie dotykaj gałek…"); }, false, true); bKalib.HorizontalAlignment = HorizontalAlignment.Stretch; bKalib.VerticalAlignment = VerticalAlignment.Bottom; bKalib.Margin = new Thickness(0); Dodaj(g, bKalib, 3); return g;
        }
        void Strefa() { double d = 104.0 * prof.Martwa / 32767; foreach (var s in strefy) { s.Width = s.Height = d; Canvas.SetLeft(s, 52 - d / 2); Canvas.SetTop(s, 52 - d / 2); } }
        DateTime pomiarDo; double pomiarMax;
        // największe odchylenie puszczonych gałek + zapas; duże odchylenie = ktoś ruszał gałką albo pad jest zepsuty, wtedy nic nie zmieniam
        internal static int DobierzStrefe(double odchylenie) => odchylenie > 16000 ? -1 : (int)Math.Max(2000, Math.Ceiling((odchylenie * 1.25 + 800) / 500) * 500);
        void Pomiar(StanPada s)
        {
            if (pomiarDo == DateTime.MinValue) return; if (!kon.Podlaczony) { pomiarDo = DateTime.MinValue; bKalib.IsEnabled = true; kalib.Text = Tr("Najpierw podłącz pada."); return; } pomiarMax = Math.Max(pomiarMax, Math.Max(Math.Max(Math.Abs((double)s.LX), Math.Abs((double)s.LY)), Math.Max(Math.Abs((double)s.RX), Math.Abs((double)s.RY)))); if (DateTime.UtcNow < pomiarDo) return; pomiarDo = DateTime.MinValue; bKalib.IsEnabled = true; int m = DobierzStrefe(pomiarMax);
            if (m < 0) { kalib.Text = Tr("Gałka była mocno wychylona. Puść obie i spróbuj jeszcze raz."); return; } foreach (var p in kon.Lista()) p.Martwa = m; kon.Zapisz(); Suwaki(); kalib.Text = Tr("Gotowe. Gałki uciekają najwyżej o ") + (int)(100 * pomiarMax / 32767) + Tr("%, martwa strefa: ") + m + Tr(" (we wszystkich grach).");
        }
        void Suwaki() { suwaki[0].Ustaw(prof.Kursor); suwaki[1].Ustaw(prof.Przewijanie); suwaki[2].Ustaw(prof.Kamera); suwaki[3].Ustaw(prof.Martwa); Strefa(); }

        // ---------- na żywo: podświetlenie wciśniętych, wybór przycisku padem, gałki ----------
        readonly bool[] byl = new bool[16];
        void NaZywo()
        {
            if (przypisuje && DateTime.UtcNow > przypisujeDo) Przypisuj(false); var s = kon.Ostatni[0]; var l = ProfilKontrolera.Przyciski;
            for (int i = 0; i < 16; i++) { bool on = Kontroler.Wcisniety(s, i); if (on == byl[i]) continue; byl[i] = on; var k = ksztalty[l[i]]; if (on) { k.Tag = new[] { k.Fill, k.Stroke }; if (k.Fill == null) k.Stroke = Jasna; else k.Fill = i < 4 ? k.Stroke : Turkus; if (win.IsActive && wPrz.Visibility == Visibility.Visible && l[i] != przycisk) Wybierz(l[i]); } else if (k.Tag is Brush[] b) { k.Fill = b[0]; k.Stroke = b[1]; } }
            if (pGal.Visibility != Visibility.Visible) return; void Kr(int i, short x, short y) { Canvas.SetLeft(kropki[i], 46 + 46.0 * x / 32767); Canvas.SetTop(kropki[i], 46 - 46.0 * y / 32767); } Kr(0, s.LX, s.LY); Kr(1, s.RX, s.RY); Pomiar(s);
        }

        // ---------- stan i profile ----------
        (string t, string d, int k) Stan()
        {
            var p = kon.Teraz; int ile = kon.Lista().Count(x => x.Exe != "" && x.Aktywny); if (kon.Propozycja != null) return (Tr("Gra spoza listy: ") + System.IO.Path.GetFileNameWithoutExtension(kon.Propozycja), Tr("Dodać ją do gier z kontrolerem? Bez tego kontroler w niej nie działa."), 2);
            if (!kon.Wlaczony) return (Tr("Sterowanie padem jest wyłączone"), Tr("Po włączeniu działa tylko w grach z listy. Gier na liście: ") + ile, 0); if (!kon.Podlaczony) return (Tr("Nie widzę pada"), Tr("Podłącz go kablem albo przez Bluetooth. Działają pady Xbox i zgodne z nimi."), 2);
            if (p.Aktywny) return (Tr("Pad steruje: ") + p.Nazwa, kon.Wycisz ? Tr("W tym oknie przyciski tylko się podświetlają.") : p.Sama ? Tr("Ta gra sama też obsługuje pada. Gdy działa podwójnie, wyłącz ją na liście.") : p.Exe == "" ? Tr("Włączyłeś go także poza grami.") : Tr("Ta gra jest na Twojej liście."), 1);
            if (p.Exe != "") return (p.Nazwa + Tr(": kontroler się nie wtrąca"), Tr("Wyłączyłeś go w tej grze."), 0); return ile == 0 ? (Tr("Dodaj grę, w której chcesz używać pada"), kon.Rozpoznawaj ? Tr("Kontroler działa tylko w grach z listy. Znane gry dopisze sam.") : Tr("Kontroler działa tylko w grach, które sam wybierzesz."), 0) : (Tr("Kontroler czeka na grę z listy"), Tr("Teraz nic nie robi. Gier na liście: ") + ile, 0);
        }
        void Odswiez()
        {
            if (lista == null || cAktywny == null) return; var l = kon.Lista(); if (!l.Contains(prof)) prof = l[0]; wczytuje = true; var s = Stan(); stanT.Text = s.t; Napis(stanD, s.d); ((TextBlock)bStan.Content).Text = kon.Wlaczony ? Tr("Wyłącz") : Tr("Włącz sterowanie"); bPropozycja.Visibility = kon.Propozycja != null ? Visibility.Visible : Visibility.Collapsed;
            // połączenie pada widać zawsze, także przy wyłączonym sterowaniu; zielony środek na rysunku znaczy to samo
            bool jest = kon.Podlaczony; int b = jest ? kon.Bateria : -1; bat.Text = !jest ? Tr("Brak pada") : Tr("Pad podłączony") + (b < 0 ? "" : " · " + (b == 4 ? Tr("zasilany kablem") : Tr("bateria: ") + new[] { Tr("pusta"), Tr("niska"), Tr("średnia"), Tr("pełna") }[b])); bat.Foreground = b == 0 || b == 1 ? Hot : jest ? Fg : Dim; kropkaPada.Fill = jest ? Ok : Dim; znakPada.Background = jest ? VelivoTlo.K(0x50, 0x15, 0xA0, 0x6B) : VelivoTlo.K(0x18, 0xFF, 0xFF, 0xFF); znakPada.BorderBrush = jest ? Ok : VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF); srodekPada.Fill = jest ? Ok : VelivoTlo.K(0x40, 0xFF, 0xFF, 0xFF);
            pasek.Background = s.k == 1 ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : s.k == 2 ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); pasek.BorderBrush = s.k == 1 ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : s.k == 2 ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4); kolo.Background = s.k == 1 ? B(0x15, 0xA0, 0x6B) : s.k == 2 ? B(0xB4, 0x7A, 0x12) : B(0x0E, 0x9F, 0xB5);
            lista.Children.Clear(); foreach (var x in l.Skip(1).OrderBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase).Concat(l.Take(1)))
            {
                var p = x; int h = 0; foreach (var c in p.Nazwa) h = (h * 31 + c) & 0xFFFF; var d = new DockPanel(); d.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = p.Exe == "" ? B(0x03, 0x69, 0xA1) : Kolory[h % Kolory.Length], Child = p.Exe == "" ? (UIElement)Ikona("M12,4 L14.4,9.2 L20,9.8 L15.8,13.6 L17,19.2 L12,16.3 L7,19.2 L8.2,13.6 L4,9.8 L9.6,9.2 Z", 17) : new TextBlock { Text = p.Nazwa.Length == 0 ? "?" : p.Nazwa.Substring(0, 1).ToUpper(), FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
                d.Children.Add(Dwa(p.Nazwa, p.Aktywny ? p.Exe == "" ? Tr("pulpit i programy") : System.IO.Path.GetFileName(p.Exe) : Tr("wyłączony"), 13.5, new Thickness(9, 0, 0, 0))); var rb = new RadioButton { Content = d, GroupName = "profil-pada", Cursor = Cursors.Hand, Height = 46, Margin = new Thickness(0, 0, 4, 2), ToolTip = p.Nazwa + (p.Exe == "" ? "" : " (" + p.Exe + ")"), IsChecked = p == prof, Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 10, new Thickness(7, 0, 7, 0), HorizontalAlignment.Stretch, Wybrane, Jasna) }; rb.Checked += (o, e) => { if (wczytuje) return; prof = p; Przypisuj(false); Odswiez(); }; lista.Children.Add(rb);
            }
            Zaznacz(cAktywny, prof.Aktywny); bool wl = prof.Exe != ""; Zaznacz(cZnane, kon.Rozpoznawaj); aktT.Text = (wl ? Tr("Używaj kontrolera w tej grze") : Tr("Używaj kontrolera także poza grami")); cAktywny.ToolTip = wl ? null : Tr("Pad zastąpi mysz i klawiaturę na pulpicie i w programach."); bUsun.IsEnabled = bNazwa.IsEnabled = bKopiuj.IsEnabled = wl; Suwaki(); ((TextBlock)bLewa.Content).Text = Galka(prof.Lewa) + " ▾"; ((TextBlock)bPrawa.Content).Text = Galka(prof.Prawa) + " ▾"; Zaznacz(cOdwroc, prof.OdwrocKamere); Zaznacz(cSpusty, prof.Spusty); foreach (var k in etykiety.Keys) Etykieta(k); Pokaz();
        }
        bool Pytaj(string tytul, string tekst, string tak, bool usuwa = false) => Okienko(win, rama.Nazwa, tytul, Tekst(tekst), 620, Wysokosc(tekst), (Tr("Anuluj"), 0, false, false), (tak, 1, !usuwa, usuwa)) == 1;
        void Podmien(ProfilKontrolera n) { n.Aktywny = prof.Aktywny; n.Sama = prof.Sama; kon.Zamien(prof, n); prof = n; Odswiez(); }
        void Nowy(string sciezka) { var exe = Kontroler.Klucz(sciezka); var jest = kon.Lista().FirstOrDefault(x => x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)); if (jest == null) { int zestaw = 3; var sp = new StackPanel(); void O(string t, string o, int z) { var k = Kropka("rodzaj-gry", t, o, () => zestaw = z); k.MinHeight = 50; k.IsChecked = z == 3; sp.Children.Add(k); } O(Tr("Gra na samą mysz"), Tr("Przygodówki i strategie, np. Syberia. Gałka rusza kursorem, A klika."), 3); O(Tr("Gra na klawiaturę i mysz"), Tr("Gałki to chodzenie (W A S D) i rozglądanie się."), 1); if (Okienko(win, rama.Nazwa, Tr("Jak się w to gra?") + "  " + System.IO.Path.GetFileName(exe), sp, 640, 300, (Tr("Anuluj"), 0, false, false), (Tr("Dodaj grę"), 1, true, false)) != 1) return; string n = null; try { n = FileVersionInfo.GetVersionInfo(sciezka).ProductName; } catch (Exception) { } jest = new ProfilKontrolera(); jest.Zestaw(zestaw); jest.Nazwa = string.IsNullOrWhiteSpace(n) ? System.IO.Path.GetFileNameWithoutExtension(exe) : n.Trim(); jest.Exe = exe; jest.Martwa = kon.Profile[0].Martwa; kon.Dodaj(jest); } prof = jest; Odswiez(); }
        void ZPropozycji() { var p = kon.Propozycja; if (p != null) { kon.Propozycja = null; Nowy(p); Odswiez(); } }
        void DodajPlik() { var o = new Microsoft.Win32.OpenFileDialog { Title = Tr("Wskaż plik .exe"), Filter = Tr("Programy") + "|*.exe" }; if (o.ShowDialog(win) == true) Nowy(o.FileName); }
        void DodajUruchomiony()
        {
            var l = new SortedDictionary<string, string>(StringComparer.CurrentCultureIgnoreCase); foreach (var p in Process.GetProcesses()) using (p) try { if (p.MainWindowHandle == IntPtr.Zero || p.Id == Okna.Ja || p.MainWindowTitle.Length == 0) continue; var s = Okna.Sciezka(p.Id); if (s != null) l[p.MainWindowTitle] = s; } catch (Exception) { }
            if (l.Count == 0) { Okienko(win, rama.Nazwa, Tr("Uruchomione programy"), Tekst(Tr("Nie widzę teraz żadnego otwartego programu.")), 620, 230, ("OK", 0, true, false)); return; } string w = null; var sp = new StackPanel(); foreach (var x in l) { var y = x.Value; var k = Kropka("uruchomione", x.Key, System.IO.Path.GetFileName(y), () => w = y); k.MinHeight = 44; sp.Children.Add(k); } ((RadioButton)sp.Children[0]).IsChecked = true;
            if (Okienko(win, rama.Nazwa, Tr("W której grze używać kontrolera?"), Przewijane(sp), 680, 480, (Tr("Anuluj"), 0, false, false), (Tr("Dalej"), 1, true, false)) == 1 && w != null) Nowy(w);
        }
        void Znane()
        {
            var sp = new StackPanel(); void Cz(string t, string[] l) { sp.Children.Add(T(t, 15, Ok, FontWeights.SemiBold)); var u = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 14) }; foreach (var x in l.OrderBy(x => x)) { var y = Linijka(x, 13, Fg); y.Margin = new Thickness(0, 2, 10, 2); y.ToolTip = x; u.Children.Add(y); } sp.Children.Add(u); }
            Cz(Tr("Gra na samą mysz"), ZnaneGry.Mysz); Cz(Tr("Gra na klawiaturę i mysz"), ZnaneGry.Klawiatura); Okienko(win, rama.Nazwa, Tr("Te gry program rozpoznaje sam"), Przewijane(sp), 860, 540, ("OK", 0, true, false));
        }
        void Zestaw(int nr) { if (!Pytaj(Tr("Wczytać gotowy zestaw?"), Tr("Obecne ustawienia zostaną zastąpione: ") + prof.Nazwa, Tr("Wczytaj"))) return; var n = prof.Kopia(prof.Nazwa, prof.Exe); n.Zestaw(nr); n.Martwa = prof.Martwa; Podmien(n); }
        void Usun() { if (!Pytaj(Tr("Usunąć grę z listy?"), prof.Nazwa + "\n\n" + Tr("Kontroler przestanie działać w tej grze."), Tr("Usuń z listy"), true)) return; kon.Usun(prof); prof = kon.Profile[0]; Odswiez(); }
        void ZmienNazwe() { var t = new TextBox { Text = prof.Nazwa, FontSize = 17, Foreground = Fg, CaretBrush = Fg, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }; t.Loaded += (s, e) => { t.Focus(); t.SelectAll(); }; if (Okienko(win, rama.Nazwa, Tr("Nazwa gry"), t, 560, 220, (Tr("Anuluj"), 0, false, false), (Tr("Zapisz"), 1, true, false)) == 1 && t.Text.Trim().Length > 0) { prof.Nazwa = t.Text.Trim(); kon.Zapisz(); Odswiez(); } }

        // suwak w kolorach Velivo: nazwa, tor, wartość; zapis dopiero po puszczeniu myszy
        sealed class Suwak : Grid
        {
            readonly int min, max, krok; readonly Action<int> zmiana; readonly Border wyp; readonly Ellipse uchwyt; readonly Grid tor; readonly TextBlock ile; int v; internal event Action Koniec;
            internal Suwak(string nazwa, int min, int max, int krok, Action<int> zmiana)
            {
                this.min = min; this.max = max; this.krok = krok; this.zmiana = zmiana; Height = 40; foreach (var w in new[] { 176.0, -1, 62 }) ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); var t = T(nazwa, 15); t.VerticalAlignment = VerticalAlignment.Center; Children.Add(t);
                tor = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand }; tor.Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = VelivoSaveVault.K.Line, VerticalAlignment = VerticalAlignment.Center }); wyp = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Grad, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }; tor.Children.Add(wyp); uchwyt = new Ellipse { Width = 20, Height = 20, Fill = Turkus, Stroke = Brushes.White, StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Left }; tor.Children.Add(uchwyt); SetColumn(tor, 1); Children.Add(tor); ile = T("", 15, Fg, FontWeights.SemiBold); ile.TextAlignment = TextAlignment.Right; ile.VerticalAlignment = VerticalAlignment.Center; SetColumn(ile, 2); Children.Add(ile);
                tor.SizeChanged += (s, e) => Rysuj(); tor.MouseLeftButtonDown += (s, e) => { tor.CaptureMouse(); Z(e.GetPosition(tor).X); }; tor.MouseMove += (s, e) => { if (tor.IsMouseCaptured) Z(e.GetPosition(tor).X); }; tor.MouseLeftButtonUp += (s, e) => { if (tor.IsMouseCaptured) { tor.ReleaseMouseCapture(); Koniec?.Invoke(); } };
            }
            void Z(double x) { int n = min + (int)Math.Round(Math.Max(0, Math.Min(1, (x - 10) / Math.Max(1, tor.ActualWidth - 20))) * (max - min) / krok) * krok; n = Math.Min(max, n); if (n == v) return; Ustaw(n); zmiana(n); }
            internal void Ustaw(int n) { v = n; ile.Text = n.ToString(); Rysuj(); }
            void Rysuj() { double w = Math.Max(0, tor.ActualWidth - 20) * (v - min) / (max - min); wyp.Width = w + 10; uchwyt.Margin = new Thickness(w, 0, 0, 0); }
        }
    }
}
