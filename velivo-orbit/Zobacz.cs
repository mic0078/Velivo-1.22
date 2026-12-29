using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 👁 rzut oka na plik bez otwierania programu: zdjęcie, film, dźwięk albo tekst w dużej kuli; strzałki obok przechodzą do następnego takiego pliku z tego samego miejsca
    sealed partial class Okno
    {
        const string ZnakOka = "M2.5,12 C6.5,5.5 17.5,5.5 21.5,12 C17.5,18.5 6.5,18.5 2.5,12 Z M12,9.2 A2.8,2.8 0 1 1 11.99,9.2 Z", Lewo = "M15,5 L8,12 L15,19", Prawo = "M9,5 L16,12 L9,19";
        enum Rodzaj { Nic, Zdjecie, Dzwiek, Tekst, Film }
        static Rodzaj JakiPlik(Rzecz r)
        {
            if (r == null || r.Folder || r.Program) return Rodzaj.Nic; string e; try { e = Path.GetExtension(r.Otworz).ToLowerInvariant(); } catch (ArgumentException) { return Rodzaj.Nic; } if (FilmTla.ToFilm(e)) return Rodzaj.Film;
            switch (e) { case ".jpg": case ".jpeg": case ".png": case ".bmp": case ".gif": case ".tif": case ".tiff": return Rodzaj.Zdjecie; case ".wav": case ".mp3": case ".flac": case ".m4a": case ".wma": case ".aac": return Rodzaj.Dzwiek; case ".txt": case ".md": case ".log": case ".csv": case ".ini": case ".srt": case ".lrc": case ".json": case ".xml": return Rodzaj.Tekst; default: return Rodzaj.Nic; }
        }
        MediaPlayer gra; Action zanotujGre; int ktoryPodglad; bool grajDalej;   // grajDalej - zaraz ruszy następny z kolejki, więc muzyka Orbita nie wraca na chwilę pomiędzy
        internal void KoniecPodgladu() { ktoryPodglad++; var za = zanotujGre; zanotujGre = null; if (gra == null) return; try { za?.Invoke(); } catch (Exception ex) { Dziennik.Blad(ex, "historia"); } gra.Close(); gra = null; if (!grajDalej) Podklad.Zatrzymany(U.PodkladStoi); }

        void Zobacz(Rzecz r)
        {
            if (JakiPlik(r) == Rodzaj.Nic) return; var obok = (w.T == Typ.Zarzadca ? zTu.L.Where(x => !x.Folder).Select(DoZobaczenia) : WLadowni ? PlikiLadowni() : Lista()).Where(x => JakiPlik(x) != Rodzaj.Nic).ToList(); if (!obok.Any(x => x.Id == r.Id)) obok = new System.Collections.Generic.List<Rzecz> { r }; Podejrzyj(new Kolejnosc { L = obok, Nr = obok.FindIndex(x => x.Id == r.Id) }, false, JakiPlik(r) == Rodzaj.Film, false);
        }
        // zdjęcie idzie do schowka jako obraz i jako plik: wklei się w rozmowie, w dokumencie i w folderze (właściciel 2026-12-28: „brakuje kopiuj i edytuj”)
        void KopiujZPodgladu(Rzecz r, Rodzaj co)
        {
            var l = new System.Collections.Generic.List<string> { r.Otworz }; if (co != Rodzaj.Zdjecie) { DoSchowka(l, false); return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                BitmapSource b = null; try { b = (BitmapSource)Zdjecie(r.Otworz, int.MaxValue); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is FileFormatException || ex is OutOfMemoryException || ex is ArgumentException || ex is OverflowException) { Dziennik.Blad(ex, "kopiowanie obrazu"); }
                Dispatcher.BeginInvoke(new Action(() => { if (b == null) DoSchowka(l, false); else ObrazDoSchowka(b, 0, ok => { if (ok) Dzwiek.Graj("odlozenie"); MeldujZmiane(ok ? Meldunki.Gotowe : Meldunki.Blad, Tr(ok ? "Skopiowane" : "Nie udało się skopiować"), Tr(ok ? "Wklej w rozmowie, dokumencie albo folderze" : "Schowek jest zajęty przez inny program. Spróbuj jeszcze raz")); }, r.Otworz); }));
            });
        }
        // program, który Windows ma do poprawiania takich plików; gdy żadnego nie wybrano, Paint albo Notatnik
        internal static Func<string, string, string, bool> Poprawia = (plik, arg, jak) => { if (Paczka.PrzezPulpit(plik, arg, jak)) return true; try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(plik, arg) { UseShellExecute = true, Verb = jak })) return true; } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is IOException) { return false; } };
        void Edytuj(Rzecz r, Rodzaj co)
        {
            var n = r.Nazwa.Split('\n')[0]; Dzwiek.Graj("program"); Powiedz(Tr("Otwieram do poprawek: ") + n); ThreadPool.QueueUserWorkItem(_ => { if (!Poprawia(r.Otworz, "", "edit") && !Poprawia(co == Rodzaj.Zdjecie ? "mspaint.exe" : "notepad.exe", "\"" + r.Otworz + "\"", "")) Dispatcher.BeginInvoke(new Action(() => Powiedz(Tr("Nie ma programu do poprawiania tego pliku. Trzeba go najpierw zainstalować")))); });
        }
        void Podejrzyj(Kolejnosc q, bool wznow, bool graj, bool sam)
        {
            var r = q.L[q.Nr]; var co = JakiPlik(r); bool nagranie = co == Rodzaj.Film || co == Rodzaj.Dzwiek; grajDalej = nagranie && graj && gra != null; try { Nakladka(); } finally { grajDalej = false; } int nr = ktoryPodglad; double W = Ekran.ActualWidth, H = Ekran.ActualHeight, d = Math.Min(H * 0.88, W * 0.8); var c = Srodek(); var dy = Dysk(c, d, "", 16); var g = new Grid(); dy.Child = g;
            var t = Kolo.T(r.Nazwa.Split('\n')[0], Math.Max(14, d * 0.026)); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, d * 0.055, 0, 0); g.Children.Add(new Przewijany(t, d * 0.5));
            if (q.Nazwa != null) { var gdzie1 = Kolo.T(q.Nazwa + " · " + (q.Nr + 1) + Tr(" z ") + q.L.Count, Math.Max(13, d * 0.018), FontWeights.Normal, Kolo.Jasny ? Kolo.Szary : Slonce); gdzie1.VerticalAlignment = VerticalAlignment.Top; gdzie1.Margin = new Thickness(0, d * 0.055 + Math.Max(14, d * 0.026) * 1.45, 0, 0); g.Children.Add(new Przewijany(gdzie1, d * 0.56)); }
            // u góry pasek nagrania, pod nim to, co robi się z plikiem, najniżej otwieranie i powrót
            var spod = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, d * (nagranie ? 0.035 : 0.055)) }; g.Children.Add(spod); var pasekN = new StackPanel(); spod.Children.Add(pasekN); StackPanel Rzad1() { var x = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) }; spod.Children.Add(x); return x; } var gorny = nagranie ? Rzad1() : null; var dol = Rzad1();
            double pg = d < 560 ? 13 : 15, wg = d < 560 ? 36 : 42; Button P(string n, Action a, bool m) { var b = Przycisk(n, pg, a, m); b.Height = wg; b.Margin = new Thickness(5, 0, 5, 0); dol.Children.Add(b); return b; } Button PZ(string znak, string n, Action a, bool m) { var b = PrzyciskZ(znak, n, a, m, pg); b.Height = wg; b.Margin = new Thickness(5, 0, 5, 0); if (d < 560) b.Padding = new Thickness(12, 3, 12, 4); gorny.Children.Add(b); return b; }
            void Tresc(FrameworkElement e) { e.Margin = new Thickness(0, 0, 0, d * 0.02); g.Children.Insert(0, e); } void Slowo(string s) { var x = Kolo.T(s, 16, FontWeights.Normal, Kolo.Szary); x.MaxWidth = d * 0.6; x.VerticalAlignment = VerticalAlignment.Center; Tresc(x); }
            void Wtle<T>(Func<T> czytaj, Action<T> pokaz) => ThreadPool.QueueUserWorkItem(_ => { T w = default; string blad = null; try { w = czytaj(); } catch (Exception ex) { blad = Tr("Nie udało się pokazać tego pliku"); if (!(ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is FileFormatException)) Dziennik.Blad(ex, "podgląd pliku"); } Dispatcher.BeginInvoke(new Action(() => { if (nr != ktoryPodglad) return; if (blad != null) Slowo(blad); else pokaz(w); })); });

            TextBlock dalej = null; if (q.Nazwa != null) { dalej = Kolo.T("", Math.Max(12.5, d * 0.017), FontWeights.Normal, Kolo.Szary); dalej.MaxWidth = d * 0.4; dalej.TextWrapping = TextWrapping.NoWrap; dalej.TextTrimming = TextTrimming.CharacterEllipsis; } void Dalej1() { int n = q.Nastepny(); if (dalej != null) dalej.Text = n < 0 ? Tr("To już ostatni") : Tr("Dalej: ") + NazwaPliku(q.L[n].Otworz); } Dalej1();
            if (co == Rodzaj.Zdjecie) { int px = (int)(d * 1.5); Wtle(() => Zdjecie(r.Otworz, px), i => { double mx = d * 0.78, my = d * 0.7, pr = i.Width / Math.Max(1, i.Height), w0 = Math.Min(mx, my * pr), h0 = w0 / pr, kat = Math.Sqrt(w0 * w0 + h0 * h0); if (kat > d * 0.9) { w0 *= d * 0.9 / kat; h0 *= d * 0.9 / kat; } Tresc(new Border { Width = w0, Height = h0, CornerRadius = new CornerRadius(Math.Min(28, Math.Min(w0, h0) / 4)), Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }); }); }
            else if (nagranie)
            {
                Gracz(r, q, co == Rodzaj.Film, graj, wznow, sam, d, g, pasekN, PZ, Slowo, nr); Border panel = null; UIElement kreska = null; Button bib = null; void Zamknij1() { if (panel == null) return; nakladka.Children.Remove(panel); if (kreska != null) nakladka.Children.Remove(kreska); panel = null; kreska = null; }
                bib = PZ(ZnakPlus, Tr("Do biblioteki"), () =>
                {
                    if (panel != null) { Zamknij1(); return; } double obok = W / 2 - d / 2 - 26, sz = Math.Min(430, Math.Max(300, obok)), wy = Math.Min(440, H - 40); bool miesci = obok >= 300; panel = PanelBibliotek(new System.Collections.Generic.List<string> { r.Otworz }, new System.Collections.Generic.List<string>(), sz, wy, Zamknij1); panel.Measure(new Size(sz, wy)); double x = miesci ? W - sz - 16 : (W - sz) / 2, y = miesci ? Math.Min(H - panel.DesiredSize.Height - 16, c.Y + 80) : (H - panel.DesiredSize.Height) / 2; Canvas.SetLeft(panel, x); Canvas.SetTop(panel, Math.Max(10, y)); Panel.SetZIndex(panel, 6);
                    if (miesci) { var od = bib.TranslatePoint(new Point(bib.ActualWidth / 2, 0), nakladka); double y2 = Math.Max(10, y) + 60; kreska = new System.Windows.Shapes.Path { Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M{0:0},{1:0} C{2:0},{3:0} {4:0},{5:0} {6:0},{7:0}", od.X, od.Y - 4, od.X + 90, od.Y - 60, x - 120, y2 - 20, x, y2)), Stroke = Kolo.Mieta, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 4 }, Opacity = 0.75, IsHitTestVisible = false }; Panel.SetZIndex(kreska, 5); nakladka.Children.Add(kreska); } nakladka.Children.Add(panel);
                }, false);
                if (q.Nazwa != null && q.L.Count > 2) { Button lo = null; lo = PZ(ZnakLosowo, Tr("Losowo"), () => { if (q.Losowo) q.Uloz(); else q.Potasuj(true); lo.BorderBrush = q.Losowo ? Kolo.Mieta : Kolo.Linia; Dalej1(); }, q.Losowo); }
            }
            else Wtle(() => Tekst(r.Otworz), s =>
            {
                if (s.Trim() == "") { Slowo(Tr("Ten plik jest pusty")); return; } var x = Kolo.T(s, Math.Max(14, d * 0.023), FontWeights.Normal); x.TextAlignment = TextAlignment.Left; x.HorizontalAlignment = HorizontalAlignment.Left; var sv = new ScrollViewer { Width = d * 0.7, Height = d * 0.62, Content = x, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FocusVisualStyle = null }; Tresc(sv);
                sv.Loaded += (q, e) => { if (sv.ScrollableHeight < 2) return; var nizej = Przycisk(Tr("Niżej"), 15, () => { if (sv.VerticalOffset >= sv.ScrollableHeight - 1) sv.ScrollToTop(); else sv.ScrollToVerticalOffset(sv.VerticalOffset + sv.ViewportHeight * 0.85); }, false); nizej.Height = 42; nizej.Margin = new Thickness(5, 0, 5, 0); dol.Children.Insert(0, nizej); };
            });
            // usuwanie prosto z podglądu (właściciel 2026-12-28): po nim od razu następny plik, a po „Nie” ten sam
            var us = P(Tr("Usuń"), () => WyrzucPliki(new System.Collections.Generic.List<string> { r.Otworz }, tak =>
            {
                if (nakladka.Visibility == Visibility.Visible || zamyka) return; if (tak) { q.L = q.L.Where(x => x != r).ToList(); if (q.L.Count == 0) return; q.Nr = Math.Min(q.Nr, q.L.Count - 1); } Podejrzyj(q, true, false, false);
            }), false); us.BorderBrush = Kolo.B(0xFFFF8F6B); P(Tr("Kopiuj"), () => KopiujZPodgladu(r, co), false); if (co == Rodzaj.Zdjecie || co == Rodzaj.Tekst) P(Tr("Edytuj"), () => { ZamknijNakladke(); Edytuj(r, co); }, false); P(Tr("Otwórz"), () => { ZamknijNakladke(); Otworz(r, Srodek()); }, false); var wroc = P(Tr("Wróć"), ZamknijNakladke, true); if (dalej != null) spod.Children.Add(dalej); if (nagranie && graj) gorny.Children[0].Focus(); else wroc.Focus(); if (q.L.Count < 2) return;
            double s2 = Math.Max(48, Math.Min(76, d * 0.1)); void Strzalka(string z, string n, double x, int o) { var k = new Kolo(s2, Kolo.TloMenu, Kolo.Linia) { ToolTip = Listwa.Dymek(n) }; k.Sama(PanelWindows.Obraz(z, Nieb), n, s2 * 0.5); k.Click += (s, e) => { q.Nr = ((q.Nr + o) % q.L.Count + q.L.Count) % q.L.Count; Podejrzyj(q, wznow, q.Nazwa != null || JakiPlik(q.L[q.Nr]) == Rodzaj.Film || wznow, false); }; k.Postaw(nakladka, new Point(x, c.Y)); }
            double ox = Math.Min(d / 2 + s2 * 0.75, W / 2 - s2 / 2 - 6); Strzalka(Lewo, Tr("Poprzedni"), c.X - ox, -1); Strzalka(Prawo, Tr("Następny"), c.X + ox, 1);
        }
        // zdjęcie z telefonu bywa zapisane bokiem z dopiskiem, jak je obrócić
        internal static ImageSource Zdjecie(string plik, int px)
        {
            using (var f = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int obrot = 1; try { var k = BitmapFrame.Create(f, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); if (k.PixelWidth < px) px = 0; if (k.Metadata is BitmapMetadata m && m.GetQuery("/app1/ifd/{ushort=274}") is ushort o) obrot = o; } catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException) { }
                f.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (px > 0) b.DecodePixelWidth = px; b.Rotation = obrot == 3 ? Rotation.Rotate180 : obrot == 6 ? Rotation.Rotate90 : obrot == 8 ? Rotation.Rotate270 : Rotation.Rotate0; b.StreamSource = f; b.EndInit(); b.Freeze(); return b;
            }
        }
        // początek pliku; starsze polskie pliki bez znacznika są w windows-1250
        internal static string Tekst(string plik)
        {
            var b = new byte[60000]; int n = 0; using (var f = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { int r; while (n < b.Length && (r = f.Read(b, n, b.Length - n)) > 0) n += r; }
            if (n > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF)) return (b[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(b, 2, n - 2); int o = n > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0, k = n; if (n == b.Length) { while (k > n - 4 && (b[k - 1] & 0xC0) == 0x80) k--; if (k > 0 && b[k - 1] >= 0xC0) k--; }   // nie w połowie litery
            try { return new UTF8Encoding(false, true).GetString(b, o, k - o); } catch (DecoderFallbackException) { return Encoding.GetEncoding(1250).GetString(b, 0, n); }
        }
        Kolo oko;
        void PokazOko(Kolo k) { SchowajOko(); if (uklada || ciagniete != null || JakiPlik(k.R) == Rodzaj.Nic) return; double d = Math.Max(30, Math.Min(42, k.D * 0.26)); var r = k.R; oko = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Zobacz bez otwierania")) }; Panel.SetZIndex(oko, 40); oko.Sama(PanelWindows.Obraz(ZnakOka, Nieb), Tr("Zobacz bez otwierania"), d * 0.6); oko.Click += (s, e) => Zobacz(r); oko.MouseLeave += (s, e) => { if (!k.IsMouseOver) SchowajOko(); }; oko.Postaw(pole, new Point(k.Srodek.X - k.D * 0.36, k.Srodek.Y - k.D * 0.36)); }
        void SchowajOko() { if (oko == null) return; pole.Children.Remove(oko); oko = null; }
    }
}
