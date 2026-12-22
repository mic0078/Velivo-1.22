using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static VelivoSaveVault.K;

namespace VelivoSaveVault
{
    // okna pytań: jeden wzór (tytuł, treść, przyciski po prawej); wołane też z wątku roboczego - wtedy czekają na odpowiedź
    sealed partial class Okno
    {
        T1 WOknie<T1>(Func<T1> f) => watek.CheckAccess() ? f() : watek.Invoke(f);
        // przyciski: (napis, wynik, główny, usuwa); zamknięcie okna = wynik 0
        int Okienko(string tytul, FrameworkElement tresc, double szer, double wys, params (string t, int w, bool gl, bool us)[] b)
        {
            int wynik = 0; bool widac = win.IsVisible;
            var o = new Window { Title = Nazwa, Icon = win.Icon, Width = Math.Min(szer, SystemParameters.WorkArea.Width - 20), Height = Math.Min(wys, SystemParameters.WorkArea.Height - 20), ResizeMode = ResizeMode.NoResize, ShowInTaskbar = !widac, Topmost = !widac, Background = Win, WindowStartupLocation = widac ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen };
            if (widac) o.Owner = win.OwnedWindows.OfType<Window>().LastOrDefault(x => x.IsVisible) ?? win;
            var g = Siatka(62, -1, 70); g.Width = szer - 16; g.Height = wys - 39; var ty = Linijka(tytul, 20, Fg, FontWeights.SemiBold); ty.Margin = new Thickness(24, 0, 24, 0); ty.VerticalAlignment = VerticalAlignment.Center; Dodaj(g, ty, 0);
            var k = Karta(tresc); k.Margin = new Thickness(24, 0, 24, 0); Dodaj(g, k, 1);
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            foreach (var x in b) { var y = x; var bt = Btn(y.t, () => { wynik = y.w; o.Close(); }, false, y.gl, y.us); bt.IsDefault = y.gl; bt.IsCancel = y.w == 0; r.Children.Add(bt); } Dodaj(g, r, 2);
            o.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; o.ShowDialog(); return wynik;
        }
        static TextBlock Tekst(string t) { var x = T(t, 15); x.VerticalAlignment = VerticalAlignment.Center; return x; }
        static double Wysokosc(string t) => Math.Min(520, 200 + 21 * t.Split('\n').Sum(x => 1 + x.Length / 68));
        // komunikat nie zatrzymuje pracy w tle
        public void Komunikat(string tytul, string tekst) { tekst = tekst.Trim('\n'); if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(() => Komunikat(tytul, tekst))); return; } Okienko(tytul, Przewijane(Tekst(tekst)), 620, Wysokosc(tekst), ("OK", 0, true, false)); }
        bool Zapytaj(string tytul, string tekst, string tak, bool usuwa = false) => Okienko(tytul, Przewijane(Tekst(tekst)), 620, Wysokosc(tekst), (Tr("Anuluj"), 0, false, false), (tak, 1, !usuwa, usuwa)) == 1;
        // wybór jednej z kilku możliwości; -1 = anulowane
        int Wybor(string tytul, string opis, (string t, string o)[] l, string dalej)
        {
            int w = 0; var sp = new StackPanel(); var op = T(opis, 14, Dim); op.MaxHeight = 80; op.TextTrimming = TextTrimming.CharacterEllipsis; op.Margin = new Thickness(4, 0, 0, 6); sp.Children.Add(op);
            for (int i = 0; i < l.Length; i++) { int k = i; var r = Kropka("wybor", l[i].t, l[i].o, () => w = k); r.MinHeight = 46; r.IsChecked = i == 0; sp.Children.Add(r); }
            return Okienko(tytul, Przewijane(sp), 620, Math.Min(520, 225 + l.Length * 52 + 19 * Math.Min(3, opis.Split('\n').Length - 1)), (Tr("Anuluj"), 0, false, false), (dalej, 1, true, false)) == 1 ? w : -1;
        }
        static UIElement ListaTekstow(string opis, IEnumerable<string> l) { var g = new DockPanel(); var o = T(opis, 15); o.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(o, Dock.Top); g.Children.Add(o); var sp = new StackPanel(); foreach (var x in l) { var t = Linijka(x, 13.5, Fg); t.ToolTip = x; t.Margin = new Thickness(0, 3, 6, 3); sp.Children.Add(t); } g.Children.Add(Przewijane(sp)); return g; }
        public string Pytanie(string tytul, string opis, List<string> lista, string tak, string nie, string anuluj) => WOknie(() =>
        {
            var b = new List<(string, int, bool, bool)> { (anuluj, 0, false, false) }; if (nie != null) b.Add((nie, 2, false, false)); b.Add((tak, 1, true, false));
            int w = Okienko(tytul, (FrameworkElement)ListaTekstow(opis, lista), 720, 460, b.ToArray()); return w == 1 ? "Yes" : w == 2 ? "No" : "Cancel";
        });
        public bool UsunacTezKopie(List<(string Gra, string Plik)> pliki) => WOknie(() => Okienko(Tr("Usunąć też z kopii?"), (FrameworkElement)ListaTekstow(Tr("Tych plików nie ma już w grze. W kopii nadal są i można je przywrócić."), pliki.Select(x => x.Gra + ": " + x.Plik)), 720, 460, (Tr("Usuń też z kopii"), 1, false, true), (Tr("Zostaw w kopii"), 0, true, false)) == 1);

        string WybierzFolder(string opis, string teraz)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = opis, SelectedPath = teraz ?? "" }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK && d.SelectedPath.Length > 0 ? d.SelectedPath : null;
        }
        // pierwsze uruchomienie: dyski do wyboru albo własny folder; null = zostaje propozycja
        public string GdzieKopie(string propozycja) => WOknie(() =>
        {
            while (true)
            {
                string w = propozycja; var sp = new StackPanel(); var o = T(Tr("Najlepiej dysk inny niż ten z Windows. Pytam tylko raz, potem zmienisz to w Ustawieniach."), 14, Dim); o.Margin = new Thickness(4, 0, 0, 8); sp.Children.Add(o);
                foreach (var d in Silnik.Dyski()) { var f = Path.Combine(d.Name, "MeSaves"); var r = Kropka("dysk", d.Name.TrimEnd('\\') + "  " + d.VolumeLabel, f + " · " + Tr("wolne ") + FileX.FormatSize(d.AvailableFreeSpace), () => w = f); r.MinHeight = 46; r.IsChecked = f.Equals(propozycja, StringComparison.OrdinalIgnoreCase); sp.Children.Add(r); }
                int k = Okienko(Tr("Gdzie trzymać kopie zapisów?"), Przewijane(sp), 620, 430, (Tr("Inny folder…"), 2, false, false), (Tr("Wybierz"), 1, true, false)); if (k == 0) return null;
                if (k == 2) { w = WybierzFolder(Tr("Gdzie trzymać kopie?"), null); if (w == null) continue; }
                if (DobreMiejsce(w)) return w;
            }
        });

        // starsze wersje jednego pliku
        void OknoWersji(Pozycja p, Plik f)
        {
            var l = Silnik.Wersje(p, f.Rel); FileInfo w = null; var sp = new StackPanel();
            RadioButton Wiersz(DateTime d, long roz, string op, FileInfo x)
            {
                var t = new DockPanel { Height = 38 }; var r = WPrawo(T(Mb(roz), 14, Dim)); r.Width = 95; r.TextAlignment = TextAlignment.Right; r.Margin = new Thickness(12, 0, 0, 0); t.Children.Add(r); t.Children.Add(WPrawo(T(op, 14, Dim))); var dt = T(Kiedy(d), 15, Fg, FontWeights.SemiBold); dt.VerticalAlignment = VerticalAlignment.Center; t.Children.Add(dt);
                var rb = new RadioButton { Content = t, GroupName = "wersje", Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 4, 2), Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 10, new Thickness(12, 0, 12, 0), HorizontalAlignment.Stretch, Wybrane, Jasna) }; rb.Checked += (s, e) => w = x; sp.Children.Add(rb); return rb;
            }
            Wiersz(f.Data, f.Rozmiar, Tr("obecna kopia"), new FileInfo(f.Pelna)); foreach (var x in l) Wiersz(x.LastWriteTime, x.Length, x.Name.Contains(".przed-przywroceniem") ? Tr("sprzed przywrócenia") : Tr("starsza"), x);
            ((RadioButton)sp.Children[l.Count > 0 ? 1 : 0]).IsChecked = true;
            var g = Siatka(28, -1, 26); Dodaj(g, T(Tr("Wybierz, do której chwili wrócić"), 14, Dim), 0); Dodaj(g, Przewijane(sp), 1); var u = T(p.Zrodlo == null ? Tr("Nie wiem, skąd są te zapisy – użyj „Do innego folderu…”") : Tr("Plik wróci do gry, a obecny trafi do starszych wersji."), 13, Dim); u.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, u, 2);
            var b = new List<(string, int, bool, bool)> { (Tr("Anuluj"), 0, false, false) }; if (p.Zrodlo != null && !p.Wlasny) b.Add((Tr("Przywróć tę wersję"), 1, true, false));
            if (Okienko(p.Nazwa + " – " + Path.GetFileName(f.Rel), g, 700, 430, b.ToArray()) == 1 && w != null) silnik.Przywroc(p, new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(f.Rel, w.FullName) }, p.Zrodlo);
        }
        List<Paczka> WybierzGry(string tytul, List<Paczka> gry, string dalej, string opis = null, bool sciezki = false)
        {
            var wyb = new HashSet<Paczka>(gry); var sp = new StackPanel(); var pola = new List<CheckBox>();
            foreach (var x in gry) { var p = x; var c = Ptaszek(Dwa(p.Gra, (sciezki ? Mb(p.Rozmiar) + " · " + p.Baza : TypNazwa(p.Typ) + " · " + Tr("plików: ") + p.Plikow + " · " + Mb(p.Rozmiar)) + (p.Jest ? " · " + Tr("ma już kopię") : "")), true, on => { if (on) wyb.Add(p); else wyb.Remove(p); }); c.Height = 44; if (sciezki) c.ToolTip = p.Baza; pola.Add(c); sp.Children.Add(c); }
            var g = Siatka(-1, 40); if (opis != null) { var gora = new DockPanel(); var o = T(opis, 14, Dim); o.Margin = new Thickness(4, 0, 0, 6); DockPanel.SetDock(o, Dock.Top); gora.Children.Add(o); gora.Children.Add(Przewijane(sp)); Dodaj(g, gora, 0); } else Dodaj(g, Przewijane(sp), 0); var b = Btn(Tr("Zaznacz albo odznacz wszystko"), () => { bool on = wyb.Count < gry.Count; wyb.Clear(); if (on) wyb.UnionWith(gry); foreach (var c in pola) c.IsChecked = on; }); b.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(g, b, 1);
            return Okienko(tytul, g, 700, 480, (Tr("Anuluj"), 0, false, false), (dalej, 1, true, false)) == 1 ? gry.Where(wyb.Contains).ToList() : null;
        }
    }
}
