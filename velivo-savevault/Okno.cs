using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Velivo;
using static VelivoSaveVault.K;

namespace VelivoSaveVault
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args) => Rama.Uruchom(args, "Velivo.SaveVault", Okno.Pid, ukryte => new Okno().Start(ukryte));
    }

    // 🎮 Velivo Gaming Machine – Save Vault (makieta: dokumentacja/makieta-save-vault.html)
    sealed partial class Okno : IEkran
    {
        internal const string Pid = "VelivoSaveVault"; string Nazwa => rama.Nazwa;
        const string IkGra = "M7,8 H17 A5,5 0 0 1 21.6,15 L20.8,17 A2.2,2.2 0 0 1 17,17.5 L15.5,15 H8.5 L7,17.5 A2.2,2.2 0 0 1 3.2,17 L2.4,15 A5,5 0 0 1 7,8 Z M8,10 V13 M6.5,11.5 H9.5", IkPlus = "M12,5 V19 M5,12 H19", IkUst = Rama.IkUst,
            IkFolder = "M3,6 H9 L11,8 H21 V19 H3 Z", IkOko = "M2,12 C5,7 8,5 12,5 C16,5 19,7 22,12 C19,17 16,19 12,19 C8,19 5,17 2,12 Z M12,9 A3,3 0 1 1 12,15 A3,3 0 1 1 12,9", IkZegar = "M12,3.5 A8.5,8.5 0 1 1 12,20.5 A8.5,8.5 0 1 1 12,3.5 M12,7 V12 L15.5,14",
            IkKosz = "M5,7 H19 M9,7 V4 H15 V7 M7,7 L8,20 H16 L17,7", IkTarcza = "M12,3 L20,6 V12 C20,17 16.5,20 12,21 C7.5,20 4,17 4,12 V6 Z M8.5,12 L11,14.5 L15.500,9.5", IkPc = "M3,5 H21 V16 H3 Z M9,20 H15 M12,16 V20", IkZip = "M5,4 H19 V20 H5 Z M12,4 V7 M12,9 V11 M12,13 V16";
        static readonly Brush[] Kolory = { B(0xB4, 0x53, 0x09), B(0xA1, 0x62, 0x07), B(0x15, 0x80, 0x3D), B(0x03, 0x69, 0xA1), B(0x7C, 0x3A, 0xED), B(0xB4, 0x45, 0x7A), B(0x0E, 0x74, 0x90) };

        readonly Silnik silnik; Rama rama; Window win; Dispatcher watek; Zakladka zGry, zDodaj, zUst;
        public Okno() { silnik = new Silnik(this); }

        internal Rama Start(bool ukryte) { var r = new Rama(Pid, "Velivo Gaming Machine – Save Vault", "Save Vault", "Velivo Gaming Machine", "savevault.ico"); Podlacz(r); r.Gotowe(ukryte); return r; }
        // zakładki i menu ikony tej części w podanej ramie (własnej albo wspólnej z RAM-dyskiem)
        internal void Podlacz(Rama r)
        {
            rama = r; win = r.Win; watek = r.Watek; zGry = r.Zakladka(Tr("Moje zapisy"), IkGra, WidokGry(), StopkaGry(), Odswiez); zDodaj = r.Zakladka(Tr("Dodaj"), IkPlus, WidokDodaj(), StopkaDodaj(), OdswiezReczne); zUst = r.Zakladka(Tr("Ustawienia"), IkUst, WidokUstawienia(), StopkaUstawienia(), OdswiezUstawienia, true);
            r.PrzyciskDziennika(Tr("Raport kopii"), () => silnik.Raport()); r.PrzyciskDziennika(Tr("Otwórz plik dziennika"), () => Okna.Otworz(Silnik.LogFile)); if (r.Czesc == null) r.PrzyciskDziennika(Tr("Folder ustawień"), () => Okna.Folder(Silnik.Dane));
            // szybki dostęp: stan słowami, kopia, przywracanie, zakładki okna
            var m = r.MenuCzesci(); System.Windows.Forms.ToolStripMenuItem Poz(string t, Action a) => Rama.Pozycja(m, t, a); Action Zak(Zakladka z) => () => { r.Pokaz(); z.Pokaz(); };
            var stanM = Poz("", null); stanM.Enabled = false; var mPrz = Poz("", () => silnik.Przerwane = !silnik.Przerwane && silnik.Postep != null); var mStop = Poz(Tr("Zatrzymaj"), () => silnik.Zatrzymaj()); Rama.Linia(m);
            Poz(Tr("Otwórz"), Zak(zGry)); Poz(Tr("Skopiuj wszystko teraz"), Skopiuj); Poz(Tr("Przywróć wszystko na miejsca…"), silnik.PrzywrocWszystko); Poz(Tr("Otwórz folder kopii"), () => Okna.Folder(silnik.VaultRoot)); Rama.Linia(m); Poz(Tr("Dodaj grę albo folder…"), Zak(zDodaj)); Poz(Tr("Ustawienia"), Zak(zUst));
            r.OtwieraMenu += () => { var p = silnik.Postep; stanM.Text = p != null ? PracaTekst(p) : Tr("Ostatnia kopia: ") + silnik.LastSync; mPrz.Visible = mStop.Visible = p != null; mPrz.Text = silnik.Przerwane ? Tr("Wznów") : Tr("Przerwij"); };
            r.Rusza += silnik.Start; r.Pokazane += Odswiez; r.Konczy += zostaw => silnik.Stop();
        }
        static string Kiedy(DateTime d) => d == DateTime.MinValue ? "" : (d.Date == DateTime.Today ? Tr("dziś ") : d.Date == DateTime.Today.AddDays(-1) ? Tr("wczoraj ") : d.ToString("d.MM.yyyy, ")) + d.ToString("H:mm");
        static string TypNazwa(string t) => t == "work" ? Tr("praca") : t == "user" ? Tr("obserwowane") : Tr("gra");

        // ---------- 1. moje zapisy ----------
        KoloStanu kolo; string kopiowana; Border pasek, tor, wypelnienie; volatile bool widac; public bool Widac => widac; readonly Dictionary<string, RadioButton> wiersze = new Dictionary<string, RadioButton>(StringComparer.OrdinalIgnoreCase); TextBlock stanT, stanD, szukajT; Button bStan; StackPanel gryRows, plikiRows; TextBox szukaj; readonly RadioButton[] filtry = new RadioButton[6]; CheckBox cWszystkie; TextBlock ileZazn; Button bResztaPomin, bPomin; string filtr = "";
        Border ikonaGry; TextBlock nazwaGry, opisGry; Panel czynnosci; Button bZazn, bCala, bInny, bTeraz, bUsun, bFolder;
        List<Pozycja> gry = new List<Pozycja>(); Pozycja wybrana; List<Plik> pliki = new List<Plik>(); readonly HashSet<string> zaznaczone = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int odswN, plikN; bool policzone; Action stanCzyn;
        UIElement WidokGry()
        {
            stanT = Linijka(Tr("Szukam zapisów gier…"), 16, Fg, FontWeights.SemiBold); stanD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(stanT); st.Children.Add(stanD);
            wypelnienie = new Border { Background = Grad, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left }; tor = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Line, Margin = new Thickness(0, 4, 0, 0), Child = wypelnienie, Visibility = Visibility.Collapsed }; st.Children.Add(tor);
            var zeg = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; zeg.Tick += (s, e) => Ruch(); win.IsVisibleChanged += (s, e) => { widac = win.IsVisible; if (widac) zeg.Start(); else zeg.Stop(); };
            kolo = new KoloStanu(IkTarcza); bStan = WPrawo(Btn(Tr("Czego brakuje?"), () => stanCzyn())); bStan.Margin = new Thickness(0); var pd = new DockPanel(); pd.Children.Add(bStan);
            bPrzerwij = Btn(Tr("Przerwij"), () => { silnik.Przerwane = !silnik.Przerwane && silnik.Postep != null; Ruch(); }); var bZatrzymaj = Btn(Tr("Zatrzymaj"), () => silnik.Zatrzymaj()); bZatrzymaj.Margin = new Thickness(0); bPrzerwij.ToolTip = Tr("Czeka w tym miejscu, aż klikniesz Wznów."); bZatrzymaj.ToolTip = Tr("Kończy tę czynność. To, co już skopiowane, zostaje.");
            praca = WPrawo(new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed }); praca.Children.Add(bPrzerwij); praca.Children.Add(bZatrzymaj); pd.Children.Add(praca); pd.Children.Add(kolo); pd.Children.Add(st);
            pasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            var lewa = Siatka(38, 38, -1); var gora = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
            szukaj = new TextBox { Width = 120, FontSize = 13.5, Foreground = Fg, CaretBrush = Fg, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }; szukajT = T(Tr("Szukaj…"), 13.5, Dim); szukajT.IsHitTestVisible = false; szukajT.VerticalAlignment = VerticalAlignment.Center; szukajT.Margin = new Thickness(3, 0, 0, 0);
            var sg = new Grid(); sg.Children.Add(szukaj); sg.Children.Add(szukajT); szukaj.TextChanged += (s, e) => { szukajT.Visibility = szukaj.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; RysujGry(); };
            gora.Children.Add(WPrawo(new Border { CornerRadius = new CornerRadius(15), BorderBrush = VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Height = 30, Padding = new Thickness(12, 0, 12, 0), Child = sg }));
            var fl = new StackPanel { Orientation = Orientation.Horizontal }; var typy = new[] { "", "game", "work", "user", "-", "?" };
            for (int i = 0; i < 6; i++) { var ty = typy[i]; var f = filtry[i] = new RadioButton { GroupName = "filtr", Cursor = Cursors.Hand, Height = 30, Margin = new Thickness(0, 0, 8, 0), Content = T("", 13.5, Fg, FontWeights.SemiBold), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 15, new Thickness(12, 0, 12, 1), HorizontalAlignment.Center, Wybrane, Jasna) }; f.IsChecked = i == 0; f.Checked += (s, e) => { filtr = ty; RysujGry(); }; f.Click += (s, e) => szukaj.Clear(); fl.Children.Add(f); }
            gora.Children.Add(fl); Dodaj(lewa, gora, 0);
            // ptaszek przy grze = kopiowana; tu to samo dla wszystkich widocznych na liście
            var wsz = new DockPanel { VerticalAlignment = VerticalAlignment.Top, Height = 32 }; bResztaPomin = WPrawo(Maly(Tr("Pomiń niezaznaczone"), PominReszte)); bResztaPomin.Margin = new Thickness(0); bResztaPomin.ToolTip = Tr("Foldery bez ptaszka przestaną czekać na wybór. Zostaną na liście jako pominięte."); wsz.Children.Add(bResztaPomin);
            bSort = WPrawo(Lista(Kolejnosci, 0, i => { silnik.Sortowanie = i; silnik.Ustaw("GameSort", i); RysujGry(); ((ScrollViewer)gryRows.Parent).ScrollToTop(); })); ((TextBlock)bSort.Content).FontSize = 13; bSort.Margin = new Thickness(0, 0, 8, 0); bSort.ToolTip = Tr("Kolejność na liście"); wsz.Children.Add(bSort);
            ileZazn = T("", 13.5, Fg, FontWeights.SemiBold); ileZazn.VerticalAlignment = VerticalAlignment.Center; cWszystkie = Ptaszek(ileZazn, false, ZaznaczWszystkie); cWszystkie.HorizontalAlignment = HorizontalAlignment.Left; cWszystkie.Margin = new Thickness(6, 0, 0, 0); cWszystkie.ToolTip = Tr("Zaznacz albo odznacz wszystko"); wsz.Children.Add(cWszystkie); Dodaj(lewa, wsz, 1);
            gryRows = new StackPanel(); Dodaj(lewa, Przewijane(gryRows), 2);
            var prawa = Siatka(44, 22, -1, 112); ikonaGry = new Border(); nazwaGry = Linijka("", 17, Fg, FontWeights.SemiBold); nazwaGry.VerticalAlignment = VerticalAlignment.Center; var nd = new DockPanel(); nd.Children.Add(ikonaGry); nd.Children.Add(nazwaGry); Dodaj(prawa, nd, 0); opisGry = Linijka("", 12.5, Dim); Dodaj(prawa, opisGry, 1);
            plikiRows = new StackPanel(); Dodaj(prawa, Przewijane(plikiRows), 2);
            bZazn = Maly(Tr("Przywróć zaznaczone"), () => PrzywrocPliki(false, null), true); bCala = Maly(Tr("Całą grę"), () => PrzywrocPliki(true, null)); bInny = Maly(Tr("Do innego folderu…"), () => { var d = WybierzFolder(Tr("Gdzie zapisać pliki z kopii?"), null); if (d != null) PrzywrocPliki(false, d); }); bTeraz = Maly(Tr("Skopiuj teraz"), () => { silnik.Kopiuj(wybrana); });
            bUsun = Maly(Tr("Usuń…"), Usun); bPomin = Maly(Tr("Pomiń"), () => { if (wybrana != null) Kopiowanie(new List<Pozycja> { wybrana }, false); }); bPomin.ToolTip = Tr("Ten folder nie będzie kopiowany. Istniejąca kopia zostaje."); bFolder = Lista(new[] { Tr("Otwórz folder"), Tr("Zapisy w grze"), Tr("Kopie"), Tr("Starsze wersje") }, 0, i => { ((TextBlock)bFolder.Content).Text = Tr("Otwórz folder") + " ▾"; if (wybrana != null && i > 0) Okna.Folder(i == 1 ? wybrana.Zrodlo ?? "" : i == 2 ? wybrana.Kopia : wybrana.Starsze); });
            ((MenuItem)bFolder.ContextMenu.Items[0]).Visibility = Visibility.Collapsed; ((TextBlock)bFolder.Content).FontSize = 13;
            czynnosci = new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom }; bWyklucz = Maly(Tr("Wyklucz…"), Wyklucz); bWyklucz.ToolTip = Tr("To nie gra: nie szukaj tego folderu, nie kopiuj i nie pokazuj go więcej.");
            foreach (var b in new[] { bZazn, bCala, bInny, bTeraz, bUsun, bFolder, bPomin, bWyklucz }) { b.Margin = new Thickness(0, 6, 7, 0); czynnosci.Children.Add(b); } Dodaj(prawa, czynnosci, 3); prawa.RowDefinitions[3].Height = GridLength.Auto;
            var dwie = new Grid { Margin = new Thickness(18, 0, 18, 0) }; dwie.ColumnDefinitions.Add(new ColumnDefinition()); dwie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); dwie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) }); Dodaj(dwie, Karta(lewa), 0); Dodaj(dwie, Karta(prawa), 0, 2);
            var g = Siatka(71, -1); Dodaj(g, pasek, 0); Dodaj(g, dwie, 1); PokazGre(); return g;
        }
        UIElement StopkaGry()
        {
            var d = Stopka(); var b = Btn(Tr("Skopiuj wszystko teraz"), Skopiuj, true, true); b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b);
            var o = WPrawo(Btn(Tr("Otwórz folder kopii"), () => Okna.Folder(silnik.VaultRoot))); o.Margin = new Thickness(0); d.Children.Add(o); d.Children.Add(WPrawo(Btn(Tr("Przywróć wszystko na miejsca…"), () => silnik.PrzywrocWszystko())));
            var t = T(Tr("Wybrane gry kopiują się same, gdy zapiszą postęp."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return d;
        }

        // lista liczona poza wątkiem okna; liczy się tylko, gdy okno widać
        public void Odswiez()
        {
            if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Odswiez)); return; }
            if (win == null || !win.IsVisible || !zGry.Widac) { return; }
            int nr = ++odswN;
            Task.Run(() => silnik.Lista()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                if (nr != odswN) return; if (t.IsFaulted) { Dziennik(t.Exception.GetBaseException().Message, Waga.Blad); return; }
                var baza = wybrana?.Baza; gry = t.Result; policzone = true; wybrana = gry.FirstOrDefault(x => x.Baza == baza) ?? Widoczne().FirstOrDefault(); if (wybrana?.Baza != baza) zaznaczone.Clear();
                RysujGry(); PokazGre(); Stan();
            })));
        }
        Button bSort; static string[] Kolejnosci => new[] { Tr("Najnowsze"), Tr("Ostatnio dodane"), Tr("Nazwa A–Z") };
        void RysujGry()
        {
            if (gryRows == null) return; var typy = new[] { "", "game", "work", "user", "-", "?" }; var nazwy = new[] { Tr("Wszystko "), Tr("Gry "), Tr("Praca "), Tr("Obserwowane "), Tr("Pominięte "), Tr("Nie gry? ") };
            for (int i = 0; i < 6; i++) { int ile = gry.Count(x => Pasuje(x, typy[i])); ((TextBlock)filtry[i].Content).Text = nazwy[i] + ile; filtry[i].Visibility = ile > 0 || i == 0 || filtry[i].IsChecked == true ? Visibility.Visible : Visibility.Collapsed; }
            ((TextBlock)bSort.Content).Text = Kolejnosci[Math.Max(0, Math.Min(2, silnik.Sortowanie))] + " ▾"; wiersze.Clear(); gryRows.Children.Clear(); var l = Widoczne(); PokazIle();
            if (wybrana != null && !l.Contains(wybrana)) { wybrana = l.FirstOrDefault(); zaznaczone.Clear(); PokazGre(); }   // przyciski po prawej nigdy nie dotyczą gry, której nie widać na liście
            if (l.Count == 0) { var p = T(!policzone || (gry.Count == 0 && !silnik.Przeszukane) ? Tr("Szukam zapisów gier…") : gry.Count == 0 ? Tr("Nie znalazłem jeszcze żadnych zapisów. Dodaj grę w zakładce Dodaj.") : Tr("Nic tu nie pasuje."), 14, Dim); p.Margin = new Thickness(4, 10, 0, 0); gryRows.Children.Add(p); return; }
            foreach (var x in l)
            {
                var rb = new RadioButton { Content = Wiersz(x), GroupName = "gry", Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 4, 0), Height = 51, ToolTip = x.Zrodlo, Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 10, new Thickness(10, 0, 10, 0), HorizontalAlignment.Stretch, Wybrane, Jasna) };
                var baza = x.Baza; wiersze[baza] = rb; rb.IsChecked = x == wybrana; rb.Checked += (o, e) => { wybrana = gry.FirstOrDefault(y => y.Baza.Equals(baza, StringComparison.OrdinalIgnoreCase)); zaznaczone.Clear(); PokazGre(); }; gryRows.Children.Add(rb);
            }
        }
        // pominięte zawsze na końcu; równe daty układa nazwa
        List<Pozycja> Widoczne()
        {
            var l = Pasujace().OrderBy(x => x.Pominieta); if (silnik.Sortowanie == 0) l = l.ThenByDescending(x => x.Ostatnia); else if (silnik.Sortowanie == 1) l = l.ThenByDescending(x => x.Dodana); return l.ThenBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        static bool Pasuje(Pozycja x, string f) => f == "" || (f == "-" ? x.Pominieta : f == "?" ? !x.Pominieta && x.Ocena?.NieGra == true : x.Typ == f && !x.Pominieta);
        IEnumerable<Pozycja> Pasujace() => gry.Where(x => Pasuje(x, filtr) && x.Nazwa.IndexOf(szukaj.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
        void PokazIle()
        {
            var l = Pasujace().Where(DoKopii).ToList(); int ile = l.Count(x => x.Pilnowana), reszta = gry.Count(x => x.Nowa); ileZazn.Text = Tr("Kopiowane: ") + ile + Tr(" z ") + l.Count; Zaznacz(cWszystkie, l.Count > 0 && ile == l.Count); cWszystkie.IsEnabled = l.Count > 0; bResztaPomin.Visibility = reszta > 0 ? Visibility.Visible : Visibility.Collapsed; ((TextBlock)bResztaPomin.Content).Text = Tr("Pomiń niezaznaczone") + " (" + reszta + ")";
        }
        static bool DoKopii(Pozycja p) => p.Zrodlo != null && !p.Powtorka && !p.Wlasny && (p.JestZrodlo || p.Pilnowana);
        // ptaszek zmienia się od razu, silnik zapisuje wybór przed następnym odświeżeniem listy
        void Kopiowanie(List<Pozycja> l, bool on)
        {
            l = l.Where(DoKopii).ToList(); if (l.Count == 0) return; ++odswN; silnik.Kopiowanie(l, on); foreach (var p in l) { p.Pilnowana = on; p.Nowa = false; p.Pominieta = !on; if (wiersze.TryGetValue(p.Baza, out var rb)) rb.Content = Wiersz(p); }
            PokazIle(); PokazGre(); Stan();
        }
        void ZaznaczWszystkie(bool on)
        {
            var l = Pasujace().Where(x => DoKopii(x) && x.Pilnowana != on).ToList(); PokazIle(); if (l.Count == 0) return;
            if (l.Count == 1 || Zapytaj(on ? Tr("Kopiować wszystkie z listy?") : Tr("Przestać kopiować wszystkie z listy?"), Tr("Foldery: ") + l.Count + "\n\n" + (on ? Tr("Są wśród nich także zwykłe programy, nie tylko gry. Pierwsza kopia może zająć dużo miejsca.") : Tr("Istniejące kopie zostają. Każdy folder zaznaczysz z powrotem jednym kliknięciem.")), on ? Tr("Kopiuj wszystkie") : Tr("Przestań kopiować"))) Kopiowanie(l, on);
        }
        void PominReszte()
        {
            var l = gry.Where(x => x.Nowa).ToList(); if (l.Count > 0 && Zapytaj(Tr("Pominąć niezaznaczone?"), Tr("Foldery: ") + l.Count + "\n\n" + Tr("Nie będą kopiowane i przestaną czekać na wybór. Znajdziesz je pod „Pominięte” i w każdej chwili zaznaczysz z powrotem."), Tr("Pomiń"))) Kopiowanie(l, false);
        }
        DockPanel Wiersz(Pozycja p)
        {
            var d = new DockPanel(); bool przeszukane = silnik.Przeszukane; var c = Ptaszek(new Border(), p.Pilnowana, on => Kopiowanie(new List<Pozycja> { p }, on)); c.IsEnabled = DoKopii(p); c.Width = 44; c.Height = 34; c.Margin = new Thickness(-4, 0, 0, 0); c.ToolTip = p.Wlasny ? Tr("To dane programów Velivo, nie gra.") : Tr("Ptaszek = kopiowana. Bez ptaszka = pomijana."); d.Children.Add(c); d.Children.Add(Literka(p, 36));
            string s; Brush k; if (p.Nazwa == kopiowana) { var kp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; kp.Children.Add(new Klepsydra(19) { Margin = new Thickness(0, 0, 7, 0), Stoi = silnik.Przerwane }); kp.Children.Add(T(silnik.Przerwane ? Tr("przerwane") : Tr("kopiuję…"), 13.5, Warn, FontWeights.SemiBold)); var kw = WPrawo(new Border { Width = 145, Child = kp }); kw.Margin = new Thickness(12, 0, 0, 0); d.Children.Add(kw); s = null; k = Dim; }
            else if (p.Pominieta) { s = Tr("pominięta"); k = Dim; } else if (p.Powtorka) { s = Tr("zbędna druga kopia"); k = Warn; } else if (p.Nowa) { s = Tr("czeka na wybór"); k = Warn; } else if (p.Plikow == 0) { s = Tr("czeka na kopię"); k = Warn; } else if (p.Czeka > 0) { s = Tr("do skopiowania: ") + p.Czeka; k = Warn; } else if (p.Wlasny) { s = Tr("to nie gra"); k = Warn; } else if (!p.Pilnowana) { s = przeszukane ? Tr("tylko w kopii") : Tr("sprawdzam…"); k = Dim; } else if (!p.JestZrodlo) { s = Tr("brak zapisów w grze"); k = Dim; } else { s = Tr("✓ kopia aktualna"); k = Ok; }
            if (s != null) { var st = WPrawo(T(s, 13.5, k)); st.Width = 145; st.TextAlignment = TextAlignment.Right; st.Margin = new Thickness(12, 0, 0, 0); d.Children.Add(st); } if (p.Plikow > 0) d.Children.Add(WPrawo(T(Tr("wersje: ") + p.Wersji, 13.5, Dim)));
            d.Children.Add(Dwa(p.Nazwa, (p.Ocena != null && !p.Pominieta && (p.Nowa || p.Ocena.NieGra) ? OcenaTekst(p.Ocena) : TypNazwa(p.Typ)) + (p.Plikow > 0 ? " · " + Kiedy(p.Ostatnia) + " · " + Mb(p.Rozmiar) : ""), 15, new Thickness(12, 0, 10, 0)));
            return d;
        }
        internal static string OcenaTekst(Ocena.Wynik o) => (o.Gra ? Tr("wygląda na grę") : o.NieGra ? Tr("raczej nie gra") : Tr("nie wiem, czy to gra")) + " (" + o.Powod + ")";
        static string PracaTekst(Silnik.Praca p) => p.Co + (p.Ile > 1 ? ": " + p.Nr + Tr(" z ") + p.Ile + " · " + (int)(100L * (p.Nr - 1) / p.Ile) + "%" : "…");
        // postęp: czytany z silnika 5 razy na sekundę, tylko gdy widać okno; krótka praca (poniżej pół sekundy) nie miga
        bool pokazujePrace; double faza; int ostatniStan = -1; StackPanel praca; Button bPrzerwij;
        void Ruch()
        {
            bool nowe = false;
            while (silnik.Gotowe.TryDequeue(out var g))
            {
                int i = gry.FindIndex(x => x.Baza.Equals(g.Baza, StringComparison.OrdinalIgnoreCase)); if (i < 0) continue; bool ta = wybrana == gry[i]; g.Ocena = gry[i].Ocena; g.Dodana = gry[i].Dodana == DateTime.MaxValue ? g.Dodana : gry[i].Dodana; gry[i] = g; nowe = true;
                if (wiersze.TryGetValue(g.Baza, out var rb)) rb.Content = Wiersz(g); if (ta) { wybrana = g; PokazGre(); }
            }
            if (nowe) PokazIle();
            var p = silnik.Postep; bool szuka = p == null && !silnik.Przeszukane && silnik.Szuka;
            if (!szuka && (p == null || (DateTime.UtcNow - p.Od).TotalMilliseconds < 500)) { Kopiowana(null); if (pokazujePrace) { pokazujePrace = false; zGry.Pracuje = false; tor.Visibility = praca.Visibility = Visibility.Collapsed; Stan(); } return; }
            if (!pokazujePrace) { Stan(); pokazujePrace = true; zGry.Pracuje = true; tor.Visibility = Visibility.Visible; bStan.Visibility = Visibility.Collapsed; ostatniStan = -1; }
            int st = szuka ? 0 : silnik.Przerwane ? 2 : 1;
            if (st != ostatniStan)
            {   // przyciski i kolor tylko przy zmianie stanu
                ostatniStan = st; bool pauza = st == 2; praca.Visibility = st == 0 ? Visibility.Collapsed : Visibility.Visible; ((TextBlock)bPrzerwij.Content).Text = pauza ? Tr("Wznów") : Tr("Przerwij");
                pasek.Background = pauza ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); pasek.BorderBrush = pauza ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4); kolo.Pracuje(pauza);
            }
            Kopiowana(szuka || p.Ile < 1 ? null : p.Nazwa, st != rysowany); rysowany = st; double w = tor.ActualWidth;
            bool nieznane = szuka || p.Ile < 2; if (nieznane) { faza = (faza + 0.03) % 1; wypelnienie.Width = w * 0.2; wypelnienie.Margin = new Thickness(w * 0.8 * (1 - Math.Abs(2 * faza - 1)), 0, 0, 0); }
            else { wypelnienie.Margin = new Thickness(0); wypelnienie.Width = w * Math.Max(0.01, (p.Nr - 1.0) / p.Ile); }
            stanT.Text = szuka ? Tr("Szukam zapisów gier…") : (silnik.Przerwane ? Tr("Przerwane – ") : "") + PracaTekst(p);
            Napis(stanD, szuka ? Tr("Za pierwszym razem trwa to chwilę.") : p.Nazwa + (p.Plik == null ? "" : " · " + p.Plik) + " · " + Tr("plików: ") + p.Plikow + " · " + Mb(p.Bajtow));
        }
        // klepsydra przy grze, która właśnie się kopiuje; rysuje się na nowo tylko poprzedni i obecny wiersz
        int rysowany = -1;
        void Kopiowana(string n, bool zmianaStanu = false)
        {
            if (n == kopiowana && !(zmianaStanu && n != null)) return; var stara = kopiowana; kopiowana = n; foreach (var x in gry) if ((x.Nazwa == stara || x.Nazwa == n) && wiersze.TryGetValue(x.Baza, out var rb)) rb.Content = Wiersz(x);
        }
        static Border Literka(Pozycja p, double d) { int h = 0; foreach (var c in p.Nazwa) h = (h * 31 + c) & 0xFFFF; var z = p.Nazwa.FirstOrDefault(char.IsLetterOrDigit); return new Border { Width = d, Height = d, CornerRadius = new CornerRadius(10), Background = Kolory[h % Kolory.Length], VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = z == 0 ? "•" : char.ToUpper(z).ToString(), FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; }
        void PokazGre()
        {
            int nr = ++plikN; var p = wybrana; czynnosci.IsEnabled = p != null; czynnosci.Opacity = p == null ? 0.45 : 1; if (p == null) { ikonaGry.Child = null; nazwaGry.Text = opisGry.Text = ""; plikiRows.Children.Clear(); pliki.Clear(); return; }
            ikonaGry.Child = Literka(p, 36); nazwaGry.Text = p.Nazwa; nazwaGry.ToolTip = p.Nazwa; nazwaGry.Margin = new Thickness(12, 0, 0, 0); Napis(opisGry, p.Wlasny ? Tr("To dane programów Velivo, nie gra. Usuń tę kopię.") : p.Zrodlo ?? Tr("Nie wiem, skąd są te zapisy – użyj „Do innego folderu…”"));
            bTeraz.IsEnabled = p.JestZrodlo && p.Pilnowana; Guziki();
            Task.Run(() => Silnik.Pliki(p)).ContinueWith(t => watek.BeginInvoke(new Action(() => { if (nr != plikN || t.IsFaulted) return; pliki = t.Result; RysujPliki(); })));
        }
        void Guziki() { bool jest = wybrana != null && wybrana.Plikow > 0; bool miejsce = jest && wybrana.Zrodlo != null && !wybrana.Wlasny; bZazn.IsEnabled = miejsce && zaznaczone.Count > 0; bCala.IsEnabled = miejsce; bInny.IsEnabled = jest; bWyklucz.IsEnabled = wybrana?.Zrodlo != null; bPomin.IsEnabled = wybrana != null && DoKopii(wybrana) && !wybrana.Pominieta; }
        const int NajPlikow = 200;
        void RysujPliki()
        {
            plikiRows.Children.Clear(); zaznaczone.IntersectWith(pliki.Select(x => x.Rel)); Guziki();
            foreach (var x in pliki.Take(NajPlikow))
            {
                var f = x; var w = new DockPanel { Height = 46 }; var b = WPrawo(Maly(Tr("Wersje: ") + f.Wersji, () => OknoWersji(wybrana, f))); b.Margin = new Thickness(6, 0, 4, 0); b.IsEnabled = f.Wersji > 1; w.Children.Add(b);
                var op = Dwa(f.Rel, Kiedy(f.Data) + " · " + Mb(f.Rozmiar), 14); op.ToolTip = f.Rel; w.Children.Add(Ptaszek(op, zaznaczone.Contains(f.Rel), on => { if (on) zaznaczone.Add(f.Rel); else zaznaczone.Remove(f.Rel); Guziki(); }));
                plikiRows.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w });
            }
            if (pliki.Count > NajPlikow) plikiRows.Children.Add(T(Tr("Starszych plików nie pokazuję, jest ich jeszcze: ") + (pliki.Count - NajPlikow) + Tr(". „Całą grę” przywraca wszystkie."), 13, Dim));
            if (pliki.Count == 0) plikiRows.Children.Add(T(Tr("Ta gra nie ma jeszcze kopii."), 14, Dim));
        }
        void PrzywrocPliki(bool wszystkie, string cel)
        {
            var p = wybrana; if (p == null) return; var l = pliki.Where(x => wszystkie || zaznaczone.Contains(x.Rel) || (cel != null && zaznaczone.Count == 0)).ToList(); bool swoj = cel == null; cel = cel ?? p.Zrodlo; if (l.Count == 0 || cel == null) return;
            if (!swoj || Zapytaj(Tr("Przywrócić zapisy?"), p.Nazwa + " · " + Tr("plików: ") + l.Count + "\n" + cel + "\n\n" + Tr("Obecne pliki trafią do starszych wersji, więc da się do nich wrócić. Najlepiej, gdy gra jest zamknięta."), Tr("Przywróć")))
                silnik.Przywroc(p, l.Select(x => new KeyValuePair<string, string>(x.Rel, x.Pelna)).ToList(), cel);
        }
        Button bWyklucz;
        void Wyklucz()
        {
            var p = wybrana; if (p?.Zrodlo == null) return; var wyzej = Silnik.Nadrzedny(p.Zrodlo); string folder = p.Zrodlo; bool usun = false; var sp = new StackPanel(); var op = T(Tr("Program nie będzie już szukał w tym folderze, kopiował go ani pokazywał na liście. Oryginalne pliki zostają nietknięte."), 14, Dim); op.Margin = new Thickness(4, 0, 0, 8); sp.Children.Add(op);
            if (wyzej != null) { var a = Kropka("wyklucz", Tr("Tylko ten folder"), p.Zrodlo, () => folder = p.Zrodlo); a.IsChecked = true; a.MinHeight = 46; sp.Children.Add(a); var b = Kropka("wyklucz", Tr("Cały folder wyżej, ze wszystkim w środku"), wyzej, () => folder = wyzej); b.MinHeight = 46; sp.Children.Add(b); } else { var a = Linijka(p.Zrodlo, 14, Fg, FontWeights.SemiBold); a.Margin = new Thickness(4, 0, 0, 6); sp.Children.Add(a); }
            if (p.Plikow > 0) { var c = Ptaszek(T(Tr("Usuń też to, co już skopiowane: ") + Mb(p.Rozmiar + p.Historia), 14.5), false, on => usun = on); c.Height = 36; sp.Children.Add(c); }
            var u = T(Tr("Cofniesz to w zakładce Dodaj, na liście pomijanych."), 13, Dim); u.Margin = new Thickness(4, 6, 0, 0); sp.Children.Add(u);
            if (Okienko(Tr("Wykluczyć na przyszłość?") + "  " + p.Nazwa, Przewijane(sp), 680, wyzej == null ? 330 : 410, (Tr("Anuluj"), 0, false, false), (Tr("Wyklucz na stałe"), 1, true, false)) != 1) return;
            var l = gry.Where(x => x.Zrodlo != null && FileX.PathEqualsOrUnder(x.Zrodlo, folder)).ToList(); ++odswN; silnik.Wyklucz(folder, l, usun); gry = gry.Except(l).ToList(); zaznaczone.Clear(); wybrana = Widoczne().FirstOrDefault(); RysujGry(); PokazGre(); Stan(); OdswiezReczne();
        }
        void Usun()
        {
            var p = wybrana; if (p == null) return;
            if (p.Wlasny) { if (Zapytaj(Tr("Usunąć kopię?"), Tr("To dane programów Velivo, które trafiły tu przez pomyłkę. Zniknie tylko ta kopia, same programy i ich dane zostają."), Tr("Usuń kopię"), true)) silnik.Usun(p, true, false); return; }
            int w = Wybor(Tr("Co usunąć?"), p.Nazwa, new[] { (Tr("Tylko kopię"), Tr("Zapisy w grze zostają. Ten folder nie będzie już kopiowany.")), (Tr("Tylko zapisy w grze"), Tr("Kopia zostaje i można ją przywrócić.")), (Tr("Kopię i zapisy w grze"), Tr("Postęp zniknie na stałe. Tego nie da się cofnąć.")) }, Tr("Dalej"));
            if (w < 0 || (w > 0 && !Zapytaj(Tr("Na pewno usunąć?"), p.Nazwa + "\n" + (p.Zrodlo ?? "") + "\n\n" + (w == 1 ? Tr("Zapisy znikną z gry, kopia zostaje.") : Tr("Znikną zapisy w grze i cała kopia ze starszymi wersjami.")), Tr("Usuń"), true))) return;
            silnik.Usun(p, w != 1, w != 0);
        }

        // pasek stanu: słowami, zawsze z czynnością naprawy
        public void Stan()
        {
            if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Stan)); return; }
            if (pasek == null || pokazujePrace) return;   // w trakcie pracy pasek pokazuje postęp
            string t, d; bool dobrze = false; string b = Tr("Czego brakuje?"); Action c = Braki;
            int czeka = gry.Count(x => x.Pilnowana && (x.Czeka > 0 || x.Plikow == 0)), nowe = gry.Count(x => x.Nowa);   // tyle samo, ile „czeka na wybór” na liście
            if (silnik.StaryDziala) { t = Tr("Kopie robi teraz stary Gaming Machine"); d = Tr("Wyłącz w nim moduł Save'y, a ten program przejmie kopie sam."); b = null; }
            else if (!silnik.MiejsceWybrane) { t = Tr("Wybierz miejsce na kopie"); d = Tr("Bez tego kopie nie powstaną."); b = Tr("Wybierz…"); c = () => { var m = GdzieKopie(Path.GetDirectoryName(silnik.VaultRoot)); if (m != null) silnik.Enqueue(() => silnik.UstawMiejsce(m)); }; }
            else if (!silnik.KopieDostepne) { t = Tr("Dysk z kopiami jest niedostępny"); d = Tr("Podłącz dysk ") + Path.GetPathRoot(silnik.VaultRoot) + Tr(" albo wybierz inne miejsce."); b = Tr("Zmień miejsce"); c = () => zUst.Pokaz(); }
            else if (!policzone || (!silnik.Przeszukane && gry.Count == 0)) { t = Tr("Szukam zapisów gier…"); d = Tr("Za pierwszym razem trwa to chwilę."); b = null; }
            else if (nowe > 0) { t = Tr("Znalezione foldery z zapisami: ") + nowe + Tr(" – wybierz, co kopiować"); d = Tr("Zaznacz ptaszkiem na liście albo kliknij Wybierz. Bez Twojej zgody niczego z nich nie kopiuję."); b = Tr("Wybierz…"); c = WybierzNowe; }
            else if (gry.Count == 0) { t = Tr("Nie znalazłem jeszcze zapisów gier"); d = Tr("Zagraj w grę albo dodaj ją sam."); b = Tr("Dodaj"); c = () => zDodaj.Pokaz(); }
            else if (!gry.Any(x => x.Pilnowana)) { t = Tr("Żadna gra nie jest jeszcze kopiowana"); d = Tr("Zaznacz ptaszkiem na liście te, które mam chronić."); }
            else
            {
                dobrze = czeka == 0; if (!dobrze && silnik.Zostalo > 0) { b = Tr("Wznów"); c = silnik.KopiujWszystko; }
                t = !dobrze && silnik.Zostalo > 0 ? Tr("Kopiowanie zatrzymane, czeka gier: ") + czeka : dobrze ? Tr("Wszystkie wybrane zapisy mają aktualną kopię") : Tr("Gry z nowymi zapisami do skopiowania: ") + czeka;
                d = Tr("Gry i foldery: ") + gry.Count(x => x.Pilnowana) + " · " + Tr("ostatnia zmiana w kopii ") + Kiedy(gry.Max(x => x.Ostatnia)) + " · " + Mb(gry.Sum(x => x.Rozmiar + x.Historia)) + " · " + Path.GetPathRoot(silnik.VaultRoot);
            }
            stanT.Text = t; Napis(stanD, d); bStan.Visibility = b == null ? Visibility.Collapsed : Visibility.Visible; if (b != null) ((TextBlock)bStan.Content).Text = b; stanCzyn = c;
            pasek.Background = dobrze ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12); pasek.BorderBrush = dobrze ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D); if (b == null && !silnik.StaryDziala) kolo.Pracuje(); else kolo.Ustaw(dobrze ? IkOk : IkTarcza, dobrze ? B(0x15, 0xA0, 0x6B) : B(0xB4, 0x7A, 0x12));
        }
        // bez wybranych gier przycisk najpierw pyta, co kopiować
        void Skopiuj() { if (silnik.GamesCount == 0 && silnik.NoweIle > 0) { rama.Pokaz(); WybierzNowe(); } else silnik.KopiujWszystko(); }
        void WybierzNowe()
        {
            win.Cursor = Cursors.Wait; Napis(stanD, Tr("Liczę rozmiary…"));
            Task.Run(() => silnik.DoWyboru()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; Stan(); if (t.IsFaulted || t.Result.Count == 0) return;
                var l = WybierzGry(Tr("Co kopiować?"), t.Result, Tr("Kopiuj zaznaczone"), Tr("Odznacz to, co nie jest grą. Odznaczone będą pomijane. Największe są na górze."), true); if (l == null) return;
                silnik.Wybrane(l, t.Result.Except(l).ToList());
            })));
        }
        void Braki()
        {
            var l = silnik.Braki; if (l.Count == 0) { Komunikat(Tr("Czego brakuje?"), silnik.Przeszukane ? Tr("Niczego. Każdy folder, który wygląda na zapisy gry, ma kopię.") : Tr("Jeszcze szukam. Zajrzyj tu za chwilę.")); return; }
            var w = Pytanie(Tr("Czego brakuje?"), Tr("Te foldery wyglądają na zapisy, ale nie mają kopii. Jeśli to gra, dodaj folder."), l.Select(x => x.Key + "  (" + x.Value + ")").ToList(), Tr("Dodaj folder"), null, Tr("Zamknij")); if (w == "Yes") zDodaj.Pokaz();
        }

        // ---------- 2. dodaj ----------
        StackPanel reczneRows;
        UIElement WidokDodaj()
        {
            Border Kaf(string ik, Brush k, string t, string o, string b, Action a) { var g = Siatka(50, 30, -1, 40); var c = Kolo(ik, k, 44); c.HorizontalAlignment = HorizontalAlignment.Left; Dodaj(g, c, 0); var tt = T(t, 17, Fg, FontWeights.SemiBold); tt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, tt, 1); var op = T(o, 14, Dim); op.Margin = new Thickness(0, 5, 0, 0); Dodaj(g, op, 2); var bt = Btn(b, a); bt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, bt, 3); return Karta(g); }
            var kaf = Kolumny(Kaf(IkGra, B(0x7C, 0x3A, 0xED), Tr("Gra albo program"), Tr("Wskaż skrót lub plik .exe. Folder z zapisami znajdę sam."), Tr("Wybierz skrót…"), DodajSkrot), Kaf(IkFolder, B(0x0E, 0x9F, 0xB5), Tr("Folder z zapisami"), Tr("Gdy wiesz, gdzie gra trzyma zapisy."), Tr("Wybierz folder…"), () => DodajFolder(false)), Kaf(IkOko, B(0x15, 0xA0, 0x6B), Tr("Dowolny folder do pilnowania"), Tr("Na przykład dokumenty, zdjęcia albo projekty."), Tr("Wybierz folder…"), () => DodajFolder(true)));
            var lis = Siatka(34, -1, 42); Dodaj(lis, Tytul(Tr("Dodane ręcznie i pomijane")), 0); reczneRows = new StackPanel(); Dodaj(lis, Przewijane(reczneRows), 1); var bp = Btn(Tr("Pomijaj folder…"), () => { var d = WybierzFolder(Tr("Którego folderu nie kopiować?"), null); if (d != null) { silnik.Pomijaj(d); OdswiezReczne(); } }); bp.VerticalAlignment = VerticalAlignment.Bottom; bp.ToolTip = Tr("Istniejąca kopia zostaje, nowe zapisy z tego folderu nie będą kopiowane."); Dodaj(lis, bp, 2);
            var k2 = Karta(lis); k2.Margin = new Thickness(18, 14, 18, 0); var s = Siatka(205, -1); Dodaj(s, kaf, 0); Dodaj(s, k2, 1); return s;
        }
        UIElement StopkaDodaj()
        {
            var d = Stopka(); var b = WPrawo(Btn(Tr("Przeszukaj dyski teraz"), () => { silnik.Przeszukaj(); zGry.Pokaz(); })); b.Margin = new Thickness(0); d.Children.Add(b);
            d.Children.Add(autoGry = Ptaszek(Dwa(Tr("Rozpoznawaj gry samo"), Tr("Program na pełnym ekranie to gra. Zapisów szukam dopiero po wyjściu z niej, więc gra nie zwalnia.")), silnik.AutoDetectGames, on => { silnik.AutoDetectGames = on; silnik.Ustaw("AutoDetectGames", on); })); return d;
        }
        CheckBox autoGry;
        void OdswiezReczne()
        {
            Zaznacz(autoGry, silnik.AutoDetectGames); reczneRows.Children.Clear(); var l = silnik.Reczne(); if (l.Count == 0) reczneRows.Children.Add(T(Tr("Nic. Gry z typowych miejsc znajduję sam."), 14, Dim));
            foreach (var x in l)
            {
                var y = x; var w = new DockPanel { Height = 44 }; var b = WPrawo(Maly(Tr("Usuń z listy"), () => { silnik.UsunZListy(y.Key, y.Value); OdswiezReczne(); })); b.Margin = new Thickness(12, 0, 4, 0); w.Children.Add(b); bool gl = y.Key.EndsWith("RootDirs");
                w.Children.Add(WPrawo(T(y.Key == "ExcludedDirs" ? Tr("pomijany") : TypNazwa(y.Key.StartsWith("Work") ? "work" : y.Key.StartsWith("User") ? "user" : "game") + (gl ? Tr(" · każdy podfolder osobno") : ""), 14, y.Key == "ExcludedDirs" ? Warn : Dim))); w.Children.Add(Dwa(Path.GetFileName(y.Value.TrimEnd('\\')), y.Value)); reczneRows.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w });
            }
        }
        void DodajSkrot()
        {
            var o = new Microsoft.Win32.OpenFileDialog { Title = Tr("Wybierz skrót albo program"), Filter = Tr("Skróty i programy") + "|*.lnk;*.exe", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop), DereferenceLinks = false }; if (o.ShowDialog(win) != true) return;
            var exe = o.FileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Okna.CelSkrotu(o.FileName) : o.FileName; if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { Komunikat(Tr("Dodaj grę"), Tr("Ten skrót nie prowadzi do programu. Wskaż plik .exe gry albo folder z zapisami.")); return; }
            win.Cursor = Cursors.Wait;
            Task.Run(() => silnik.SzukajZapisow(exe)).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; var l = t.IsFaulted ? new List<string>() : t.Result; var n = l.Where(x => !silnik.Objety(x)).ToList();
                if (l.Count == 0) { Komunikat(Tr("Dodaj grę"), Tr("Nie znalazłem folderu z zapisami. Wskaż go przyciskiem „Folder z zapisami”.")); return; }
                if (n.Count == 0) { Komunikat(Tr("Dodaj grę"), Tr("Zapisy tej gry mają już kopię.")); return; }
                int w = Wybor(Tr("Co to jest?"), string.Join("\n", n), new[] { (Tr("Gra"), Tr("Kopia trafi do gier.")), (Tr("Program do pracy"), Tr("Kopia trafi do folderu Praca.")) }, Tr("Dodaj")); if (w < 0) return;
                int ok = n.Count(x => silnik.Dodaj(x, w == 1 ? "work" : "game", false)); OdswiezReczne(); Komunikat(Tr("Dodaj grę"), ok == n.Count ? Tr("Dodane. Pierwsza kopia zrobi się za chwilę.") : Tr("Nie udało się zapisać listy gier. Powód jest w Dzienniku."));
            })));
        }
        void DodajFolder(bool pilnowany)
        {
            var d = WybierzFolder(pilnowany ? Tr("Którego folderu pilnować?") : Tr("Gdzie gra trzyma zapisy?"), null); if (d == null) return; string typ = "user";
            if (Silnik.WKopii(silnik, d)) { Komunikat(Tr("Dodaj folder"), Tr("To jest folder kopii. Wybierz folder z zapisami.")); return; }
            if (!pilnowany) { int t = Wybor(Tr("Co to jest?"), d, new[] { (Tr("Gra"), Tr("Kopia trafi do gier.")), (Tr("Program do pracy"), Tr("Kopia trafi do folderu Praca.")) }, Tr("Dalej")); if (t < 0) return; typ = t == 1 ? "work" : "game"; }
            var pod = FileX.SafeDirs(d); int g = pod.Length == 0 ? 0 : Wybor(Tr("Co jest w środku?"), d, new[] { (Tr("Jedna gra albo jeden projekt"), Tr("Cały folder to jedna kopia.")), (Tr("Wiele, każdy w swoim podfolderze"), Tr("Podfoldery: ") + pod.Length + Tr(". Nowe dojdą same.")) }, Tr("Dodaj")); if (g < 0) return;
            if (g == 1 ? silnik.Glowny(d, typ) : silnik.Objety(d)) { Komunikat(Tr("Dodaj folder"), Tr("Ten folder ma już kopię.")); return; }
            bool ok = silnik.Dodaj(d, typ, g == 1); OdswiezReczne(); Komunikat(Tr("Dodaj folder"), ok ? Tr("Dodane. Pierwsza kopia zrobi się za chwilę.") : Tr("Nie udało się zapisać listy gier. Powód jest w Dzienniku."));
        }

        // ---------- 3. ustawienia (działają od razu) ----------
        RadioButton[] rTryb, rUsun; CheckBox cMuzyka, cUsun, cPraca, cObs, cDruga, cZip; TextBlock tGry, tPraca, tObs, tDruga; Button bDruga; readonly List<Action> liczby = new List<Action>(); bool wczytuje;
        UIElement WidokUstawienia()
        {
            StackPanel Sp(UIElement tyt, params UIElement[] e) { var s = new StackPanel(); s.Children.Add(tyt); foreach (var x in e) s.Children.Add(x); return s; }
            Action Raz(Action a) => () => { if (!wczytuje) a(); };
            RadioButton Tryb(string v, string t, string o) => Kropka("tryb", t, o, Raz(() => { silnik.SyncMode = v; silnik.Ustaw("SyncMode", v); })); RadioButton Pol(string v, string t) => Kropka("usun", t, null, Raz(() => { silnik.DeletionPolicy = v; silnik.Ustaw("DeletionPolicy", v); }));
            rTryb = new[] { Tryb("onchange", Tr("Od razu po zmianie"), "…"), Tryb("1min", Tr("Co 1 minutę"), null), Tryb("5min", Tr("Co 5 minut"), null) }; rUsun = new[] { Pol("keep", Tr("Zostaw w kopii")), Pol("mirror", Tr("Usuń też z kopii")), Pol("ask", Tr("Zapytaj mnie")) };
            cUsun = Ptaszek(T(Tr("Zauważaj usunięte pliki"), 14.5), true, on => { silnik.SyncDeletions = on; silnik.Ustaw("SyncDeletions", on); foreach (var r in rUsun) r.IsEnabled = on; }); cUsun.Height = 29;
            cMuzyka = Ptaszek(T(Tr("Także inne"), 14.5), false, silnik.UstawMuzyke); cMuzyka.Height = 29; cMuzyka.ToolTip = Tr("Projekty Cubase, Ableton, FL Studio i innych programów oraz nagrania zapisane, gdy taki program działa. Trafiają do folderu Praca.");
            FrameworkElement Miejsce(UIElement lewo, TextBlock sciezka, string typ) { var w = new DockPanel { Height = 47 }; var b = WPrawo(Maly(Tr("Zmień…"), () => ZmienMiejsce(typ, sciezka.Text))); b.Margin = new Thickness(6, 0, 0, 0); w.Children.Add(b); w.Children.Add(lewo); return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = w }; }
            UIElement Napisy(string t, out TextBlock s) { var x = Dwa(t, "", 14.5); s = (TextBlock)x.Children[1]; return x; }
            var cGry = Ptaszek(Napisy(Tr("Gry"), out tGry), true, on => { }); cGry.IsHitTestVisible = cGry.Focusable = false; ((Border)((DockPanel)cGry.Content).Children[0]).Opacity = 0.5;
            cPraca = Ptaszek(Napisy(Tr("Praca"), out tPraca), true, on => { silnik.VaultEnabled["work"] = on; silnik.Ustaw("VaultWorkEnabled", on); silnik.Przeszukaj(); }); cObs = Ptaszek(Napisy(Tr("Obserwowane"), out tObs), true, on => { silnik.VaultEnabled["user"] = on; silnik.Ustaw("VaultUserEnabled", on); silnik.Przeszukaj(); });
            cPraca.ToolTip = cObs.ToolTip = Tr("Wyłączenie zatrzymuje nowe kopie. Istniejące zostają.");
            tDruga = Linijka("", 13, Dim); tDruga.Margin = new Thickness(4, 5, 0, 7); bDruga = Maly(Tr("Wybierz miejsce…"), () => MiejsceDrugiej(false));
            cDruga = Ptaszek(T(Tr("Także w drugim miejscu"), 14.5), false, on => { if (on && silnik.NucPath.Length == 0) { UstawDruga(false); MiejsceDrugiej(true); } else UstawDruga(on); }); cDruga.Height = 29; cDruga.ToolTip = Tr("Kopie gier trafiają też tam – tylko nowe i nowsze pliki, nic nie jest usuwane.");
            UIElement Liczba(string t, int[] w, string jedn, Func<int> czytaj, Action<int> pisz)
            {
                var d = new DockPanel { Height = 36 }; string N(int v) => v + jedn; var b = Lista(w.Select(N).ToArray(), 0, i => pisz(w[i])); b.Margin = new Thickness(0); d.Children.Add(WPrawo(b)); var x = T(t, 14); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); liczby.Add(() => ((TextBlock)b.Content).Text = N(czytaj()) + " ▾"); return d;
            }
            var lim = Sp(Tytul(Tr("Limity"), IkUst, B(0xCA, 0x8A, 0x04)), Liczba(Tr("Wersji każdego pliku"), new[] { 3, 5, 10, 20, 50, 100 }, "", () => silnik.KeepVersions, v => { silnik.KeepVersions = v; silnik.Ustaw("KeepVersions", v); }), Liczba(Tr("Największy plik – gry"), new[] { 50, 100, 200, 500, 1000, 2000 }, " MB", () => silnik.MaxFileMB, v => { silnik.MaxFileMB = v; silnik.Ustaw("MaxFileMB", v); }), Liczba(Tr("Największy plik – praca"), new[] { 200, 500, 1000, 2048, 4096, 8192 }, " MB", () => silnik.MaxFileMBWork, v => { silnik.MaxFileMBWork = v; silnik.Ustaw("MaxFileMBWork", v); }),
                Liczba(Tr("Pełne sprawdzenie co"), new[] { 15, 30, 60, 120, 240 }, " min", () => silnik.PollEverySec / 60, v => { silnik.PollEverySec = v * 60; silnik.Ustaw("PollEverySec", v * 60); }), Liczba(Tr("Szukanie nowych gier co"), new[] { 15, 30, 60, 120, 240 }, " min", () => silnik.RediscoverMin, v => { silnik.RediscoverMin = v; silnik.Ustaw("RediscoverMin", v); }));
            var zb = new StackPanel { Orientation = Orientation.Horizontal }; zb.Children.Add(Btn(Tr("Zapisz do ZIP…"), ZapiszZip)); zb.Children.Add(Btn(Tr("Wczytaj ZIP…"), WczytajZip)); cZip = Ptaszek(T(Tr("Razem ze starszymi wersjami"), 14.5), false, on => { }); cZip.Height = 32;
            Grid Kol(double h, UIElement a, UIElement b) { var g = Siatka(h, -1); Dodaj(g, Karta(a), 0); Dodaj(g, Karta(b, 12), 1); return g; }
            return Kolumny(Kol(208, Sp(Tytul(Tr("Kiedy kopiować"), IkZegar, B(0x7C, 0x3A, 0xED)), rTryb.Cast<UIElement>().Concat(new[] { cMuzyka }).ToArray()), Sp(Tytul(Tr("Gdy usuniesz zapis w grze"), IkKosz, B(0xB4, 0x45, 0x7A)), new UIElement[] { cUsun }.Concat(rUsun).ToArray())),
                Kol(210, Sp(Tytul(Tr("Gdzie leżą kopie"), IkFolder, B(0x0E, 0x9F, 0xB5)), Miejsce(cGry, tGry, "game"), Miejsce(cPraca, tPraca, "work"), Miejsce(cObs, tObs, "user")), Sp(Tytul(Tr("Druga kopia"), IkPc, B(0x15, 0xA0, 0x6B)), cDruga, tDruga, bDruga)), Kol(245, lim, Sp(Tytul(Tr("Na inny komputer"), IkZip, B(0x7C, 0x3A, 0xED)), zb, cZip)));
        }
        void UstawDruga(bool on) { silnik.MirrorToNuc = on; silnik.Ustaw("MirrorToNuc", on); OdswiezUstawienia(); }
        UIElement StopkaUstawienia()
        {
            var d = Stopka(); d.Children.Add(WPrawo(T(Tr("Zmiany działają od razu"), 13, Dim)));
            d.Children.Add(rama.StartWindows()); d.LastChildFill = false; return d;
        }
        void OdswiezUstawienia()
        {
            wczytuje = true;
            rTryb[silnik.SyncMode == "1min" ? 1 : silnik.SyncMode == "5min" ? 2 : 0].IsChecked = true; rUsun[silnik.DeletionPolicy == "mirror" ? 1 : silnik.DeletionPolicy == "ask" ? 2 : 0].IsChecked = true; Zaznacz(cUsun, silnik.SyncDeletions); foreach (var r in rUsun) r.IsEnabled = silnik.SyncDeletions;
            ((TextBlock)((StackPanel)((DockPanel)rTryb[0].Content).Children[1]).Children[1]).Text = Tr("najwyżej raz na ") + (silnik.OnChangeMinIntervalSec < 60 ? silnik.OnChangeMinIntervalSec + " s" : silnik.OnChangeMinIntervalSec / 60 + " min");
            Zaznacz(cMuzyka, silnik.ProjektyMuzyczne); Zaznacz(cPraca, silnik.VaultEnabled["work"]); Zaznacz(cObs, silnik.VaultEnabled["user"]); Napis(tGry, silnik.VaultRoot); Napis(tPraca, silnik.WorkVaultRoot); Napis(tObs, silnik.UserVaultRoot);
            Zaznacz(cDruga, silnik.MirrorToNuc); Napis(tDruga, silnik.NucPath.Length == 0 ? Tr("Folder nie jest wybrany") : silnik.NucPath); foreach (var a in liczby) a();
            rama.OdswiezStart(); wczytuje = false;
        }
        // drugie miejsce: inny dysk, USB, dysk sieciowy albo folder wpisany jako \\komputer\folder. Próba zapisu idzie poza wątkiem okna, bo wyłączony komputer w sieci odpowiada długo
        async void MiejsceDrugiej(bool wlacz)
        {
            try
            {
                string f = silnik.NucPath, blad = null;
                while (true)
                {
                    var t = new TextBox { Text = f, FontSize = 16, Foreground = Fg, CaretBrush = Fg, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }; t.Loaded += (s, e) => { t.Focus(); t.SelectAll(); };
                    var sp = new StackPanel(); sp.Children.Add(T(Tr("Inny dysk, dysk USB, dysk sieciowy albo folder na innym komputerze."), 14.5, Dim)); sp.Children.Add(new Border { CornerRadius = new CornerRadius(10), BorderBrush = VelivoTlo.K(0x5A, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Height = 40, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 12, 0, 10), Child = t });
                    sp.Children.Add(T(blad ?? Tr("Folder w sieci wpisz tak: ") + @"\\komputer\folder", 13.5, blad == null ? Dim : Hot)); int w = Okienko(Tr("Gdzie robić drugą kopię?"), sp, 720, blad == null ? 280 : 340, (Tr("Anuluj"), 0, false, false), (Tr("Przeglądaj…"), 2, false, false), (Tr("Użyj tego miejsca"), 1, true, false));
                    if (w != 1 && w != 2) return; f = t.Text.Trim().Trim('"'); blad = null; if (w == 2) { f = WybierzFolder(Tr("Gdzie robić drugą kopię?"), Path.IsPathRooted(f) ? f : null) ?? f; continue; }
                    win.Cursor = Cursors.Wait; try { var cel = f; var proba = Task.Run(() => silnik.ProbaDrugiej(cel)); blad = await Task.WhenAny(proba, Task.Delay(20000)) == proba ? await proba : Tr("To miejsce nie odpowiada. Sprawdź, czy ten komputer albo dysk jest włączony."); } finally { win.Cursor = null; }
                    if (blad == null) break;
                }
                silnik.NucPath = f; silnik.Ustaw("NucPath", f); if (wlacz) UstawDruga(true); else OdswiezUstawienia();
            }
            catch (Exception ex) { Dziennik(ex.Message, Waga.Blad); }
        }
        void ZmienMiejsce(string typ, string teraz)
        {
            var f = WybierzFolder(Tr("Gdzie trzymać kopie?"), teraz); if (f == null || f.Equals(teraz, StringComparison.OrdinalIgnoreCase)) return;
            if (!DobreMiejsce(f) || !Zapytaj(Tr("Zmienić miejsce kopii?"), f + "\n\n" + Tr("Dotychczasowe kopie zostają w starym folderze i nie są przenoszone. W nowym kopie zaczną się od początku."), Tr("Zmień"))) return;
            silnik.ZmienMiejsce(typ, f); OdswiezUstawienia();
        }
        bool DobreMiejsce(string f)
        {
            if (Silnik.RamDysk(f)) { Komunikat(Tr("Gdzie trzymać kopie?"), Tr("To jest dysk w pamięci RAM. Jego zawartość znika po wyłączeniu komputera, więc kopie by przepadły. Wybierz zwykły dysk.")); return false; }
            try { Directory.CreateDirectory(f); var p = Path.Combine(f, ".velivo-proba"); File.WriteAllText(p, ""); File.Delete(p); return true; } catch (Exception ex) { Komunikat(Tr("Gdzie trzymać kopie?"), Tr("W tym folderze nie da się zapisywać: ") + ex.Message); return false; }
        }
        void ZapiszZip()
        {
            Task.Run(() => silnik.DoPaczki()).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                if (t.IsFaulted || t.Result.Count == 0) { Komunikat("ZIP", Tr("Nie ma jeszcze żadnej kopii.")); return; }
                var l = WybierzGry(Tr("Które gry zapisać?"), t.Result, Tr("Dalej")); if (l == null || l.Count == 0) return;
                var o = new Microsoft.Win32.SaveFileDialog { Filter = "ZIP|*.zip", FileName = Nazwa + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".zip" }; if (o.ShowDialog(win) == true) silnik.ZapiszZip(l, o.FileName, cZip.IsChecked == true);
            })));
        }
        void WczytajZip()
        {
            var o = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" }; if (o.ShowDialog(win) != true) return; var tmp = Path.Combine(Path.GetTempPath(), "SaveVault-" + Guid.NewGuid().ToString("N")); win.Cursor = Cursors.Wait;
            Task.Run(() => silnik.OtworzZip(o.FileName, tmp)).ContinueWith(t => watek.BeginInvoke(new Action(() =>
            {
                win.Cursor = null; List<Paczka> l = null;
                if (t.IsFaulted) Komunikat("ZIP", Tr("Nie udało się otworzyć: ") + t.Exception.GetBaseException().Message); else if (t.Result == null || t.Result.Count == 0) Komunikat("ZIP", Tr("W tym pliku nie ma kopii zapisów z tego programu."));
                else { l = WybierzGry(Tr("Które gry wczytać?"), t.Result, Tr("Wczytaj")); if (l != null && l.Any(x => x.Jest) && !Zapytaj("ZIP", Tr("Gry, które mają już kopię: ") + l.Count(x => x.Jest) + "\n" + Tr("Obecna kopia trafi do starszych wersji."), Tr("Wczytaj"))) l = null; }
                if (l == null || l.Count == 0) Task.Run(() => FileX.DeleteTree(tmp)); else silnik.WczytajZip(l, tmp);
            })));
        }

        public void Dziennik(string t, Waga w) => rama?.Dziennik(t, w == Waga.Blad ? Hot : w == Waga.Uwaga ? Warn : w == Waga.Dobrze ? Ok : w == Waga.Cicho ? Dim : Fg);
    }
}
