using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🎞 własny film jako tło (właściciel 2026-12-27: „możliwość wgrywania swoich ruchomych tapet na przykład z filmików”): w kółko i bez dźwięku. Koniec przenika w początek, więc nie widać skoku. Odtwarza Windows swoimi kodekami, zwykle na karcie graficznej.
    // Pod spodem leży zapisana klatka: widać ją przy starcie, gdy film stoi i na listwie pod programem
    sealed class FilmTla
    {
        const double Przenikanie = 0.9; internal static readonly string[] Rozszerzenia = { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm" };
        // klatka sprzed osobnych klatek dla każdego filmu należy do pierwszego pulpitu
        internal static void Przejmij(string p) { var stara = Path.Combine(Dziennik.Folder, "tlo-film.jpg"); try { if (!File.Exists(stara)) return; if (ToFilm(p) && !File.Exists(Klatka(p))) File.Move(stara, Klatka(p)); else File.Delete(stara); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); } }
        // klatka filmu, osobna dla każdego, bo pulpity mogą mieć różne filmy
        internal static string Klatka(string p) { uint h = 2166136261; foreach (char z in p.ToLowerInvariant()) h = unchecked((h ^ z) * 16777619); return Path.Combine(Dziennik.Folder, "tlo-film-" + h.ToString("x8") + ".jpg"); }
        internal static bool ToFilm(string p) => p != null && Rozszerzenia.Any(x => p.EndsWith(x, StringComparison.OrdinalIgnoreCase));

        readonly Canvas gdzie; readonly Uri plik; readonly Action zepsuty; MediaElement teraz, drugi; bool gra, przenika, koniec;
        internal FilmTla(Canvas gdzie, string p, Action zepsuty) { this.gdzie = gdzie; plik = new Uri(p); this.zepsuty = zepsuty; teraz = Nowy(); teraz.Play(); gra = true; }
        MediaElement Nowy()
        {
            var m = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true, Volume = 0, Stretch = Stretch.Fill, IsHitTestVisible = false, Opacity = 0, Source = plik };
            m.MediaOpened += (s, e) => { if (koniec) return; Uloz(); if (m == teraz) m.Opacity = 1; }; m.MediaEnded += (s, e) => { if (koniec || m != teraz || przenika) return; m.Position = TimeSpan.Zero; m.Play(); };
            m.MediaFailed += (s, e) => { if (koniec) return; Dziennik.Uwaga("film tła: " + e.ErrorException?.Message); zepsuty(); }; gdzie.Children.Insert(1, m); return m;
        }
        // jak zdjęcie: zakrywa całe okno, a nadmiar wychodzi równo poza oba brzegi
        internal void Uloz()
        {
            double W = gdzie.ActualWidth, H = gdzie.ActualHeight; foreach (var m in new[] { teraz, drugi }) { if (m == null || m.NaturalVideoWidth == 0 || W < 1) continue; double s = Math.Max(W / m.NaturalVideoWidth, H / m.NaturalVideoHeight); m.Width = m.NaturalVideoWidth * s; m.Height = m.NaturalVideoHeight * s; Canvas.SetLeft(m, (W - m.Width) / 2); Canvas.SetTop(m, (H - m.Height) / 2); }
        }
        internal void Graj(bool tak) { if (gra == tak || koniec) return; gra = tak; if (tak) { teraz.Play(); if (przenika) drugi.Play(); } else { teraz.Pause(); drugi?.Pause(); } }
        internal void Krok()
        {
            if (!gra || koniec || !teraz.NaturalDuration.HasTimeSpan) return; double ile = teraz.NaturalDuration.TimeSpan.TotalSeconds, zostalo = ile - teraz.Position.TotalSeconds; if (ile < 4 * Przenikanie) return;
            if (drugi == null) { if (zostalo < 5) { drugi = Nowy(); drugi.Play(); drugi.Pause(); } return; }   // otwarcie trwa chwilę, więc wcześniej
            if (!przenika) { if (zostalo > Przenikanie || !drugi.NaturalDuration.HasTimeSpan) return; przenika = true; Panel.SetZIndex(teraz, 0); Panel.SetZIndex(drugi, 1); drugi.Position = TimeSpan.Zero; drugi.Play(); }
            drugi.Opacity = Math.Max(0, Math.Min(1, drugi.Position.TotalSeconds / Przenikanie)); if (drugi.Opacity < 1) return;
            var stary = teraz; teraz = drugi; drugi = stary; przenika = false; stary.Pause(); stary.Opacity = 0; stary.Position = TimeSpan.Zero;
        }
        internal void Zamknij() { if (koniec) return; koniec = true; foreach (var m in new[] { teraz, drugi }) if (m != null) { m.Close(); gdzie.Children.Remove(m); } }

        // sprawdza, czy Windows umie ten film, i zapisuje jego klatkę; wynik najpóźniej po 10 sekundach
        internal static void Sprawdz(string p, Action<bool> wynik)
        {
            var g = new MediaPlayer { IsMuted = true, Volume = 0, ScrubbingEnabled = true }; bool juz = false; int proby = 0; var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            void Koniec(bool ok) { if (juz) return; juz = true; z.Stop(); g.Close(); wynik(ok); }
            g.MediaFailed += (s, e) => { Dziennik.Uwaga("film tła: " + e.ErrorException?.Message); Koniec(false); }; bool otwarty = false; int po = 0; g.MediaOpened += (s, e) => { otwarty = true; g.Pause(); g.Position = TimeSpan.FromSeconds(g.NaturalDuration.HasTimeSpan ? Math.Min(1, g.NaturalDuration.TimeSpan.TotalSeconds / 3) : 0); };
            z.Tick += Dziennik.Pewnie(() =>
            {
                if (juz) return; if (++proby > 40) { Koniec(false); return; } if (!otwarty) return; if (!g.HasVideo || g.NaturalVideoWidth < 16) { Koniec(false); return; } if (++po < 3) return;
                try
                {
                    double s = Math.Min(1, 1920.0 / g.NaturalVideoWidth); int w = (int)(g.NaturalVideoWidth * s), h = (int)(g.NaturalVideoHeight * s); var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawVideo(g, new Rect(0, 0, w, h)); var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v);
                    Directory.CreateDirectory(Dziennik.Folder); var k = new JpegBitmapEncoder { QualityLevel = 90 }; k.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Klatka(p))) k.Save(f); Koniec(true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.COMException) { Dziennik.Blad(ex, "film tła"); Koniec(false); }
            }); g.Open(new Uri(p)); z.Start(); g.Play();
        }
    }
}
