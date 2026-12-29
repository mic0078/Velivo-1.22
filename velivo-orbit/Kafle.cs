using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔲 układ „Kafle i kule” na każdej planecie, w folderach, na pulpitach, w Koszu i Ustawieniach (właściciel 2026-12-29: „powinien być dostępny wszędzie, gdzie to jest możliwe”, makieta z trzema ekranami i lista kategorii).
    // Na górze najwyżej trzy kafle z tym, co w danym miejscu najważniejsze, pod nimi reszta jako kule. Wybiera się go przyciskiem „Układ”, osobno dla miejsca; w małym oknie zostają orbity. Muzyka i Kino mają własne kafle (WidokiNagran.cs)
    sealed partial class Okno
    {
        const int Kafle = 6; const string OstatnioK = "ost:";
        bool WKaflach => w.Lit == null && !PlanetaNagran && WlasnyUklad() == Kafle && pole.ActualWidth >= 700 && pole.ActualHeight >= 460;
        // jeden kafel: obraz albo rzecz (wtedy koło po lewej jest nią samą, z menu i przeciąganiem), dwa wiersze i najwyżej trzy małe kule po prawej. Zamiast - napis przycisku na dole, który ten kafel zastępuje
        sealed class KafelK { internal ImageSource Obraz; internal Punkt P; internal string T, Pod, Zamiast; internal Action<Point?> A; internal List<Punkt> Male; internal string Folder; }

        // szkło, koło i dwa wiersze; zwraca pole podpisu, bo zawartość folderu liczy się w tle
        TextBlock Kafel(double sx, double y, double kw, double kh, ImageSource obraz, double wKole, string t, string pod, Action<Point?> a, double prawa = 0)
        {
            Button b = null; b = Przycisk("", 15, () => a(new Point(sx, y + kh / 2)), true); b.Template = _kafel; b.Width = kw; b.Height = kh; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(kh * 0.16, 0, 16, 0); var p = new StackPanel { Orientation = Orientation.Horizontal }; double s = kh * 0.68;
            var im = new Image { Source = obraz, Width = s * wKole, Height = s * wKole }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); p.Children.Add(new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s / 2), Background = Kolo.Kula(), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = im }); double sz = Math.Max(40, kw - s - kh * 0.16 - 46 - prawa);
            var n = new StackPanel { Margin = new Thickness(kh * 0.16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; TextBlock drugi = null; foreach (var (x, wi, bold) in new[] { (t, Math.Max(17, kh * (prawa > 0 ? 0.19 : 0.215)), true), (pod, Math.Max(13, kh * 0.13), false) }) { if (x == "") continue; var q = drugi = Kolo.T(x, wi, bold ? FontWeights.Bold : FontWeights.Normal, bold ? null : Kolo.Szary); q.HorizontalAlignment = HorizontalAlignment.Left; n.Children.Add(new Przewijany(q, sz)); }
            p.Children.Add(n); b.Content = p; System.Windows.Automation.AutomationProperties.SetName(b, t); NaPolu(b, sx, y); return drugi;
        }

        // kto ostatnio był używany: programy z tego miejsca, najświeższe pierwsze
        List<Punkt> OstatnioTu()
        {
            var l = Wszystko.Where(r => r.Program && U.Lezy(r, w.Id)).ToList(); GryZeSklepow.DopiszGrane(l);
            return l.Where(r => r.Ostatnio.Year > 2000).OrderByDescending(r => r.Ostatnio).Take(8).Select(r => new Punkt { R = r, Pod = Dawno(r.Ostatnio, DateTime.Today), A = p => Otworz(r, p) }).ToList();
        }
        // wieniec z tym samym, co na kaflu, tylko więcej; obraz każdej rzeczy dochodzi, gdy jest gotowy
        void Wieniec(string t, List<Punkt> l, Point? p)
        {
            if (l.Count == 0) { Powiedz(Tr("Tu jeszcze nic nie ma")); return; } Krag(p ?? Srodek(), t, l.Select(x => (NazwaPunktu(x), (Action)(() => x.A(Srodek())))).ToList(), true, l.Select(x => "").ToArray());
            var k = nakladka.Children.OfType<Kolo>().ToList(); for (int i = 0; i < l.Count && i < k.Count; i++) { var kk = k[i]; var r = l[i].R; if (r.Ikona != null) kk.Obraz(r.Ikona); else DajIkone(r, z => { if (z != null) kk.Obraz(z); }); if (l[i].Pod != null) kk.Dopisz(l[i].Pod); }
        }

        // co w tym miejscu najważniejsze (lista zatwierdzona przez właściciela 2026-12-29)
        List<KafelK> KafleTu(List<Punkt> l)
        {
            var k = new List<KafelK>(); ImageSource Rys(string n) => Kolo.Rysunek(n);
            void D(string rys, string t, string pod, Action<Point?> a, string zamiast = null) => k.Add(new KafelK { Obraz = Rys(rys), T = Tr(t), Pod = Tr(pod), A = a, Zamiast = zamiast == null ? null : Tr(zamiast) });
            void Zarzadca1() => D("programy", "Zarządca programów", "sprawdź albo odinstaluj program", p => OtworzProgramy(), "Zarządca programów");
            void Ostatnie(string t, string pod, string pusto) { var o = OstatnioTu(); k.Add(new KafelK { Obraz = Rys("u-ostatnio"), T = Tr(t), Pod = Tr(o.Count == 0 ? pusto : pod), Male = o.Take(3).ToList(), A = p => Wieniec(Tr(t), o, p) }); }
            void Uzywane1() => Ostatnie("Ostatnio używane", "kliknij, żeby zobaczyć więcej", "pojawią się po pierwszym użyciu");
            if (w.T == Typ.Miejsce)
            {
                if (w.Id == "gry") { Ostatnie("Ostatnio grane", "kliknij, żeby grać dalej", "pojawią się po pierwszej grze"); D("o-dodaj", "Dodaj grę", "wybierz, co ma tu leżeć", p => DodajDo(w.Id), "Dodaj"); }
                else if (w.Id == "internet") { Uzywane1(); D("p-tarcza", "Internet i sieć domowa", "włącz albo odetnij", p => OtworzWylacznik()); }
                else if (w.Id == "praca") { Uzywane1(); D("ksiazki", "Dokumenty", "twój folder z dokumentami", p => { var f = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); if (f == "") Powiedz(Tr("Tu jeszcze nic nie ma")); else Otworz(new Rzecz { Id = f.ToLowerInvariant(), Nazwa = Tr("Dokumenty"), Otworz = f, Folder = true }, p ?? Srodek()); }); }
                else if (w.Id == PlanetaPlikow) { var n = PunktyNowe(8); k.Add(new KafelK { Obraz = Rys("l-nowe"), T = Tr("Najnowsze pliki"), Pod = Tr(n.Count == 0 ? "pobrane i zapisane pojawią się tutaj" : "kliknij, żeby zobaczyć więcej"), Male = n.Take(3).ToList(), A = p => Wieniec(Tr("Najnowsze pliki"), n, p) }); D("pliki", "Ładownia", "wszystkie pliki i dyski", p => OtworzLadownie("")); }
                else if (w.Id == "komputer") { D("p-suwaki", "Ustawienia Windows", "ekran, dźwięk, sieć i reszta", p => Ustawienia(p ?? Srodek())); Zarzadca1(); }
                else if (w.Id == "programy") { Uzywane1(); Zarzadca1(); }
                else if (w.Id == "skroty" && l.Any(x => x.Miejsce != null)) foreach (var x in l.Where(x => x.Miejsce != null).Take(3)) k.Add(new KafelK { P = x, T = x.T, Pod = Ile(Wszystko.Count(r => U.Lezy(r, x.Miejsce)), "rzecz", "rzeczy", "rzeczy"), A = p => x.A(p ?? Srodek()) });
                else if (w.Id == "rozmowy") { Uzywane1(); D("o-dodaj", "Dodaj program", "wybierz, co ma tu leżeć", p => DodajDo(w.Id), "Dodaj"); }
                else { if (w.Id == "skroty" || l.Any(x => x.R?.Program == true)) Uzywane1(); D("o-dodaj", "Dodaj", "wybierz, co ma tu leżeć", p => DodajDo(w.Id), "Dodaj"); }
            }
            else if (w.T == Typ.Folder || w.T == Typ.Pulpit) foreach (var x in l.Where(x => x.R?.Folder == true).Take(3)) k.Add(new KafelK { P = x, T = NazwaPunktu(x), Pod = Reszta(x) ?? " ", A = p => x.A(p ?? Srodek()), Folder = Reszta(x) == null ? x.R.Id : null });
            else if (w.T == Typ.Kosz) { if (l.Count > 0) { D("u-odnowa", "Przywróć wszystko", "każda rzecz wróci na swoje miejsce", p => PrzywrocKosz(), "Przywróć wszystko"); D(RysunekKosza, "Opróżnij kosz", "usunie na zawsze, najpierw zapytam", p => OproznijKosz(), "Opróżnij kosz"); } }
            else if (w.T == Typ.Usuniete) { if (l.Count > 0) D("u-odnowa", "Przywróć wszystko", "najpierw zapytam", p => Pytanie(Tr("Przywrócić wszystko? Każda rzecz wróci na swoją planetę."), Tr("Przywróć wszystko"), () => { foreach (var r in Wszystko) U.Usuniete.Remove(r.Id); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); })); Zarzadca1(); }
            else if (w.T == Typ.WTle) { D("u-okna", "Otwarte programy", "te, które mają okno", p => Otwarte()); Zarzadca1(); }
            else foreach (var x in l.Take(2)) { int i = (x.T ?? "").IndexOf(": ", StringComparison.Ordinal); k.Add(new KafelK { P = x, Obraz = x.Obraz ?? x.R?.Ikona, T = i > 0 ? x.T.Substring(0, i) : NazwaPunktu(x), Pod = i > 0 ? x.T.Substring(i + 2).Replace('\n', ' ') : x.Pod ?? "", A = p => x.A(p ?? Srodek()) }); }
            return k;
        }
        string OpisKafli(List<Punkt> l)
        {
            if (w.Blad != null) return w.Blad; if (w.T == Typ.Folder && w.Tresc == null) return Tr("Czytam…"); if (w.T == Typ.Kosz && kosz == null || w.T == Typ.WTle && wTle == null) return Tr("Sprawdzam…"); if (w.Filtr != "") return Tr("Znalezione: ") + l.Count; if (w.T == Typ.Miejsce && w.Id == "gry") return Tr("Gry na tym komputerze: ") + l.Count;
            if (w.T == Typ.Folder && w.Sciezka == null) return Tr("Dyski: ") + l.Count; int fo = l.Count(x => x.R?.Folder == true); return (w.T == Typ.Folder || w.T == Typ.Pulpit) && fo > 0 ? Ile(fo, "folder", "foldery", "folderów") + (l.Count > fo ? " · " + Ile(l.Count - fo, "rzecz", "rzeczy", "rzeczy") : "") : Ile(l.Count, "rzecz", "rzeczy", "rzeczy");
        }
        // drugi wiersz nazwy: ile zostało na dysku
        static string Reszta(Punkt x) { var n = x.R?.Folder == true ? x.R.Nazwa : ""; int i = n.IndexOf('\n'); return i < 0 ? null : n.Substring(i + 1); }
        string PodpisKul() => w.T == Typ.Folder && w.Sciezka == null ? Tr("Pozostałe dyski") : w.T == Typ.Folder || w.T == Typ.Pulpit ? Tr("Pliki w tym folderze") : w.T == Typ.Kosz || w.T == Typ.Usuniete ? Tr("Co tu leży") : w.T == Typ.WTle ? Tr("Działa po cichu") : w.T != Typ.Miejsce ? Tr("Pozostałe") : w.Id == "gry" ? Tr("Wszystkie gry") : Tr("Na planecie ") + w.Tytul;

        bool RysujKafle(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            if (!WKaflach) return false; naNagranie.Clear(); SluchajNagran(); widacNagran = wszystkichNagran = 0; srSrodka = 0; naSrodkuK = null; galaktykaMiesci = 0; var l = Pasujace(); var k = KafleTu(w.Filtr == "" ? l : Punkty());
            double y = Naglowek(W, H, w.Tytul, OpisKafli(l)) + H * 0.02, kh = Math.Max(76, Math.Min(130, H * 0.135)), od = Math.Min(35, W * 0.018); int n = k.Count;
            if (n > 0)
            {
                double kw = Math.Min(n > 2 ? 470 : 600, (W - 60 - (n - 1) * od) / n), s = kh * 0.68, m = kh * 0.44; for (int i = 0; i < n; i++)
                {
                    var x = k[i]; double sx = W / 2 + (i - (n - 1) / 2.0) * (kw + od), cy = y + kh / 2; int ile = x.Male == null || kw - s - kh * 0.16 - 46 - 3 * (m + 8) < 150 ? 0 : x.Male.Count; var pod = Kafel(sx, y, kw, kh, x.Obraz, 0.62, x.T, x.Pod, x.A, ile * (m + 8));
                    bool zywy = x.P != null && (x.P.R != null || x.P.Miejsce != null); if (zywy) KulaNaPolu(x.P, s, new Point(sx - kw / 2 + kh * 0.16 + s / 2, cy), stare, skad, i, rozwin, true);
                    for (int j = 0; j < ile; j++) KulaNaPolu(x.Male[j], m, new Point(sx + kw / 2 - 18 - m / 2 - (ile - 1 - j) * (m + 8), cy), stare, skad, j, false, true, OstatnioK + x.Male[j].R.Id);
                    if (x.Folder != null) { var ten = w; PoliczFolder(x.P.R, t => { if (w == ten && t != null) pod.Text = t; }); }
                }
                y += kh + H * 0.022;
            }
            // to, co stoi na kaflu, nie stoi drugi raz pod nim; przy szukaniu kule pokazują wszystko, co pasuje
            if (w.Filtr == "") { var na = new HashSet<Punkt>(k.Where(x => x.P != null).Select(x => x.P)); l = l.Where(x => !na.Contains(x)).ToList(); } if (w.Pokaz != null && w.Tresc != null) { int i = l.FindIndex(x => x.R?.Id == w.Pokaz); w.Pokaz = null; if (i > 0) w.Obrot = i; } if (w.Obrot >= l.Count) w.Obrot = 0;
            bool film = w.T == Typ.Folder || w.T == Typ.Pulpit || w.T == Typ.Miejsce; var bez = new HashSet<string>(k.Where(x => x.Zamiast != null).Select(x => x.Zamiast)); bool czyste = l.Count > 0 || n == 0 || w.Filtr != "";
            KulePodKaflami(W, H, y, czyste ? PodpisKul() : null, l, czyste, bez, (x, d, p, nr) => { if (film && x.R != null && !x.R.Program && !x.R.Folder && DoBiblioteki(x.R.Otworz)) KulaNagrania(x.R.Otworz, NazwaPunktu(x), d, p, q => x.Pod ?? (q?.Dl > 0 ? Zegarowo(q.Dl) : ""), z => x.A(z.Srodek), stare, skad, nr, rozwin, x.R); else KulaNaPolu(x, d, p, stare, skad, nr, rozwin); }); return true;
        }
        // kula z pełną obsługą: klik, menu, przeciąganie, ikona, obwódka działającego; sama - bez napisu, bo stoi on obok albo w dymku
        void KulaNaPolu(Punkt x, double d, Point m, Dictionary<string, Point> stare, Point skad, int nr, bool rozwin, bool sama = false, string klucz = null)
        {
            var k = new Kolo(d, x.R != null ? Kolo.TloProgram : Kolo.TloMiejsce, Kolo.Linia) { Klucz = klucz ?? (x.R != null ? "r:" + x.R.Id : x.Miejsce != null ? "m:" + x.Miejsce : "x:" + x.T), R = x.R, Miejsce = x.Miejsce }; var o = x.R != null ? x.R.Ikona : x.Obraz; var n = x.R == null && x.Miejsce == null ? x.T : NazwaPunktu(x);
            string pod = x.Pod ?? Reszta(x) ?? (w.T == Typ.Kosz || w.T == Typ.Miejsce && x.R?.Program == true && x.R.Ostatnio > DateTime.Today.AddDays(-30) || w.T == Typ.Folder && x.R?.Folder == false && x.R.Ostatnio > DateTime.Today.AddDays(-7) ? Dawno(x.R.Ostatnio, DateTime.Today) : null);
            if (sama) k.Sama(o, n, d * (x.Miejsce != null || x.R?.Folder == true ? 0.72 : 0.62)); else { k.Tresc(o, n, d * 0.42, Math.Max(12.5, d * 0.1), d * 0.8, pod != null ? 1 : 2); if (pod != null) k.Dopisz(pod); }
            k.Postaw(pole, m); Podlacz(k, () => x.A(k.Srodek)); if (k.R != null || k.Miejsce != null) Obwod(k); if (k.R != null) ChceIkone(k.R); gdzie[k.Klucz] = m;
            if (stare.TryGetValue(k.Klucz, out var z)) { if ((z - m).Length > 1) k.Wplyn(z, true, 0); } else if (rozwin) k.Wplyn(skad, false, nr * 12);
        }
        // napis, równe rzędy kul i przyciski na dole; wspólne z planetami Muzyka i Kino. Rząd przycisków może mieć dwa wiersze, więc najpierw on
        void KulePodKaflami(double W, double H, double y, string podpis, List<Punkt> l, bool pusto, ICollection<string> bez, Action<Punkt, double, Point, int> kula)
        {
            if (podpis != null && H >= 620) { double pt = Math.Max(15, Math.Min(21, H * 0.022)); NaPolu(new Przewijany(NaTle(Kolo.T(podpis, pt, FontWeights.SemiBold, Kolo.Szary)), W - 60), W / 2, y); y += pt * 1.7; }
            var dol = new List<FrameworkElement>(); if (l.Count > 9 || w.Filtr != "") dol.Add(PoleTutaj(360)); var guz = GuzikiWidoku(15, 320, () => Obroc(Math.Max(1, widacNagran / 2), new Point(0, 0)), l.Count).Where(b => bez?.Contains(Napis(b).Text) != true).ToList(); var wiecej = guz.FirstOrDefault(b => Napis(b).Text == Tr("Pokaż więcej")); dol.AddRange(guz); double y1 = RzadDolny(W, H, dol) - 10;
            if (l.Count > 0) Siatka(l, W, y, y1, kula); else if (pusto && w.Blad == null) NaPolu(NaTle(Kolo.T(Tr(w.Filtr != "" ? "Nic tu nie pasuje" : "Tu jeszcze nic nie ma"), 18, FontWeights.Normal, Kolo.Szary)), W / 2, (y + y1) / 2 - 12);
            if (wiecej != null && widacNagran >= wszystkichNagran) wiecej.Visibility = Visibility.Collapsed; FokusTutaj();
        }
    }
}
