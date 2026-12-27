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
        MediaPlayer gra; int ktoryPodglad;
        void KoniecPodgladu() { ktoryPodglad++; if (gra != null) { gra.Close(); gra = null; Podklad.Zatrzymany(U.PodkladStoi); } }

        void Zobacz(Rzecz r)
        {
            var co = JakiPlik(r); if (co == Rodzaj.Nic) return; var obok = (w.T == Typ.Zarzadca ? zTu.L.Where(x => !x.Folder).Select(DoZobaczenia) : Lista()).Where(x => JakiPlik(x) != Rodzaj.Nic).ToList(); if (!obok.Any(x => x.Id == r.Id)) obok = new System.Collections.Generic.List<Rzecz> { r }; int tu = obok.FindIndex(x => x.Id == r.Id);
            Nakladka(); int nr = ktoryPodglad; double W = Ekran.ActualWidth, H = Ekran.ActualHeight, d = Math.Min(H * 0.88, W * 0.8); var c = Srodek(); var dy = Dysk(c, d, "", 16); var g = new Grid(); dy.Child = g;
            var t = Kolo.T(r.Nazwa.Split('\n')[0], Math.Max(14, d * 0.026)); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, d * 0.055, 0, 0); g.Children.Add(new Przewijany(t, d * 0.5));
            var dol = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, d * 0.055) }; g.Children.Add(dol);
            Button P(string n, Action a, bool m) { var b = Przycisk(n, 15, a, m); b.Height = 42; b.Margin = new Thickness(5, 0, 5, 0); dol.Children.Add(b); return b; }
            void Tresc(FrameworkElement e) { e.Margin = new Thickness(0, 0, 0, d * 0.02); g.Children.Insert(0, e); } void Slowo(string s) { var x = Kolo.T(s, 16, FontWeights.Normal, Kolo.Szary); x.MaxWidth = d * 0.6; x.VerticalAlignment = VerticalAlignment.Center; Tresc(x); }
            void Wtle<T>(Func<T> czytaj, Action<T> pokaz) => ThreadPool.QueueUserWorkItem(_ => { T w = default; string blad = null; try { w = czytaj(); } catch (Exception ex) { blad = Tr("Nie udało się pokazać tego pliku"); if (!(ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is FileFormatException)) Dziennik.Blad(ex, "podgląd pliku"); } Dispatcher.BeginInvoke(new Action(() => { if (nr != ktoryPodglad) return; if (blad != null) Slowo(blad); else pokaz(w); })); });

            if (co == Rodzaj.Zdjecie) { int px = (int)(d * 1.5); Wtle(() => Zdjecie(r.Otworz, px), i => { double mx = d * 0.78, my = d * 0.7, pr = i.Width / Math.Max(1, i.Height), w0 = Math.Min(mx, my * pr), h0 = w0 / pr, kat = Math.Sqrt(w0 * w0 + h0 * h0); if (kat > d * 0.9) { w0 *= d * 0.9 / kat; h0 *= d * 0.9 / kat; } Tresc(new Border { Width = w0, Height = h0, CornerRadius = new CornerRadius(Math.Min(28, Math.Min(w0, h0) / 4)), Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }); }); }
            else if (co == Rodzaj.Dzwiek)
            {
                bool leci = false; double b = d * 0.34; Kolo k = null; void Znak() => k.Sama(PanelWindows.Obraz(leci ? "M8,6 V18 M16,6 V18" : "M8,5 L19,12 L8,19 Z", leci ? Pom : Ziel), Tr(leci ? "Zatrzymaj" : "Posłuchaj"), b * 0.5);
                k = new Kolo(b, Kolo.TloMenu, Kolo.Mieta) { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; Znak(); g.Children.Insert(0, k);
                k.Click += (s, e) => { if (gra == null) { gra = new MediaPlayer { Volume = 0.99 }; Podklad.Zatrzymany(true); gra.MediaEnded += (q, z) => { gra?.Stop(); leci = false; Znak(); }; gra.MediaFailed += (q, z) => { leci = false; Znak(); Powiedz(Tr("Nie udało się pokazać tego pliku")); }; gra.Open(new Uri(r.Otworz)); } leci = !leci; if (leci) gra.Play(); else gra.Pause(); Znak(); };
            }
            else if (co == Rodzaj.Film) Film(r.Otworz, d, g, dol, P, Slowo, nr);
            else Wtle(() => Tekst(r.Otworz), s =>
            {
                if (s.Trim() == "") { Slowo(Tr("Ten plik jest pusty")); return; } var x = Kolo.T(s, Math.Max(14, d * 0.023), FontWeights.Normal); x.TextAlignment = TextAlignment.Left; x.HorizontalAlignment = HorizontalAlignment.Left; var sv = new ScrollViewer { Width = d * 0.7, Height = d * 0.62, Content = x, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FocusVisualStyle = null }; Tresc(sv);
                sv.Loaded += (q, e) => { if (sv.ScrollableHeight < 2) return; var nizej = Przycisk(Tr("Niżej"), 15, () => { if (sv.VerticalOffset >= sv.ScrollableHeight - 1) sv.ScrollToTop(); else sv.ScrollToVerticalOffset(sv.VerticalOffset + sv.ViewportHeight * 0.85); }, false); nizej.Height = 42; nizej.Margin = new Thickness(5, 0, 5, 0); dol.Children.Insert(0, nizej); };
            });
            P(Tr("Otwórz"), () => { ZamknijNakladke(); Otworz(r, Srodek()); }, false); var wroc = P(Tr("Wróć"), ZamknijNakladke, true); if (co == Rodzaj.Film) dol.Children[0].Focus(); else wroc.Focus(); if (obok.Count < 2) return;
            double s2 = Math.Max(48, Math.Min(76, d * 0.1)); void Strzalka(string z, string n, double x, int o) { var k = new Kolo(s2, Kolo.TloMenu, Kolo.Linia) { ToolTip = Listwa.Dymek(n) }; k.Sama(PanelWindows.Obraz(z, Nieb), n, s2 * 0.5); k.Click += (q, e) => Zobacz(obok[((tu + o) % obok.Count + obok.Count) % obok.Count]); k.Postaw(nakladka, new Point(x, c.Y)); }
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
