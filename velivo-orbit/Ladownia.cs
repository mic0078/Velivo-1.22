using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // barwy kartek osobno: wolno je tworzyć dopiero, gdy działa program okienkowy, a do klasy Okno sięga się wcześniej (alarm, instalator)
    static class Kartki { internal static readonly Brush DocB = Kolo.B(0xFF3F6FD1), PdfB = Kolo.B(0xFFC4455C), XlsB = Kolo.B(0xFF3C8F62), InneB = Kolo.B(0xFF5B5F94), Kartka = Kolo.B(0xFFF6F4FD), Linijka = Kolo.B(0xFFC0BBD8); }

    // 📦 Ładownia: przeglądanie plików prostsze niż w Windows (makieta z trzema ekranami, właściciel 2026-12-28: „Buduj Ładownię”). Początek: szukanie zwykłymi słowami, ostatnio używane, rodzaje i dyski; folder: duże kafle, a obok podgląd wybranego i wszystko, co można z nim zrobić.
    // To jest zwykły widok folderu w nowym wyglądzie, więc historia, „Wróć”, sortowanie i czynności na plikach są te same co wszędzie. Dwie listy naraz ma Zarządca pod „Obok siebie”. Wskazywanie pliku („Skąd dodać?”) zostaje na planetach
    sealed partial class Okno
    {
        const string Ulubione1 = "ulubione", Szuka1 = "szukaj"; const double KafelW = 206, KafelG = 148, KafelH = 206, MalyW = 134, MalyG = 96, MalyH = 130, WierszH = 60;
        bool WLadowni => w.T == Typ.Folder && w.Wybor == null && w.Lit == null && !U.FolderyPlanety && pole.ActualWidth >= 820 && pole.ActualHeight >= 430 && WlasnyUklad() == null;
        bool LadSzuka => w.Sciezka == null && w.Filtr != "";
        string wybranyL; Border panelL; Action<string> zaznaczL; double panelLW, panelLH; Spis listaL; string klikL; int klikLKiedy; Rzecz wybranaL;
        internal void OtworzLadownie(string szukaj) => Wejdz(new Widok { T = Typ.Folder, Id = Szuka1, Tytul = Tr("Ładownia"), Filtr = szukaj }, null);

        void RysujLadownie(double W, double H)
        {
            naNagranie.Clear(); SluchajNagran(); widacNagran = wszystkichNagran = 0; srSrodka = 0; naSrodkuK = null; galaktykaMiesci = 0; panelL = null; zaznaczL = null; listaL = null; poczatek = null; if (ladBylo != w) SpisPlikow.Odswiez();
            double k = Math.Max(0.7, Math.Min(1.2, Math.Min(W / 1800, H / 948))), bok = Math.Max(8, Math.Min(70 * k, (W - 1000) * 0.06 + 8)), kw = (W - 2 * bok) / k, kh = (H - 14) / k; var kap = Kapsula(new Size(kw, kh), true); kap.LayoutTransform = new ScaleTransform(k, k); Canvas.SetLeft(kap, bok); Canvas.SetTop(kap, 4); pole.Children.Add(kap); var c = new Canvas(); kap.Children.Add(c);
            void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            var zam = new Kolo(46, Kolo.TloProgram, Kolo.Linia); zam.Sama(PanelWindows.Obraz("M7,7 L17,17 M17,7 L7,17", 0xFFF4F2FF), Tr("Zamknij"), 24); zam.ToolTip = Listwa.Dymek(Tr("Wróć do Kosmosu")); zam.Click += (s, e) => DoSrodka(); Na(zam, kw - 38 - 46, 28); poczatek = zam; if (w.Sciezka == null && KluczUkladu() != null && !LadSzuka && MiejsceNaUklad) { var uk = LadB(Tr("Układ"), "duzo-3", ZmienUklad); uk.ToolTip = Listwa.Dymek(DymekUkladu); Na(uk, kw - 38 - 46 - 14 - Szer(uk), 28); }
            if (w.Sciezka != null || w.Id == Ulubione1) RysujFolder(Na, kw, kh); else if (LadSzuka) RysujZnalezione(Na, kw, kh); else RysujStart(Na, kw, kh);
            FokusTutaj(); if (ladBylo != w) { kap.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))); } ladBylo = w;
        }
        Widok ladBylo;
        static TextBlock Lad(string t, double pt, bool gruby, Brush b = null) { var x = Kolo.T(t, pt, gruby ? FontWeights.Bold : FontWeights.Normal, b); x.TextWrapping = TextWrapping.NoWrap; x.HorizontalAlignment = HorizontalAlignment.Left; x.TextAlignment = TextAlignment.Left; return x; }
        // przycisk z obrazkiem i napisem; obrazek to rysunek Orbita albo znak
        Button LadB(string t, string rys, Action a, bool mieta = false, double wys = 46, double pt = 16)
        {
            var b = Przycisk("", pt, a, mieta); b.Height = wys; var p = new StackPanel { Orientation = Orientation.Horizontal }; if (rys != null) { var i = new Image { Source = rys[0] == 'M' && rys.Contains(",") ? PanelWindows.Obraz(rys, 0xFF5FE3C0) : Kolo.Rysunek(rys), Width = wys * 0.56, Height = wys * 0.56, Margin = new Thickness(0, 0, t == "" ? 0 : 9, 0) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); p.Children.Add(i); } var n = Kolo.T(t, pt); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(n); b.Content = p; System.Windows.Automation.AutomationProperties.SetName(b, t); return b;
        }
        internal static double Szer(FrameworkElement e) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return e.DesiredSize.Width; }
        FrameworkElement LadPole(double szer, double wys, double pt, string podpis) { var l = PoleTutaj(100, podpis); l.Width = szer; l.Height = wys; ((Border)l).CornerRadius = new CornerRadius(wys / 2); l.Margin = new Thickness(0); szukajTu.FontSize = pt; foreach (var x in ((Grid)((Border)l).Child).Children.OfType<Przewijany>()) x.Tekst.FontSize = pt; return l; }

        // ---------- początek ----------
        void RysujStart(Action<FrameworkElement, double, double> Na, double kw, double kh)
        {
            var ty = Lad(Tr("Ładownia"), 40, true, Kolo.Mieta); Na(ty, 52, 20); Na(Lad(Tr("wszystkie Twoje pliki w jednym miejscu"), 20, false, Kolo.Szary), 52 + Szer(ty) + 18, 38); double sw = kw - 104; Na(LadPole(sw, 68, 22, Tr("Napisz, czego szukasz, na przykład: zdjęcia z lipca albo faktura za prąd")), 52, 98); double y = 188;
            if (kh >= 800)
            {
                Na(Lad(Tr("Ostatnio używane"), 23, true), 52, y); int ile = Math.Max(1, (int)((sw + 28) / (KafelW + 28))); double od = ile < 2 ? 0 : (sw - ile * KafelW) / (ile - 1); var rzad = new Canvas { Width = sw, Height = KafelH }; Na(rzad, 52, y + 42); var ten = w;
                void Pokaz(List<Rzecz> l) { if (w != ten) return; rzad.Children.Clear(); int n = 0; foreach (var r in l.Take(ile)) { var b = Kafel(r, r.Folder ? Tr("folder") + ", " + KiedyPlik(r.Ostatnio) : CoToJest(r) + ", " + KiedyPlik(r.Ostatnio), false); Canvas.SetLeft(b, n++ * (KafelW + od)); rzad.Children.Add(b); } if (l.Count == 0) { var t = Lad(Tr(ostatnieL == null ? "Sprawdzam…" : "Tu pojawią się pliki i foldery, których używasz"), 18, false, Kolo.Szary); Canvas.SetTop(t, 50); rzad.Children.Add(t); } }
                Pokaz(ostatnieL ?? new List<Rzecz>()); CzytajOstatnie(Pokaz); y += 278;
            }
            Na(Lad(Tr("Pokaż tylko"), 23, true), 52, y); var rodz = new (string, string, Action)[] { ("Zdjęcia", "zdjecia", () => OtworzLadownie(Tr("zdjęcia"))), ("Filmy", "wideo", () => OtworzLadownie(Tr("filmy"))), ("Muzyka", "muzyka", () => OtworzLadownie(Tr("muzyka"))), ("Dokumenty", "praca", () => OtworzLadownie(Tr("dokumenty"))), ("Pobrane", "folder:" + U.Foldery + ":dol", () => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Pobrane"), Sciezka = SpisPlikow.Pobrane() }, null)), ("Ulubione", "o-gwiazda", () => Wejdz(new Widok { T = Typ.Folder, Id = Ulubione1, Tytul = Tr("Ulubione") }, null)) };
            double rw = (sw - 5 * 16) / 6; for (int i = 0; i < 6; i++) { var (n, rys, a) = rodz[i]; var b = Przycisk("", 20, a, false); b.Template = _kafel; b.Width = rw; b.Height = 92; b.Padding = new Thickness(18, 0, 12, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; var p = new StackPanel { Orientation = Orientation.Horizontal }; var im = new Image { Source = Kolo.Rysunek(rys), Width = 60, Height = 60 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); p.Children.Add(im); var t = Kolo.T(Tr(n), 20); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(12, 0, 0, 0); p.Children.Add(new Przewijany(t, Math.Max(50, rw - 108))); b.Content = p; System.Windows.Automation.AutomationProperties.SetName(b, Tr(n)); Na(b, 52 + i * (rw + 16), y + 42); }
            y += 170; Na(Lad(Tr("Dyski"), 23, true), 52, y); RysujDyski(Na, 52, y + 42, sw, kh - y - 42 - 34);
        }

        sealed class ODysku { internal string Nazwa; internal long Wolne = -1, Razem; internal bool Siec, Brak; }
        readonly Dictionary<string, ODysku> oDyskach = new Dictionary<string, ODysku>(StringComparer.OrdinalIgnoreCase); int oDyskachNr;
        // każdy dysk osobno: wyłączony komputer w sieci potrafi nie odpowiadać kilkanaście sekund i nie może zatrzymać reszty
        void CzytajODyskach(Action<string> gotowy)
        {
            int nr = ++oDyskachNr; foreach (var d in w.Tresc ?? new List<Rzecz>()) { var p = d.Otworz; ThreadPool.QueueUserWorkItem(_ =>
            {
                var o = new ODysku { Nazwa = p.Substring(0, 2) }; try { var i = new DriveInfo(p); o.Siec = i.DriveType == DriveType.Network; if (o.Siec) { var (host, _1) = DymekPliku.Maszyna(DymekPliku.Polaczenie(p)); if (host != null) o.Nazwa = host + " " + p.Substring(0, 2); } if (i.IsReady) { o.Wolne = i.AvailableFreeSpace; o.Razem = i.TotalSize; if (!o.Siec && i.VolumeLabel != "") o.Nazwa = i.VolumeLabel + " " + p.Substring(0, 2); } else o.Brak = true; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { o.Brak = true; }
                Dispatcher.BeginInvoke(new Action(() => { oDyskach[p] = o; if (nr == oDyskachNr) gotowy(p); }));
            }); }
        }
        void RysujDyski(Action<FrameworkElement, double, double> Na, double x0, double y0, double sw, double wys)
        {
            var l = w.Tresc; if (l == null || l.Count == 0) { Na(Lad(l == null ? Tr("Czytam…") : "", 18, false, Kolo.Szary), x0, y0 + 10); return; } const double od = 18; int rz = l.Count <= 4 ? 1 : l.Count <= 12 ? 2 : 3, kol = (int)Math.Ceiling(l.Count / (double)rz); double h = Math.Min(180, (wys - od * (rz - 1)) / rz), sz = Math.Min(400, (sw - od * (kol - 1)) / kol), pr = Math.Min(h - 34, sz * 0.38); var odn = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < l.Count; i++)
            {
                var r = l[i]; var b = Przycisk("", 20, () => Otworz(r, Srodek()), false); b.Template = _kafel; b.Width = sz; b.Height = h; b.Padding = new Thickness(h * 0.13, 0, 10, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; var p = new StackPanel { Orientation = Orientation.Horizontal }; var g = new Grid { Width = pr, Height = pr }; var pier = new PierscienPostepu(pr / 2 - 5, Math.Max(4, pr * 0.06)) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var im = new Image { Width = pr * 0.56, Height = pr * 0.56, Source = r.Ikona ?? Kolo.Rysunek("dyski") }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); if (r.Ikona == null) DajIkone(r, z => { if (z != null) im.Source = z; }); g.Children.Add(pier); g.Children.Add(im); if (r.Siec) g.Children.Add(Kolo.ZnakS(pr * 0.3)); p.Children.Add(g);
                var n = Lad("", Math.Max(15, Math.Min(22, h * 0.15)), true); var z1 = Lad("", Math.Max(13, Math.Min(18, h * 0.12)), false, Kolo.Szary); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(h * 0.12, 0, 0, 0) }; double nw = Math.Max(40, sz - pr - h * 0.25 - 24); sp.Children.Add(new Przewijany(n, nw) { HorizontalAlignment = HorizontalAlignment.Left }); sp.Children.Add(new Przewijany(z1, nw) { HorizontalAlignment = HorizontalAlignment.Left }); p.Children.Add(sp); b.Content = p; b.ToolTip = DymekPliku.Daj(b, r.Nazwa.Split('\n')[0], r.Otworz, null); b.MouseRightButtonUp += (s, e) => { e.Handled = true; Menu(new Kolo(10, Kolo.Pusty, Kolo.Pusty) { R = r, Srodek = Srodek() }, e.GetPosition(Ekran)); };
                void Odn() { oDyskach.TryGetValue(r.Otworz, out var o); n.Text = o?.Nazwa ?? r.Nazwa.Split('\n')[0]; z1.Text = o == null ? Tr("Sprawdzam…") : o.Brak ? Tr("teraz niedostępny") : Tr("Zostało ") + KoszWindows.Rozmiar(o.Wolne); pier.P = o == null || o.Razem <= 0 ? 0 : 1 - (double)o.Wolne / o.Razem; b.Opacity = o?.Brak == true ? 0.6 : 1; System.Windows.Automation.AutomationProperties.SetName(b, n.Text); } Odn(); odn[r.Otworz] = Odn; Na(b, x0 + i % kol * (sz + od), y0 + i / kol * (h + od));
            }
            CzytajODyskach(p => { if (odn.TryGetValue(p, out var a)) a(); });
        }

        // ---------- ostatnio używane ----------
        // Windows sam zapisuje, co ostatnio otwierano w dowolnym programie; czytane w tle
        List<Rzecz> ostatnieL; int ostatnieKiedy; Action<List<Rzecz>> pokazOstatnie;
        internal static string FolderOstatnich = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        void CzytajOstatnie(Action<List<Rzecz>> pokaz)
        {
            pokazOstatnie = pokaz; if (ostatnieKiedy != 0 && unchecked(Environment.TickCount - ostatnieKiedy) < 20000) return; ostatnieKiedy = Environment.TickCount; var t = new Thread(() =>
            {
                var l = new List<Rzecz>(); try
                {
                    var byly = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var wolne = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var f in new DirectoryInfo(FolderOstatnich).GetFiles("*.lnk").OrderByDescending(x => x.LastWriteTime).Take(80))
                    {
                        string p; try { p = Powloka.Skrot(f.FullName).cel; } catch (Exception ex) when (ex is IOException || ex is System.Runtime.InteropServices.COMException || ex is UnauthorizedAccessException) { continue; } if (p.Length <= 3 || !DymekPliku.NaDysku(p) || !byly.Add(p.TrimEnd('\\'))) continue; string kor = null; try { kor = Path.GetPathRoot(p); } catch (ArgumentException) { continue; } if (wolne.Contains(kor)) continue;
                        int od = Environment.TickCount; bool kat = Directory.Exists(p), jest = kat || File.Exists(p); if (unchecked(Environment.TickCount - od) > 1500) wolne.Add(kor); if (!jest || Path.GetExtension(p).Equals(".exe", StringComparison.OrdinalIgnoreCase)) continue; l.Add(new Rzecz { Id = p.ToLowerInvariant(), Nazwa = Path.GetFileName(p.TrimEnd('\\')), Otworz = p, Folder = kat, Dom = "pliki", Ostatnio = f.LastWriteTime }); if (l.Count >= 12) break;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } catch (Exception ex) { Dziennik.Blad(ex, "ostatnio używane"); }
                Dispatcher.BeginInvoke(new Action(() => { if (ostatnieL != null && ostatnieL.Select(x => x.Id).SequenceEqual(l.Select(x => x.Id))) return; ostatnieL = l; pokazOstatnie(l); }));
            }) { IsBackground = true, Name = "Velivo-ostatnie" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // ---------- kafel ----------
        static string CoToJest(Rzecz r) { var e = SpisPlikow.Rozszerzenie(r.Otworz); return r.Folder ? Tr("folder") : r.Program ? Tr("program") : CzegoSzukam.Zdjecia.Contains(e) ? Tr("zdjęcie") : CzegoSzukam.Filmy.Contains(e) ? Tr("film") : CzegoSzukam.Muzyka.Contains(e) ? Tr("utwór") : CzegoSzukam.Dokumenty.Contains(e) ? Tr("dokument") : e.Length > 1 ? Tr("plik ") + e.Substring(1).ToUpperInvariant() : Tr("plik"); }
        internal static string KiedyPlik(DateTime t, DateTime? teraz = null)
        {
            if (t.Year < 1980) return ""; var n = teraz ?? DateTime.Now; int d = (n.Date - t.Date).Days; if (d == 0) return Tr("dziś ") + t.ToString("HH:mm"); if (d == 1) return Tr("wczoraj"); if (d > 1 && d < 7) return t.ToString("dddd", Ku); return t.ToString(t.Year == n.Year ? Tr("d MMMM") : Tr("d MMMM yyyy"), Ku);
        }
        static string RozNazwa(Rzecz r) => SpisPlikow.Rozszerzenie(r.Otworz).TrimStart('.').ToUpperInvariant();
        // kartka z rozszerzeniem: dokument poznaje się bez czytania nazwy
        static FrameworkElement KartkaPliku(string roz, double wys)
        {
            double s = wys * 0.79; var c = new Canvas { Width = s, Height = wys }; c.Children.Add(new Border { Width = s, Height = wys, CornerRadius = new CornerRadius(8), Background = Kartki.Kartka, BorderBrush = Kartki.Linijka, BorderThickness = new Thickness(Kolo.Jasny ? 1 : 0) }); for (int i = 0; i < 7; i++) { var l = new Border { Width = s * (i == 6 ? 0.44 : 0.72), Height = 2, Background = Kartki.Linijka }; Canvas.SetLeft(l, s * 0.14); Canvas.SetTop(l, wys * (0.13 + i * 0.105)); c.Children.Add(l); } if (roz == "") return c;
            var t = Kolo.T(roz.Length > 5 ? roz.Substring(0, 5) : roz, Math.Max(11, wys * 0.115), FontWeights.Bold, Brushes.White); var b = new Border { Background = roz == "PDF" ? Kartki.PdfB : roz.StartsWith("DOC", StringComparison.Ordinal) || roz == "ODT" || roz == "RTF" ? Kartki.DocB : roz.StartsWith("XLS", StringComparison.Ordinal) || roz == "ODS" || roz == "CSV" ? Kartki.XlsB : Kartki.InneB, CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 1, 8, 2), Child = t }; Canvas.SetLeft(b, -s * 0.16); Canvas.SetTop(b, wys * 0.72); c.Children.Add(b); return c;
        }
        // obraz rzeczy do ramki w × h: zdjęcie i film wypełniają ją całą, reszta stoi na środku
        void ObrazL(Border ramka, Rzecz r, double wys)
        {
            void Pelny(ImageSource i) { ramka.Child = null; ramka.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; } void Srodkiem(ImageSource i, double jak) { if (i == null) return; var o = new Image { Source = i, Width = wys * jak, Height = wys * jak, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(o, BitmapScalingMode.HighQuality); ramka.Child = o; }
            void Ikona(ImageSource i, bool zdjecie) { if (i == null) return; if (Ikony.Miniatura(i)) Pelny(i); else if (!zdjecie) Srodkiem(i, 0.7); }
            var typ = RysTypu(r.Otworz); if (r.Folder) { Srodkiem(r.Ikona ?? Kolo.Rysunek("folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(r.Nazwa, null)), 0.74); if (r.Ikona == null) DajIkone(r, i => { if (i != null) Srodkiem(i, 0.74); }); return; }
            if (r.Program || typ == "programy") { Srodkiem(r.Ikona ?? Kolo.Rysunek("programy"), 0.66); if (r.Ikona == null) DajIkone(r, i => Ikona(i, false)); return; }
            if (typ == "kino") { Srodkiem(Kolo.Rysunek("wideo"), 0.72); void Kl() { if (Nagrania.Znane(r.Otworz)?.Klatka is ImageSource i) Pelny(i); } Kl(); naNagranie.Add((r.Otworz, Kl)); return; }
            if (typ == "grafika") { Srodkiem(Kolo.Rysunek("grafika"), 0.62); if (r.Ikona != null) Ikona(r.Ikona, true); else DajIkone(r, i => Ikona(i, true)); return; }
            if (typ == "praca") { var ka = KartkaPliku(RozNazwa(r), wys * 0.78); ka.HorizontalAlignment = HorizontalAlignment.Center; ka.VerticalAlignment = VerticalAlignment.Center; ramka.Child = ka; return; } Srodkiem(Kolo.Rysunek(typ), 0.68);
        }
        // szablon bez niczego: całe szkło jest w ramce, a ramka świeci przy najechaniu i wybraniu
        static readonly ControlTemplate _goly = Szablon("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Grid Background='Transparent'><ContentPresenter/></Grid></ControlTemplate>");
        Button Kafel(Rzecz r, string pod, bool wybiera, int widok = 0, double szer = 0)
        {
            bool lista = widok == 2; double kW = lista ? szer : widok == 1 ? MalyW : KafelW, kG = lista ? WierszH - 8 : widok == 1 ? MalyG : KafelG, kH = lista ? kG : widok == 1 ? MalyH : KafelH, ro = lista ? kG / 2 : widok == 1 ? 22 : 30; var ramka = new Border { Width = kW, Height = kG, CornerRadius = new CornerRadius(ro), Background = Kolo.TloProgram }; var obwod = new Border { CornerRadius = new CornerRadius(ro), IsHitTestVisible = false }; var g = new Grid { Width = kW, Height = kG }; foreach (var (bo, go, dl, kr) in new[] { (3.0, 2.0, 7.0, 0.14), (1.0, 1.0, 3.0, 0.3) }) { var ci = new Border { CornerRadius = new CornerRadius(ro + bo), Margin = new Thickness(-bo, go, -bo, -dl), Opacity = kr, IsHitTestVisible = false }; ci.SetResourceReference(Border.BackgroundProperty, "PigulkaCien"); g.Children.Add(ci); } g.Children.Add(ramka); g.Children.Add(obwod);
            var n = Lad(r.Nazwa.Split('\n')[0], widok == 0 ? 17 : widok == 1 ? 14 : 17.5, true); var m = Lad(lista ? "" : pod, 14, false, Kolo.Szary); FrameworkElement sp;
            if (lista)
            {
                // wiersz: obrazek, nazwa, kiedy zmieniony, co to jest, ile zajmuje
                var ob = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(58, 0, 0, 0), IsHitTestVisible = false }; ObrazL(ob, r, 40); g.Children.Add(ob); if (r.Siec) g.Children.Add(Kolo.ZnakS(17, 52, 2)); var (kKiedy, kCo, kIle) = KolumnyL(kW); double kn = (kCo > 0 ? kCo : kKiedy) == 0 ? kIle : kKiedy; void Ko(TextBlock t, double od, double sz) { if (od <= 0) return; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Przewijany(t, sz) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(od, 0, 0, 2), IsHitTestVisible = false }); }
                Ko(n, 114, kn - 130); Ko(Lad(pod, 15.5, false, Kolo.Szary), kKiedy, 160); Ko(Lad(r.Folder ? Tr("folder") : CoToJest(r), 15.5, false, Kolo.Szary), kCo, 150); m.FontSize = 15.5; Ko(m, kIle, kW - kIle - 20); sp = g;
                if (!r.Folder) { var pl = r.Otworz; ThreadPool.QueueUserWorkItem(_ => { try { var ro1 = KoszWindows.Rozmiar(new FileInfo(pl).Length); Dispatcher.BeginInvoke(new Action(() => m.Text = ro1)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { } }); }
            }
            else
            {
                ObrazL(ramka, r, kG); if (r.Siec) { var zs = Kolo.ZnakS(Math.Max(18, kG * 0.24)); zs.HorizontalAlignment = HorizontalAlignment.Right; zs.Margin = new Thickness(0, 7, 7, 0); g.Children.Add(zs); } n.HorizontalAlignment = m.HorizontalAlignment = HorizontalAlignment.Center; var s1 = new StackPanel { Width = kW }; s1.Children.Add(g); s1.Children.Add(new Przewijany(n, kW - 6) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, widok == 0 ? 8 : 5, 0, 0) }); if (widok == 0) s1.Children.Add(new Przewijany(m, kW - 6) { HorizontalAlignment = HorizontalAlignment.Center }); sp = s1;
            }
            var b = new Button { Template = _goly, Content = sp, Width = kW, Height = kH, Cursor = Cursors.Hand, FocusVisualStyle = null, Tag = r }; System.Windows.Automation.AutomationProperties.SetName(b, r.Nazwa.Split('\n')[0]); ToolTipService.SetInitialShowDelay(b, 700);
            Kolo zk = null; bool? byl = null; if (wybiera) { zk = new Kolo(lista ? 36 : widok == 1 ? 30 : 42, Kolo.TloProgram, Kolo.Linia) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = lista ? VerticalAlignment.Center : VerticalAlignment.Top, Margin = lista ? new Thickness(10, 0, 0, 0) : widok == 1 ? new Thickness(6, 6, 0, 0) : new Thickness(10, 10, 0, 0) }; zk.Click += (s, e) => { e.Handled = true; ZaznaczL(r, Shift); }; g.Children.Add(zk); }
            void Stan() { bool za = wybiera && ZaznaczonyL(r), wy = za || wybiera && zaznL.Count == 0 && wybranyL == r.Id, nad = b.IsMouseOver || b.IsKeyboardFocused; obwod.BorderBrush = wy || nad ? Kolo.Mieta : Kolo.Linia; obwod.BorderThickness = new Thickness(wy ? 3 : nad ? 2 : 1); if (zk == null) return; if (byl != za) { byl = za; zk.Background = za ? Kolo.Mieta : Kolo.TloProgram; var n1 = Tr(za ? "Odznacz" : "Zaznacz"); zk.Sama(PanelWindows.Obraz(PtaszekL, za ? 0xFF0D1B22 : 0xFFF4F2FF), n1, widok == 0 ? 24 : 18); zk.ToolTip = Listwa.Dymek(n1); } zk.Opacity = za || nad || zaznL.Count > 0 ? 1 : 0.55; } Stan(); b.MouseEnter += (s, e) => Stan(); b.MouseLeave += (s, e) => Stan(); b.IsKeyboardFocusedChanged += (s, e) => Stan(); if (wybiera) zaznaczL += _ => Stan();
            b.ToolTip = DymekPliku.Daj(b, r.Nazwa.Split('\n')[0], r.Otworz, Tr(r.Folder ? "Kliknij: wejdź. Prawy przycisk: więcej" : wybiera ? "Kliknij: podgląd. Dwa kliknięcia: otwórz" : "Kliknij: otwórz. Prawy przycisk: więcej"));
            b.Click += (s, e) => { if (wybiera && (zaznL.Count > 0 || Ctrl || Shift && odL != null)) ZaznaczL(r, Shift); else if (r.Folder || !wybiera) Otworz(r, SrodekKafla(b)); else Wybierz1(r, b); }; b.MouseRightButtonUp += (s, e) => { e.Handled = true; if (wybiera && zaznL.Count > 0) { if (!ZaznaczonyL(r)) ZaznaczL(r, false); var p = e.GetPosition(Ekran); if (zaznL.Count > 1) { Krag(p, Tr("Rzeczy: ") + zaznL.Count, MenuPlikow(zaznL.Select(x => x.Otworz).ToList(), false, p, null)); return; } } else if (wybiera && !r.Folder && zaznaczL != null) Wskaz1(r); Menu(new Kolo(10, Kolo.Pusty, Kolo.Pusty) { R = r, Srodek = SrodekKafla(b) }, e.GetPosition(Ekran)); };
            if (r.Folder) { if (widok != 1) PoliczFolder(r, t => { if (t != null) m.Text = t; }); } else if (widok == 0 && RysTypu(r.Otworz) is string ty && (ty == "kino" || ty == "muzyka")) { var ten = w; void Dl() { double s = Nagrania.Znane(r.Otworz)?.Dl ?? 0; if (s > 0) m.Text = CoToJest(r) + ", " + (ty == "kino" ? Slownie(s) : Zegarowo(s)); } Dl(); naNagranie.Add((r.Otworz, Dl)); Nagrania.Chce(r.Otworz, true, () => w == ten); }
            return b;
        }
        Point SrodekKafla(FrameworkElement b) => PresentationSource.FromVisual(b) == null ? Srodek() : b.TranslatePoint(new Point(b.ActualWidth / 2, Math.Min(KafelG, b.ActualHeight) / 2), pole);
        // odkąd zaczynają się kolumny listy; 0 = nie mieści się
        static (double kiedy, double co, double ile) KolumnyL(double w) => w > 820 ? (w - 500, w - 325, w - 160) : w > 560 ? (w - 325, 0, w - 150) : (0, 0, w - 130);
        // zaznaczanie kilku rzeczy naraz (właściciel 2026-12-28: „Dodaj zaznaczanie”): kółko w rogu kafla; gdy coś jest już zaznaczone, wystarczy klikać całe kafle. Ctrl i Shift działają jak wszędzie
        readonly List<Rzecz> zaznL = new List<Rzecz>(); string odL; const string PtaszekL = "M5,12.5 L10,17.5 L19,7";
        bool WieleGrup => LadSzuka && grupyL.Count > 1;   // z każdego miejsca widać tylko pierwszy rząd, więc zaznacza się tam pojedynczo
        bool ZaznaczonyL(Rzecz r) => zaznL.Any(x => x.Id == r.Id);
        void ZmienioneL(bool dzwiek = true) { if (dzwiek) Dzwiek.Graj("wiecej", 3); klikL = null; if (panelL == null || zaznL.Count == 0 && LadSzuka && wybranyL == null) { Rysuj(null, false); return; } zaznaczL?.Invoke(null); RysujPanel(wybranaL); }
        void ZaznaczL(Rzecz r, bool zakres)
        {
            if (zakres && odL != null && !WieleGrup) { var l = PlikiLadowni(); int a = l.FindIndex(x => x.Id == odL), b = l.FindIndex(x => x.Id == r.Id); if (a >= 0 && b >= 0) { foreach (var x in l.Skip(Math.Min(a, b)).Take(Math.Abs(a - b) + 1)) if (!ZaznaczonyL(x)) zaznL.Add(x); ZmienioneL(); return; } }
            odL = r.Id; if (zaznL.RemoveAll(x => x.Id == r.Id) == 0) zaznL.Add(r); ZmienioneL();
        }
        void ZaznaczWszystkoL() { zaznL.Clear(); zaznL.AddRange(PlikiLadowni()); ZmienioneL(); }
        void OdznaczL() { zaznL.Clear(); odL = null; ZmienioneL(); }
        // zostaje tylko to, co dalej widać: czynność nie może objąć czegoś, o czym już nie wiadomo
        void PrzytnijL(List<Rzecz> l) { if (zaznL.Count == 0) return; var sa = new HashSet<string>(l.Select(x => x.Id)); zaznL.RemoveAll(x => !sa.Contains(x.Id)); }
        void RysujPanelWielu()
        {
            int nr = ++panelNr; double sz = panelLW - 42, wys = panelLH - 42, po = Math.Max(90, Math.Min(270, wys - 390)), od = 12, pt = panelLW < 400 ? 14 : 16; var l = zaznL.Select(x => x.Otworz).ToList(); var g = new Grid(); var gora = new StackPanel { VerticalAlignment = VerticalAlignment.Top }; g.Children.Add(gora);
            int ile = Math.Min(zaznL.Count, 4), kol = ile == 1 ? 1 : 2, rz = (ile + 1) / 2; double ks = (sz - od * (kol - 1)) / kol, kw = (po - od * (rz - 1)) / rz; var ob = new Canvas { Width = sz, Height = po }; for (int i = 0; i < ile; i++) { bool szeroki = ile == 3 && i == 2; var b = new Border { Width = szeroki ? sz : ks, Height = kw, CornerRadius = new CornerRadius(20), Background = Kolo.TloPola }; ObrazL(b, zaznL[zaznL.Count - ile + i], kw * 0.85); Canvas.SetLeft(b, i % 2 * (ks + od)); Canvas.SetTop(b, i / 2 * (kw + od)); ob.Children.Add(b); } gora.Children.Add(ob);
            var na = Lad(Tr("Zaznaczone: ") + zaznL.Count, 24, true); na.Margin = new Thickness(0, 14, 0, 4); gora.Children.Add(na); int fo = zaznL.Count(x => x.Folder), pl = zaznL.Count - fo; var op = Lad((pl > 0 ? Tr("Pliki: ") + pl : "") + (pl > 0 && fo > 0 ? " · " : "") + (fo > 0 ? Tr("Foldery: ") + fo : ""), 16, false, Kolo.Szary); gora.Children.Add(op);
            if (pl > 0) { var pliki = zaznL.Where(x => !x.Folder).Select(x => x.Otworz).ToList(); ThreadPool.QueueUserWorkItem(_ => { long raz = 0; foreach (var p in pliki) { if (nr != Volatile.Read(ref panelNr)) return; try { raz += new FileInfo(p).Length; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { } } Dispatcher.BeginInvoke(new Action(() => { if (nr == panelNr) op.Text += "  (" + KoszWindows.Rozmiar(raz) + ")"; })); }); }
            var d = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; g.Children.Add(d); var odz = LadB(Tr("Odznacz wszystko"), "M7,7 L17,17 M17,7 L7,17", OdznaczL, false, 46, pt); odz.Margin = new Thickness(0, 0, 0, 12); d.Children.Add(odz);
            Dwa(d, LadB(Tr("Kopiuj do…"), "o-kopiuj-do", () => DokadPliki(l, false), true, 46, pt), LadB(Tr("Przenieś do…"), "o-przenies-do", () => DokadPliki(l, true), true, 46, pt)); Dwa(d, LadB(Tr("Kopiuj"), "o-kopiuj", () => DoSchowka(l, false), false, 46, pt), LadB(Tr("Wytnij"), "o-wytnij", () => DoSchowka(l, true), false, 46, pt)); bool paczki = zaznL.All(Archiwum.Jest);
            var ko = LadB(Tr("Do kosza"), RysunekKosza, () => WyrzucPliki(l), false, 46, pt); ko.BorderBrush = Kolo.B(0xFFFF8F6B); Dwa(d, LadB(Tr(paczki ? "Rozpakuj" : "Spakuj"), "o-paczka", () => { if (!paczki) Spakuj(l); else if (zaznL.Count == 1) RozpakujMenu(zaznL[0]); else foreach (var r in zaznL.ToList()) Rozpakuj(r, Path.GetDirectoryName(r.Otworz), null); }, false, 46, pt), ko, true); panelL.Child = g;
        }
        static void Dwa(StackPanel d, Button a, Button b, bool ostatni = false) { var x = new Grid { Margin = new Thickness(0, 0, 0, ostatni ? 0 : 12) }; x.ColumnDefinitions.Add(new ColumnDefinition()); x.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) }); x.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(b, 2); foreach (var q in new[] { a, b }) { q.Padding = new Thickness(8, 2, 8, 3); x.Children.Add(q); } d.Children.Add(x); }
        // pierwsze kliknięcie pokazuje podgląd, szybkie drugie otwiera
        void Wybierz1(Rzecz r, FrameworkElement b)
        {
            if (klikL == r.Id && unchecked(Environment.TickCount - klikLKiedy) < 500) { klikL = null; Otworz(r, SrodekKafla(b)); return; } klikL = r.Id; klikLKiedy = Environment.TickCount; Dzwiek.Graj("wiecej", 3); Wskaz1(r);
        }
        static bool Ctrl => (Keyboard.Modifiers & ModifierKeys.Control) != 0; static bool Shift => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        void Wskaz1(Rzecz r) { odL = r.Id; wybranaL = r; wybranyL = r.Id; if (panelL == null) { Rysuj(null, false); return; } zaznaczL?.Invoke(r.Id); RysujPanel(r); }

        // ile czego jest w folderze: tylko pierwszy poziom, w tle, najnowsza prośba pierwsza
        readonly Dictionary<string, string> wFolderach = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); readonly Stack<(string p, Action<string> a)> doLiczenia = new Stack<(string, Action<string>)>(); bool liczyFoldery;
        void PoliczFolder(Rzecz r, Action<string> a)
        {
            var p = r.Cel != "" ? r.Cel : r.Otworz; if (wFolderach.TryGetValue(p, out var juz)) { a(juz); return; } lock (doLiczenia) { doLiczenia.Push((p, a)); if (liczyFoldery) return; liczyFoldery = true; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                while (true)
                {
                    (string p, Action<string> a) x; lock (doLiczenia) { if (doLiczenia.Count == 0 || Dispatcher.HasShutdownStarted) { liczyFoldery = false; return; } x = doLiczenia.Pop(); if (doLiczenia.Count > 200) { doLiczenia.Clear(); } } string t = null; try { t = OpisFolderu(SpisPlikow.Zawartosc(x.p).Take(5000)); } catch (Exception ex) { Dziennik.Blad(ex, "zawartość folderu"); }
                    Dispatcher.BeginInvoke(new Action(() => { if (wFolderach.Count > 500) wFolderach.Clear(); wFolderach[x.p] = t; x.a(t); }), DispatcherPriority.Background);
                }
            });
        }
        internal static string OpisFolderu(IEnumerable<(string n, uint a, uint tag, long dl, long kiedy)> l)
        {
            int z = 0, f = 0, m = 0, d = 0, inne = 0; foreach (var x in l) { if ((x.a & 0x6) != 0) continue; var e = SpisPlikow.Rozszerzenie(x.n); if ((x.a & 0x10) != 0) inne++; else if (CzegoSzukam.Zdjecia.Contains(e)) z++; else if (CzegoSzukam.Filmy.Contains(e)) f++; else if (CzegoSzukam.Muzyka.Contains(e)) m++; else if (CzegoSzukam.Dokumenty.Contains(e)) d++; else inne++; }
            int r = z + f + m + d + inne; return r == 0 ? Tr("pusty") : z == r ? Ile(r, "zdjęcie", "zdjęcia", "zdjęć") : f == r ? Ile(r, "film", "filmy", "filmów") : m == r ? Ile(r, "utwór", "utwory", "utworów") : d == r ? Ile(r, "dokument", "dokumenty", "dokumentów") : Ile(r, "rzecz", "rzeczy", "rzeczy");
        }

        // ---------- folder ----------
        List<Rzecz> UlubionePliki() { var l = Wszystko.Where(r => !r.Program && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && U.WSkrotach(r) && !U.Usuniete.Contains(r.Id)).ToList(); foreach (var p in U.ObokUlubione) if (!SledzeniePlikow.Usuniety(p) && !l.Any(x => x.Otworz.Equals(p, StringComparison.OrdinalIgnoreCase))) l.Add(new Rzecz { Id = p.ToLowerInvariant(), Nazwa = NazwaFolderu(p), Otworz = p, Folder = true, Dom = "pliki" }); return l.OrderBy(r => r.Folder ? 0 : 1).ThenBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList(); }
        List<Rzecz> PlikiLadowni() => w.Sciezka == null ? w.Id == Ulubione1 ? UlubionePliki().Where(r => w.Filtr == "" || Ma(r.Nazwa, w.Filtr)).ToList() : znalezione?.Where(x => !x.Folder).ToList() ?? new List<Rzecz>() : Lista().Where(r => w.Filtr == "" || Ma(r.Nazwa, w.Filtr)).ToList();
        void RysujFolder(Action<FrameworkElement, double, double> Na, double kw, double kh)
        {
            // ścieżka: każdy kawałek jest przyciskiem; długa skraca się w środku
            var cz = new List<(string n, string p)>(); for (var p = w.Sciezka; !string.IsNullOrEmpty(p);) { cz.Insert(0, (NazwaFolderu(p), p)); string r; try { r = Path.GetDirectoryName(p); } catch (ArgumentException) { r = null; } p = r == p ? null : r; } if (w.Id == Ulubione1) cz.Add((w.Tytul, null)); double szuk = Math.Min(520, kw * 0.3), x = 52, naj = kw - 52 - szuk - 120; int bez = 0;
            StackPanel Droga()
            {
                var s = new StackPanel { Orientation = Orientation.Horizontal }; void Znak() { var z = Kolo.T("›", 22, FontWeights.Normal, Kolo.Szary); z.Margin = new Thickness(9, 0, 9, 2); z.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(z); } s.Children.Add(LadB(Tr("Ładownia"), null, () => OtworzDyski(Tr("Ładownia"), null)));
                for (int i = 0; i < cz.Count; i++) { Znak(); if (i > 0 && i <= bez && i < cz.Count - 1) { if (i == bez) { var gora = cz[i].p; s.Children.Add(LadB("…", null, () => DoFolderu(gora))); } else s.Children.RemoveAt(s.Children.Count - 1); continue; } var (n, p) = cz[i]; var b = LadB(n, i == 0 && p != null ? "dyski" : null, i == cz.Count - 1 ? (Action)(() => { wybranyL = null; wybranaL = null; Rysuj(null, false); }) : () => DoFolderu(p), i == cz.Count - 1); b.MaxWidth = 330; s.Children.Add(b); } return s;
            }
            var dr = Droga(); while (Szer(dr) > naj && bez < cz.Count - 2) { bez++; dr = Droga(); } Na(dr, x, 28); Na(LadPole(szuk, 48, 18, Tr("Szukaj tutaj")), kw - 38 - 46 - 18 - szuk, 27);

            var pl = PlikiLadowni(); int skok = -1; if (w.Pokaz != null && w.Tresc != null) { skok = pl.FindIndex(r => r.Id == w.Pokaz); w.Pokaz = null; if (skok >= 0) { wybranaL = pl[skok]; wybranyL = odL = pl[skok].Id; } } double y = 100; var rz = new StackPanel { Orientation = Orientation.Horizontal }; void R(FrameworkElement b, double od = 12) { b.Margin = new Thickness(rz.Children.Count == 0 ? 0 : od, 0, 0, 0); rz.Children.Add(b); }
            if (w.Sciezka != null) { int so = Sort(U.Sort); void S(string n, int i) => R(LadB(Tr(n), null, () => { U.Sort = i; Zapisz(); listaL = null; w.Obrot = 0; Rysuj(null, false); }, so == i)); S("Najnowsze", 0); S("Ostatnio dodane", 1); S("Nazwa A–Z", 2); R(LadB(Tr("Obok siebie"), "obok-poziom", () => OtworzZarzadce(w.Sciezka)), 34); if (GdzieFolder() != null) R(LadB(Tr("Nowy folder"), "folder:" + U.Foldery + ":+", NowyFolder)); if (WSchowku()) R(LadB(Tr("Wklej"), "o-wklej", () => Wklej(w.Sciezka))); }
            if (w.Sciezka == null || w.Tresc != null) PrzytnijL(pl); if (pl.Count > 1) R(LadB(Tr("Zaznacz wszystko"), PtaszekL, ZaznaczWszystkoL));
            // jak pokazywać pliki (właściciel 2026-12-28: „mniejsze foldery, pliki lista”); wybór zostaje na stałe
            if (pl.Count > 0) for (int i = 0; i < 3; i++) { int v = i; bool on = U.LadWidok == i; var nw = Tr(new[] { "Duże", "Małe", "Lista" }[i]); var k = new Kolo(46, Kolo.TloProgram, on ? Kolo.Mieta : Kolo.Linia, on ? 2 : 1); k.Sama(PanelWindows.Obraz(_widokiL[i], 0xFF5FE3C0), nw, 25); k.ToolTip = Listwa.Dymek(nw); k.Click += (s, e) => { if (U.LadWidok == v) return; U.LadWidok = v; Zapisz(); w.Obrot = 0; Dzwiek.Graj("wiecej", 3); Rysuj(null, false); }; R(k, i == 0 ? 34 : 8); }
            if (KluczUkladu() != null && MiejsceNaUklad) { var uk = LadB(Tr("Układ"), "duzo-3", ZmienUklad); uk.ToolTip = Listwa.Dymek(DymekUkladu); R(uk, 18); }
            if (w.Filtr != "") { var q = w.Filtr; R(LadB(Tr("Szukaj wszędzie"), "o-lupa", () => OtworzLadownie(q), pl.Count == 0)); } if (Szer(rz) > kw - 104) rz.LayoutTransform = new ScaleTransform((kw - 104) / Szer(rz), (kw - 104) / Szer(rz)); Na(rz, 52, y); if (rz.Children.Count > 0) y += 72; y += 4;

            bool panel = kw >= 1100; panelLW = kw >= 1500 ? 440 : 350; double gw = kw - 104 - (panel ? panelLW + 30 : 0), gh = kh - y - 22; if (panel) { panelLH = gh; panelL = new Border { Width = panelLW, Height = gh, CornerRadius = new CornerRadius(34), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(20) }; Na(panelL, kw - 44 - panelLW, y); }
            if (w.Blad != null || w.Sciezka != null && w.Tresc == null || pl.Count == 0) { var t = Lad(w.Blad ?? Tr(w.Sciezka != null && w.Tresc == null ? "Czytam…" : w.Filtr != "" ? "Nic tu nie pasuje" : w.Id == Ulubione1 ? "Nie masz jeszcze ulubionych. Wybierz plik i kliknij „Do ulubionych”" : "Ten folder jest pusty"), 22, false, Kolo.Szary); Na(t, 52 + Math.Max(0, (gw - Szer(t)) / 2), y + gh * 0.4); } else Siatka1(Na, pl, 52, y, gw, gh, r => KiedyPlik(r.Ostatnio), skok);
            if (!panel) return; var wy = pl.FirstOrDefault(r => r.Id == wybranyL); if (wy == null) { wybranyL = null; wybranaL = null; } RysujPanel(wy);
        }
        void DoFolderu(string p, string plik = null) => Wejdz(new Widok { T = Typ.Folder, Tytul = NazwaFolderu(p), Sciezka = p, Pokaz = plik?.ToLowerInvariant() }, null);
        static readonly string[] _widokiL = { "M4,4 H10.5 V10.5 H4 Z M13.5,4 H20 V10.5 H13.5 Z M4,13.5 H10.5 V20 H4 Z M13.5,13.5 H20 V20 H13.5 Z", "M4,4 H7 V7 H4 Z M10.5,4 H13.5 V7 H10.5 Z M17,4 H20 V7 H17 Z M4,10.5 H7 V13.5 H4 Z M10.5,10.5 H13.5 V13.5 H10.5 Z M17,10.5 H20 V13.5 H17 Z M4,17 H7 V20 H4 Z M10.5,17 H13.5 V20 H10.5 Z M17,17 H20 V20 H17 Z", "M4,6 H5 M9,6 H20 M4,12 H5 M9,12 H20 M4,18 H5 M9,18 H20" };
        // równe rzędy kafli; istnieją tylko te, które widać
        void Siatka1(Action<FrameworkElement, double, double> Na, List<Rzecz> l, double x, double y, double gw, double gh, Func<Rzecz, string> pod, int skok = -1)
        {
            if (U.LadWidok == 2)
            {
                double sz = gw - 38; if (skok >= 0) w.Obrot = (int)Math.Max(0, Math.Min(l.Count * WierszH - gh + 30, skok * WierszH - (gh - 30 - WierszH) / 2)); var (kk, kc, ki) = KolumnyL(sz); foreach (var (t, kx) in new[] { ("Nazwa", 114.0), ("Zmieniony", kk), ("Rodzaj", kc), ("Rozmiar", ki) }) if (kx > 0) Na(Lad(Tr(t), 14.5, false, Kolo.Szary), x + 4 + kx, y - 4);
                Lista1(Na, l.Count, WierszH, x, y + 22, gw, gh - 22, i => { var c = new Canvas(); var b = Kafel(l[i], pod(l[i]), true, 2, sz); Canvas.SetLeft(b, 4); Canvas.SetTop(b, 3); c.Children.Add(b); return c; }); return;
            }
            int wi = U.LadWidok == 1 ? 1 : 0; double KafelW = wi == 1 ? MalyW : Okno.KafelW, KafelH = wi == 1 ? MalyH - 6 : Okno.KafelH; int kol = Math.Max(1, (int)((gw - 34 + 26) / (KafelW + 26))), rzedow = (l.Count + kol - 1) / kol; double od = kol < 2 ? 0 : Math.Min(48, (gw - 34 - kol * KafelW) / (kol - 1));
            if (skok >= 0) w.Obrot = (int)Math.Max(0, Math.Min(rzedow * (KafelH + 26) - gh, skok / kol * (KafelH + 26) - (gh - KafelH - 26) / 2));   // od razu tam, gdzie leży szukany plik, na środku widoku
            Lista1(Na, rzedow, KafelH + 26, x, y, gw, gh, i => { var c = new Canvas(); for (int j = 0; j < kol && i * kol + j < l.Count; j++) { var r = l[i * kol + j]; var b = Kafel(r, pod(r), true, wi); Canvas.SetLeft(b, 4 + j * (KafelW + od)); Canvas.SetTop(b, 6); c.Children.Add(b); } return c; });
        }
        // przewijanie kółkiem, suwakiem i strzałkami na jego końcach - da się bez kółka
        void Lista1(Action<FrameworkElement, double, double> Na, int ile, double rh, double x, double y, double gw, double gh, Func<int, FrameworkElement> zrob)
        {
            var ten = w; var s = listaL = new Spis(ile, rh, gw - 24, gh, w.Obrot, zrob, 0.75); Na(s, x, y); s.Widac += (a, b) => ten.Obrot = (int)s.Teraz; double cale = ile * rh, naj = cale - gh; if (naj <= 1) return;
            double tor = gh - 84, dl = Math.Max(40, tor * gh / cale); var sz = new Canvas { Width = 30, Height = gh, Background = Brushes.Transparent, Cursor = Cursors.Hand }; var t = new Border { Width = 6, Height = tor, CornerRadius = new CornerRadius(3), Background = Kolo.Tor }; Canvas.SetLeft(t, 12); Canvas.SetTop(t, 42); sz.Children.Add(t); var u = new Border { Width = 10, Height = dl, CornerRadius = new CornerRadius(5), Background = Kolo.Mieta }; Canvas.SetLeft(u, 10); sz.Children.Add(u); void Ustaw(double v) => Canvas.SetTop(u, 42 + (tor - dl) * Math.Max(0, Math.Min(1, v / naj))); Ustaw(s.Teraz); s.ScrollChanged += (q, e) => Ustaw(s.VerticalOffset);
            void Do(double my) => s.DoMiejsca((my - 42 - dl / 2) / Math.Max(1, tor - dl) * naj); sz.MouseLeftButtonDown += (q, e) => { e.Handled = true; if (sz.CaptureMouse()) Do(e.GetPosition(sz).Y); }; sz.MouseMove += (q, e) => { if (sz.IsMouseCaptured) Do(e.GetPosition(sz).Y); }; sz.MouseLeftButtonUp += (q, e) => sz.ReleaseMouseCapture(); sz.MouseWheel += (q, e) => { e.Handled = true; s.Przesun(e.Delta < 0 ? 0.75 : -0.75); };
            foreach (var (znak, n, gy, o1) in new[] { ("M5,15 L12,8 L19,15", "Wyżej", 0.0, -1), ("M5,9 L12,16 L19,9", "Niżej", gh - 32, 1) }) { var g = new Kolo(30, Kolo.TloProgram, Kolo.Linia); g.Sama(PanelWindows.Obraz(znak, 0xFF5FE3C0), Tr(n), 17); g.ToolTip = Listwa.Dymek(Tr(n)); g.Click += (q, e) => s.Przesun(o1); Canvas.SetTop(g, gy); sz.Children.Add(g); } Na(sz, x + gw - 14, y);
        }

        // ---------- podgląd obok ----------
        int panelNr;
        // r = null: ten folder, w którym jesteśmy
        void RysujPanel(Rzecz r)
        {
            if (panelL == null) return; if (zaznL.Count > 0) { RysujPanelWielu(); return; } int nr = ++panelNr; bool folder = r == null; if (folder) { if (w.Sciezka == null) { var pu = Kolo.T(Tr("Wybierz plik, a zobaczysz go tutaj"), 18, FontWeights.Normal, Kolo.Szary); pu.VerticalAlignment = VerticalAlignment.Center; panelL.Child = pu; return; } r = new Rzecz { Id = w.Sciezka.ToLowerInvariant(), Nazwa = NazwaFolderu(w.Sciezka), Otworz = w.Sciezka, Folder = true, Dom = "pliki" }; } bool dysk = folder && w.Sciezka.Length <= 3; double sz = panelLW - 42, wys = panelLH - 42;
            double dolne = dysk ? 0 : folder ? 176 : 242, po = Math.Max(90, Math.Min(folder ? 190 : 270, wys - dolne - 254)); var g = new Grid(); var gora = new StackPanel { VerticalAlignment = VerticalAlignment.Top }; g.Children.Add(gora);
            var ob = new Border { Width = sz, Height = po, CornerRadius = new CornerRadius(24), Background = Kolo.TloPola }; ObrazL(ob, r, po * (folder ? 0.95 : 0.8)); gora.Children.Add(ob); var ten = r; if (JakiPlik(r) != Rodzaj.Nic)
            {
                bool gra = JakiPlik(r) == Rodzaj.Film || JakiPlik(r) == Rodzaj.Dzwiek; ob.Cursor = Cursors.Hand; ob.ToolTip = Listwa.Dymek(Tr("Zobacz bez otwierania")); ob.MouseLeftButtonUp += (s, e) => { e.Handled = true; Zobacz(ten); }; if (JakiPlik(r) == Rodzaj.Film) Nagrania.Chce(r.Otworz, true, () => nr == panelNr);
                var oko1 = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 12, 0) }; oko1.Sama(PanelWindows.Obraz(gra ? ZnakGraj : ZnakOka, 0xFF5FE3C0), Tr("Zobacz bez otwierania"), 26); oko1.ToolTip = Listwa.Dymek(Tr(gra ? "Zagraj tutaj" : "Zobacz bez otwierania")); oko1.Click += (s, e) => Zobacz(ten); g.Children.Add(oko1);
                if (JakiPlik(r) == Rodzaj.Zdjecie) ThreadPool.QueueUserWorkItem(_ => { ImageSource i = null; try { if (((int)File.GetAttributes(ten.Otworz) & 0x401000) == 0) i = Zdjecie(ten.Otworz, 720); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is OverflowException) { } if (i != null) Dispatcher.BeginInvoke(new Action(() => { if (nr == panelNr) { ob.Child = null; ob.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; } })); });
                else if (JakiPlik(r) == Rodzaj.Tekst) ThreadPool.QueueUserWorkItem(_ => { string t = null; try { if (((int)File.GetAttributes(ten.Otworz) & 0x401000) == 0) t = Tekst(ten.Otworz); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } if (!string.IsNullOrWhiteSpace(t)) Dispatcher.BeginInvoke(new Action(() => { if (nr != panelNr) return; var x = Kolo.T(t.Length > 900 ? t.Substring(0, 900) : t, 14, FontWeights.Normal, Kolo.B(0xFF2A2C48)); x.TextAlignment = TextAlignment.Left; x.HorizontalAlignment = HorizontalAlignment.Left; x.VerticalAlignment = VerticalAlignment.Top; ob.Background = Kartki.Kartka; ob.Child = new Border { Child = x, Margin = new Thickness(20, 16, 20, 12), ClipToBounds = true }; })); });
            }
            var na = Kolo.T(r.Nazwa.Split('\n')[0], 24); na.HorizontalAlignment = HorizontalAlignment.Left; na.TextAlignment = TextAlignment.Left; gora.Children.Add(new Przewijany(na, sz, 66) { Margin = new Thickness(0, 12, 0, 4), HorizontalAlignment = HorizontalAlignment.Left });
            var op = Kolo.T(Tr("Sprawdzam…"), 16, FontWeights.Normal, Kolo.Szary); op.TextAlignment = TextAlignment.Left; op.HorizontalAlignment = HorizontalAlignment.Left; op.LineHeight = 23; double miejsce = Math.Max(24, wys - po - dolne - 62); gora.Children.Add(new Przewijany(op, sz, miejsce) { HorizontalAlignment = HorizontalAlignment.Left });   // osiem linijek mieści się całych, dłuższy opis sam się przewija
            ThreadPool.QueueUserWorkItem(_ => { void P(string t) => Dispatcher.BeginInvoke(new Action(() => { if (nr == panelNr) op.Text = t; })); try { DymekPliku.Opisz(ten.Otworz, () => Volatile.Read(ref panelNr) == nr, (t, k) => P(t)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { P(Tr("Nie da się odczytać")); } catch (Exception ex) { Dziennik.Blad(ex, "podgląd obok"); P(""); } });
            if (!dysk)
            {
                var d = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; g.Children.Add(d); var l = new List<string> { r.Otworz }; if (!folder) { var ot = LadB(Tr("Otwórz"), "o-otworz", () => Otworz(ten, Srodek()), true, 54, 20); ot.Margin = new Thickness(0, 0, 0, 12); d.Children.Add(ot); } bool jest = U.WSkrotach(r) || U.ObokUlubione.Contains(r.Otworz, StringComparer.OrdinalIgnoreCase);
                double pt = panelLW < 400 ? 14 : 16;
                Dwa(d, LadB(Tr("Kopiuj do…"), "o-kopiuj-do", () => DokadPliki(l, false), false, 46, pt), LadB(Tr("Przenieś do…"), "o-przenies-do", () => DokadPliki(l, true), false, 46, pt)); Dwa(d, LadB(Tr("Zmień nazwę"), "o-olowek", () => ZmienNazwePliku(ten.Otworz), false, 46, pt), LadB(Tr(jest ? "Zdejmij z ulubionych" : "Do ulubionych"), "o-gwiazda", () => UlubionyL(ten, !jest), jest, 46, pt)); var ko = LadB(Tr("Do kosza"), RysunekKosza, () => WyrzucPliki(l), false, 46, pt); ko.BorderBrush = Kolo.B(0xFFFF8F6B); bool paczka = Archiwum.Jest(ten); Dwa(d, LadB(Tr(paczka ? "Rozpakuj" : "Spakuj"), "o-paczka", () => { if (paczka) RozpakujMenu(ten); else Spakuj(l); }, false, 46, pt), ko, true);
            }
            panelL.Child = g;
        }
        // plik trafia do „Moich skrótów”, folder do ulubionych folderów Zarządcy; w Ładowni widać jedne i drugie razem
        void UlubionyL(Rzecz r, bool tak)
        {
            if (r.Folder) { U.ObokUlubione.RemoveAll(x => x.Equals(r.Otworz, StringComparison.OrdinalIgnoreCase)); if (tak) { if (U.ObokUlubione.Count >= 15) { Powiedz(Tr("Ulubionych jest już 15. Najpierw zdejmij któryś")); return; } U.ObokUlubione.Add(r.Otworz); } }
            if (tak && !r.Folder) { var x = Skrot(r); if (x == null) return; if (!U.Skroty.Contains(x.Id)) U.Skroty.Add(x.Id); U.Usuniete.Remove(x.Id); } if (!tak) { var x = Wszystko.FirstOrDefault(q => q.Id == r.Id) ?? r; if (U.WSkrotach(x)) { ZUlubionych(x); return; } } Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione((tak ? Tr("W ulubionych: ") : Tr("Zdjęte z ulubionych: ")) + r.Nazwa.Split('\n')[0]); Rysuj(null, false);
        }

        // ---------- szukanie ----------
        List<Rzecz> znalezione; string znalezioneDla; int znalezionychRazem, szukaNr; bool szukaTrwa; List<(string folder, List<Rzecz> l, int ile)> grupyL = new List<(string, List<Rzecz>, int)>();
        void SzukajL(string q)
        {
            int nr = ++szukaNr; szukaTrwa = true; var ten = w; var pyt = new CzegoSzukam(q, DateTime.Now); new Thread(() =>
            {
                Thread.Sleep(q == znalezioneDla ? 0 : 180); if (nr != Volatile.Read(ref szukaNr)) return; bool Jeszcze() => nr == Volatile.Read(ref szukaNr); List<SpisPlikow.Plik1> l = null; int ile = 0; try { (l, ile) = SpisPlikow.Szukaj(pyt, Jeszcze); if (ile == 0 && pyt.Komplet != 0 && Jeszcze()) (l, ile) = SpisPlikow.Szukaj(pyt, Jeszcze, true); } catch (Exception ex) { Dziennik.Blad(ex, "szukanie plików"); l = new List<SpisPlikow.Plik1>(); } if (!Jeszcze()) return;
                // rzeczy z poprzednich wyników zostają te same, razem z miniaturami
                // najlepszy folder pierwszy: decyduje jego najlepszy i najnowszy plik, a lista jest już tak ułożona
                var g = l.GroupBy(x => x.Folder, StringComparer.OrdinalIgnoreCase).Take(400).Select(x => (x.Key, x.Take(60).Select(Rz).ToList(), x.Count())).ToList();
                Dispatcher.BeginInvoke(new Action(() => { if (nr != szukaNr || w != ten || w.Filtr != q) return; szukaTrwa = false; znalezioneDla = q; znalezionychRazem = ile; if (znalezione != null) { var byly = new Dictionary<string, Rzecz>(); foreach (var r in znalezione) byly[r.Id] = r; foreach (var x in g) for (int i = 0; i < x.Item2.Count; i++) if (byly.TryGetValue(x.Item2[i].Id, out var st) && st.Ostatnio == x.Item2[i].Ostatnio) x.Item2[i] = st; } grupyL = g; znalezione = g.SelectMany(x => x.Item2).ToList(); wraca = szukajTu?.IsKeyboardFocused == true; Rysuj(null, false); }));
            }) { IsBackground = true, Name = "Velivo-szukanie" }.Start();
        }
        static Rzecz Rz(SpisPlikow.Plik1 x) { var p = x.Sciezka; var e = SpisPlikow.Rozszerzenie(x.Nazwa).ToLowerInvariant(); return new Rzecz { Id = p.ToLowerInvariant(), Nazwa = x.Nazwa, Otworz = p, Folder = x.Katalog, Program = e == ".exe" || e == ".appref-ms", Cel = e == ".exe" ? p : "", Dom = "pliki", Ostatnio = x.Kiedy, Dodano = x.Kiedy }; }
        void RysujZnalezione(Action<FrameworkElement, double, double> Na, double kw, double kh)
        {
            Na(Lad(Tr("Ładownia"), 40, true, Kolo.Mieta), 52, 20); Na(LadPole(kw - 104, 68, 22, Tr("Napisz, czego szukasz, na przykład: zdjęcia z lipca albo faktura za prąd")), 52, 98); var pyt = new CzegoSzukam(w.Filtr, DateTime.Now); bool nowe = znalezioneDla != w.Filtr; if (nowe) SzukajL(w.Filtr);
            var rz = new StackPanel { Orientation = Orientation.Horizontal }; var s0 = Lad(Tr("Szukam:"), 20, false, Kolo.Szary); s0.VerticalAlignment = VerticalAlignment.Center; rz.Children.Add(s0); foreach (var x in pyt.Warunki) { var xx = x; var b = LadB(x.Napis + "  ×", x.Rys, () => { var bez = pyt.Bez(xx); if (szukajTu != null) szukajTu.Text = bez; }, true); b.ToolTip = Listwa.Dymek(Tr("Kliknij, żeby zdjąć ten warunek")); b.Margin = new Thickness(12, 0, 0, 0); rz.Children.Add(b); }
            var tr = SpisPlikow.Teraz; string stan1 = nowe || szukaTrwa ? Tr("Szukam…") : Tr("Znalezione: ") + znalezionychRazem + (grupyL.Count > 1 ? Tr(", w miejscach: ") + grupyL.Count : ""); if (tr != null) stan1 += tr == "" ? " · " + Tr("przeglądam jeszcze Twoje foldery") : " · " + Tr("przeglądam jeszcze dysk ") + tr; var zn = Lad(stan1, 19, false, Kolo.Szary); zn.VerticalAlignment = VerticalAlignment.Center; zn.Margin = new Thickness(18, 0, 0, 0); rz.Children.Add(zn); if (Szer(rz) > kw - 104) rz.LayoutTransform = new ScaleTransform((kw - 104) / Szer(rz), (kw - 104) / Szer(rz)); Na(rz, 52, 184);
            double y = 252, gh = kh - y - 22; var g = grupyL; if (nowe && znalezioneDla == null) return; PrzytnijL(PlikiLadowni()); var wsk = znalezione?.FirstOrDefault(r => r.Id == wybranyL); bool panel = kw >= 1100 && (wsk != null || zaznL.Count > 0); panelLW = kw >= 1500 ? 440 : 350; double gw = kw - 104 - (panel ? panelLW + 30 : 0); if (panel) { panelLH = gh; panelL = new Border { Width = panelLW, Height = gh, CornerRadius = new CornerRadius(34), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(20) }; Na(panelL, kw - 44 - panelLW, y); }
            if (g.Count == 0) { if (nowe || szukaTrwa) return; var t = Lad(Tr(pyt.Puste ? "Napisz choć jedno słowo" : tr != null ? "Na razie nic. Przeglądam dyski, za chwilę poszukam jeszcze raz" : "Nic takiego nie ma. Spróbuj krócej albo zdejmij któryś warunek"), 22, false, Kolo.Szary); Na(t, 52 + Math.Max(0, (gw - Szer(t)) / 2), y + gh * 0.35); return; }
            int kol = Math.Max(1, (int)((gw - 34 + 26) / (KafelW + 26))); double od = kol < 2 ? 0 : Math.Min(48, (gw - 34 - kol * KafelW) / (kol - 1));
            // jeden folder: wszystkie jego pliki w siatce; kilka: każdy ma swój rząd i przycisk do całości
            if (g.Count == 1) { Glowka(Na, g[0], 52, y, gw); Siatka1(Na, g[0].l, 52, y + 62, gw, gh - 62, r => KiedyPlik(r.Ostatnio)); }
            else Lista1(Na, g.Count, KafelH + 26 + 64, 52, y, gw, gh, i => { var c = new Canvas(); void Tu(FrameworkElement e, double x1, double y1) { Canvas.SetLeft(e, x1); Canvas.SetTop(e, y1); c.Children.Add(e); } Glowka(Tu, g[i], 4, 0, gw - 28); for (int j = 0; j < Math.Min(kol, g[i].l.Count); j++) { var b = Kafel(g[i].l[j], KiedyPlik(g[i].l[j].Ostatnio), true); Tu(b, 4 + j * (KafelW + od), 66); } return c; });
            if (panel) RysujPanel(wsk);
        }
        void Glowka(Action<FrameworkElement, double, double> Na, (string folder, List<Rzecz> l, int ile) g, double x, double y, double szer)
        {
            var f = g.folder; var nad = f.Length <= 3 ? null : Path.GetDirectoryName(f); var n = NazwaFolderu(f); var im = new Image { Source = Kolo.Rysunek("folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(n, null)), Width = 50, Height = 50 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Na(im, x, y + 2); var b = LadB(Tr("Pokaż ten folder"), null, () => DoFolderu(f, wybranyL != null && f.Equals(Path.GetDirectoryName(wybranyL), StringComparison.OrdinalIgnoreCase) ? wybranyL : null)); double bw = Szer(b); Na(b, x + szer - bw - 6, y + 4);
            var s = new StackPanel { Orientation = Orientation.Horizontal }; s.Children.Add(Lad(n, 23, true)); var d = Lad((nad == null ? "" : (nad.Length <= 3 ? Tr("dysk ") + nad.Substring(0, 2) : nad)) + "  ·  " + g.ile, 17, false, Kolo.Szary); d.VerticalAlignment = VerticalAlignment.Center; d.Margin = new Thickness(14, 3, 0, 0); s.Children.Add(d); var o = new Border { Child = s, Width = Math.Max(60, szer - bw - 90), ClipToBounds = true, ToolTip = Listwa.Dymek(f) }; Na(o, x + 64, y + 10);
        }
        // spis dysku właśnie doszedł: wyniki od nowa, ale nie wtedy, gdy ktoś już coś wybrał
        void SpisSieZmienil() => Dispatcher.BeginInvoke(new Action(() => { if (grupyL.Count > 0 && SpisPlikow.Teraz != null || !WLadowni || !LadSzuka || nakladka.Visibility == Visibility.Visible || wybranyL != null || zaznL.Count > 0 || listaL != null && listaL.Teraz > 1) return; if (szukaTrwa) return; SzukajL(w.Filtr); }), DispatcherPriority.Background);

        void StartSpisu() { SpisPlikow.Czekaj = () => Przestrzen.CudzyPelnyEkran() || ZProcesorem.Gra; SpisPlikow.Postep += SpisSieZmienil; }
        void KoniecSpisu() { SpisPlikow.Postep -= SpisSieZmienil; SpisPlikow.Koniec(); }

        bool KlawiszLadowni(Key k)
        {
            bool ctrl = Ctrl; if (ctrl && k == Key.A && listaL != null && !WieleGrup) { ZaznaczWszystkoL(); return true; } if (ctrl && k == Key.F && szukajTu != null) { szukajTu.Focus(); szukajTu.SelectAll(); return true; } if (ctrl && k == Key.V && w.Sciezka != null) { Wklej(w.Sciezka); return true; } if (k == Key.F5) { PoPlikach(); return true; } if (k == Key.PageDown || k == Key.PageUp) { listaL?.Przesun(k == Key.PageDown ? 2 : -2); return listaL != null; }
            var r = zaznL.Count == 1 ? zaznL[0] : zaznL.Count > 1 ? null : wybranaL; if (r == null && zaznL.Count == 0 || panelL == null) return false; var l = zaznL.Count > 0 ? zaznL.Select(x => x.Otworz).ToList() : new List<string> { r.Otworz }; if (ctrl && k == Key.C) DoSchowka(l, false); else if (ctrl && k == Key.X) DoSchowka(l, true); else if (k == Key.Delete) WyrzucPliki(l); else if (r == null) return false; else if (k == Key.F2) ZmienNazwePliku(r.Otworz); else if (k == Key.Space) Zobacz(r); else return false; return true;
        }
        void SprawdzWybor() { if (ladBylo != w) { wybranyL = null; wybranaL = null; klikL = null; odL = null; zaznL.Clear(); } }
    }
}
