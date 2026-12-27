using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎬 prosty podgląd filmu bez otwierania programu (właściciel 2026-12-27: „przydałby się prosty podgląd video w Orbit bez konieczności otwierania programu jakiegoś”): rusza sam, z dźwiękiem; muzyka Orbita w tym czasie milczy.
    // Kliknięcie w film zatrzymuje i puszcza, pasek pod nim przewija. Odtwarza Windows, więc formatu, którego nie zna, nie pokaże i mówi o tym słowami
    sealed partial class Okno
    {
        internal static bool DaSieZobaczyc(Wpis x) => !x.Folder && JakiPlik(DoZobaczenia(x)) != Rodzaj.Nic;
        static Rzecz DoZobaczenia(Wpis x) => new Rzecz { Id = x.Sciezka.ToLowerInvariant(), Nazwa = x.Nazwa, Otworz = x.Sciezka };

        void Film(string plik, double d, Grid g, StackPanel dol, Func<string, Action, bool, Button> P, Action<string> Slowo, int nr)
        {
            var m = gra = new MediaPlayer { Volume = 0.99, ScrubbingEnabled = true }; Podklad.Zatrzymany(true); bool leci = true, suwa = false, otwarty = false; double szer = d * 0.42;
            var ekran = new Border { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, d * 0.05), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed }; g.Children.Insert(0, ekran);
            var tor = new Border { Width = szer, Height = 8, CornerRadius = new CornerRadius(4), Background = Kolo.Tor }; var ile = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; var czas = Kolo.T("0:00", 14, FontWeights.Normal, Kolo.Szary); czas.Margin = new Thickness(0, 2, 0, 0); czas.HorizontalAlignment = HorizontalAlignment.Center;
            var pas = new Grid { Width = szer, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.Hand }; pas.Children.Add(tor); pas.Children.Add(ile); System.Windows.Automation.AutomationProperties.SetName(pas, Tr("Czas filmu")); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, d * 0.055 + 48), Visibility = Visibility.Collapsed }; sp.Children.Add(pas); sp.Children.Add(czas); g.Children.Add(sp);
            string C(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); TimeSpan Calosc() => m.NaturalDuration.HasTimeSpan ? m.NaturalDuration.TimeSpan : TimeSpan.Zero;
            void Pokaz(TimeSpan t) { var c = Calosc(); ile.Width = c.Ticks > 0 ? szer * Math.Max(0, Math.Min(1, t.Ticks / (double)c.Ticks)) : 0; var s = C(t) + " / " + C(c); if (czas.Text != s) czas.Text = s; }
            Button guzik = null; void Stan(bool tak) { leci = tak; if (tak) m.Play(); else m.Pause(); Napis(guzik).Text = Tr(tak ? "Zatrzymaj" : "Odtwarzaj"); System.Windows.Automation.AutomationProperties.SetName(guzik, Napis(guzik).Text); }
            guzik = P(Tr("Zatrzymaj"), () => { if (otwarty) Stan(!leci); }, false); ekran.MouseLeftButtonUp += (s, e) => { e.Handled = true; Stan(!leci); };
            void Skocz(MouseEventArgs e) { var t = TimeSpan.FromTicks((long)(Calosc().Ticks * Math.Max(0, Math.Min(1, e.GetPosition(pas).X / szer)))); m.Position = t; Pokaz(t); }
            pas.MouseLeftButtonDown += (s, e) => { e.Handled = true; suwa = pas.CaptureMouse(); Skocz(e); }; pas.MouseMove += (s, e) => { if (suwa) Skocz(e); }; pas.MouseLeftButtonUp += (s, e) => { e.Handled = true; pas.ReleaseMouseCapture(); }; pas.LostMouseCapture += (s, e) => suwa = false;
            var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; z.Tick += Dziennik.Pewnie(() => { if (nr != ktoryPodglad) { z.Stop(); return; } if (!suwa) Pokaz(m.Position); });
            void Nie() { if (nr != ktoryPodglad || otwarty) return; guzik.Visibility = Visibility.Collapsed; Slowo(Tr("Windows nie umie pokazać tego filmu. Otwórz go w programie")); }
            m.MediaFailed += (s, e) => { Dziennik.Uwaga("podgląd filmu: " + e.ErrorException?.Message); Nie(); }; m.MediaEnded += (s, e) => { if (nr != ktoryPodglad) return; m.Position = TimeSpan.Zero; Stan(false); Pokaz(TimeSpan.Zero); };
            m.MediaOpened += (s, e) =>
            {
                if (nr != ktoryPodglad) return; var (w0, h0) = WymiaryFilmu(m); if ( w0 < 2 || h0 < 2) { Nie(); return; } otwarty = true;
                // film ma się zmieścić w kuli razem z rogami; nagrany telefonem bokiem jest obracany
                void Uloz(int kat) { bool bok = kat % 180 != 0; double sw = bok ? h0 : w0, sh = bok ? w0 : h0, pr = sw / sh, w1 = Math.Min(d * 0.82, d * 0.56 * pr), h1 = w1 / pr, prze = Math.Sqrt(w1 * w1 + h1 * h1); if (prze > d * 0.9) { w1 *= d * 0.9 / prze; h1 *= d * 0.9 / prze; } ekran.Width = w1; ekran.Height = h1; ekran.CornerRadius = new CornerRadius(Math.Min(22, Math.Min(w1, h1) / 6)); ekran.Background = new DrawingBrush(new VideoDrawing { Player = m, Rect = new Rect(0, 0, w0, h0) }) { Stretch = Stretch.Fill, RelativeTransform = Obrot(kat) }; }
                Uloz(0); ekran.Visibility = sp.Visibility = Visibility.Visible; Pokaz(TimeSpan.Zero); z.Start(); ThreadPool.QueueUserWorkItem(_ => { int kat = 0; try { kat = ObrotFilmu(plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } if (kat != 0) Dispatcher.BeginInvoke(new Action(() => { if (nr == ktoryPodglad) Uloz(kat); })); });
            };
            try { m.Open(new Uri(plik)); m.Play(); } catch (Exception ex) when (ex is UriFormatException || ex is InvalidOperationException) { Dziennik.Blad(ex, "podgląd filmu"); Nie(); }
        }
        internal static Func<MediaPlayer, (double, double)> WymiaryFilmu = m => m.HasVideo ? (m.NaturalVideoWidth, m.NaturalVideoHeight) : (0, 0);
        static Transform Obrot(int kat) => kat == 0 ? Transform.Identity : new RotateTransform(kat, 0.5, 0.5);

        // 0, 90, 180 albo 270 stopni w prawo; telefon zapisuje film bokiem i dopisuje w pliku MP4 (moov/trak/tkhd), jak go obrócić
        internal static int ObrotFilmu(string plik)
        {
            using (var f = new FileStream(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { int Szukaj(long od, long doKonca, int gl)
                {
                    var b = new byte[16]; for (int i = 0; i < 2000 && od + 8 <= doKonca; i++)
                    {
                        f.Position = od; if (f.Read(b, 0, 16) < 8) return -1; long dl = L(b, 0), nag = 8; if (dl == 1) { dl = L(b, 8) << 32 | L(b, 12); nag = 16; } else if (dl == 0) dl = doKonca - od; if (dl < nag || od + dl > doKonca) return -1; var n = System.Text.Encoding.ASCII.GetString(b, 4, 4);
                        if (n == "moov" || n == "trak") { int k = Szukaj(od + nag, od + dl, gl + 1); if (k >= 0) return k; }
                        else if (n == "tkhd" && gl == 2) { var t = new byte[96]; f.Position = od + nag; int ile = f.Read(t, 0, (int)Math.Min(96, dl - nag)), m = t[0] == 1 ? 52 : 40; if (ile < m + 44 || L(t, m + 36) == 0) return -1; int a = (int)L(t, m), c = (int)L(t, m + 4); return a == 0 && c > 0 ? 90 : a < 0 && c == 0 ? 180 : a == 0 && c < 0 ? 270 : 0; }
                        od += dl;
                    }
                    return -1;
                }
                return Math.Max(0, Szukaj(0, f.Length, 0)); }
        }
        static long L(byte[] b, int i) => (long)b[i] << 24 | (uint)b[i + 1] << 16 | (uint)b[i + 2] << 8 | b[i + 3];
    }
}
