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

        // film i dźwięk mają ten sam pasek i te same przyciski. odRazu - gra od otwarcia; wznow - od miejsca zapisanego w historii (film zawsze); sam - włączony po poprzednim z biblioteki
        void Gracz(Rzecz r, Kolejnosc q, bool film1, bool odRazu, bool wznow, bool sam, double d, Grid g, StackPanel nadPrzyciskami, Func<string, string, Action, bool, Button> P, Action<string> Slowo, int nr)
        {
            string plik = r.Otworz; MediaPlayer m = null; bool leci = false, suwa = false, otwarty = false, koniec = false; int grane = 0, tyk = 0; var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; double szer = d * 0.49;
            var ekran = new Border { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed }; g.Children.Insert(0, ekran);
            var tor = new Border { Width = szer, Height = 8, CornerRadius = new CornerRadius(4), Background = Kolo.Tor }; var ile = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; var galka = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-9, 0, 0, 0), IsHitTestVisible = false }; var czas = Kolo.T("0:00", 14, FontWeights.Normal, Kolo.Szary); czas.Margin = new Thickness(0, 2, 0, 8);
            var pas = new Grid { Width = szer, Height = 26, Background = Brushes.Transparent, Cursor = Cursors.Hand }; pas.Children.Add(tor); pas.Children.Add(ile); pas.Children.Add(galka); System.Windows.Automation.AutomationProperties.SetName(pas, Tr(film1 ? "Czas filmu" : "Czas nagrania")); var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed }; sp.Children.Add(pas); sp.Children.Add(czas); nadPrzyciskami.Children.Add(sp);
            TimeSpan Calosc() => m != null && m.NaturalDuration.HasTimeSpan ? m.NaturalDuration.TimeSpan : TimeSpan.Zero;
            void Pokaz(TimeSpan t) { var c = Calosc(); double x = c.Ticks > 0 ? szer * Math.Max(0, Math.Min(1, t.Ticks / (double)c.Ticks)) : 0; ile.Width = x; galka.Margin = new Thickness(x - 9, 0, 0, 0); var s = Zegarowo(t.TotalSeconds) + " / " + Zegarowo(c.TotalSeconds); if (czas.Text != s) czas.Text = s; }
            // miejsce w historii: dopiero po trzech sekundach grania, żeby sam rzut oka nic nie zapisał
            void Zanotuj(bool teraz) { if (m == null || !otwarty || grane < 15 && !koniec) return; double c = Calosc().TotalSeconds; Ogladane.Zanotuj(plik, koniec ? c : Math.Min(c, m.Position.TotalSeconds), c, teraz); }
            Button guzik = null; Kolo kula = null; double b = d * 0.34; void Znak() { kula?.Sama(PanelWindows.Obraz(leci ? "M8,6 V18 M16,6 V18" : "M8,5 L19,12 L8,19 Z", leci ? Pom : Ziel), Tr(leci ? "Zatrzymaj" : "Posłuchaj"), b * 0.5); }
            void Stan(bool tak) { if (tak && m == null) { Otworz1(); if (m == null) return; } leci = tak; if (tak) { koniec = false; Podklad.Zatrzymany(true); m.Play(); } else m.Pause(); var n = Tr(tak ? "Zatrzymaj" : film1 ? "Odtwarzaj" : "Posłuchaj"); if (guzik.Content is StackPanel gz) { ((Image)gz.Children[0]).Source = PanelWindows.Obraz(tak ? "M8,6 V18 M16,6 V18" : ZnakGraj, 0xFF5FE3C0); ((TextBlock)gz.Children[1]).Text = n; } System.Windows.Automation.AutomationProperties.SetName(guzik, n); Znak(); }
            guzik = P(odRazu ? "M8,6 V18 M16,6 V18" : ZnakGraj, Tr(odRazu ? "Zatrzymaj" : film1 ? "Odtwarzaj" : "Posłuchaj"), () => { if (otwarty || m == null) Stan(!leci); }, odRazu); ekran.MouseLeftButtonUp += (s, e) => { e.Handled = true; Stan(!leci); };
            if (!film1) { kula = new Kolo(b, Kolo.TloMenu, Kolo.Mieta) { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, d * 0.43 - b / 2, 0, 0) }; leci = odRazu; Znak(); leci = false; g.Children.Insert(0, kula); kula.Click += (s, e) => { if (otwarty || m == null) Stan(!leci); }; }
            void Skocz(MouseEventArgs e) { koniec = false; var t = TimeSpan.FromTicks((long)(Calosc().Ticks * Math.Max(0, Math.Min(1, e.GetPosition(pas).X / szer)))); m.Position = t; Pokaz(t); }
            pas.MouseLeftButtonDown += (s, e) => { e.Handled = true; suwa = pas.CaptureMouse(); Skocz(e); }; pas.MouseMove += (s, e) => { if (suwa) Skocz(e); }; pas.MouseLeftButtonUp += (s, e) => { e.Handled = true; pas.ReleaseMouseCapture(); }; pas.LostMouseCapture += (s, e) => suwa = false;
            z.Tick += Dziennik.Pewnie(() => { if (nr != ktoryPodglad) { z.Stop(); return; } if (!suwa) Pokaz(m.Position); if (leci) { grane++; if (++tyk % 25 == 0) Zanotuj(false); } });
            void Nastepny1() { int n = q.Nastepny(); if (q.Nazwa == null || n < 0) return; q.Nr = n; Podejrzyj(q, false, true, true); }
            void Nie()
            {
                if (nr != ktoryPodglad || otwarty) return; if (sam && q.Nazwa != null && q.Zle++ < q.L.Count && q.Nastepny() >= 0) { Powiedz(Tr("Tego nie umiem odtworzyć, włączam następny: ") + r.Nazwa); Nastepny1(); return; }
                guzik.Visibility = Visibility.Collapsed; if (kula != null) kula.Visibility = Visibility.Collapsed; Slowo(Tr(film1 ? "Windows nie umie pokazać tego filmu. Otwórz go w programie" : "Windows nie umie odtworzyć tego nagrania. Otwórz je w programie"));
            }
            void Otworz1()
            {
                m = gra = new MediaPlayer { Volume = 0.99, ScrubbingEnabled = true }; zanotujGre = () => Zanotuj(true); Podklad.Zatrzymany(true);
                m.MediaFailed += (s, e) => { Dziennik.Uwaga("podgląd: " + e.ErrorException?.Message); Nie(); };
                m.MediaEnded += (s, e) => { if (nr != ktoryPodglad || koniec) return; koniec = true; Zanotuj(true); if (q.Nazwa != null && q.Nastepny() >= 0) { grane = 0; Nastepny1(); return; } grane = 0; Stan(false); m.Position = TimeSpan.Zero; Pokaz(TimeSpan.Zero); };
                m.MediaOpened += (s, e) =>
                {
                    if (nr != ktoryPodglad || otwarty) return; var (w0, h0) = film1 ? WymiaryFilmu(m) : (0, 0); if (film1 && (w0 < 2 || h0 < 2)) { Nie(); return; } otwarty = true; q.Zle = 0; double dl = Calosc().TotalSeconds; Nagrania.Dlugosc(plik, dl);
                    // film ma się zmieścić w kuli razem z rogami, między tytułem a paskiem; nagrany telefonem bokiem jest obracany
                    void Uloz(int kat)
                    {
                        bool bok = kat % 180 != 0; double sw = bok ? h0 : w0, sh = bok ? w0 : h0, pr = sw / sh; sp.Visibility = Visibility.Visible; g.UpdateLayout(); double gora = d * 0.055 + Math.Max(14, d * 0.026) * 1.4 + (q.Nazwa != null ? 26 : 4), dol = nadPrzyciskami.TranslatePoint(new Point(0, 0), g).Y - 10; if (dol < gora + 60) dol = d * 0.66; double w1 = Math.Min(d * 0.82, (dol - gora) * pr), R = d * 0.48, y; for (; ; w1 *= 0.98) { y = gora + (dol - gora - w1 / pr) / 2; double ro = Math.Max(Math.Abs(y - d / 2), Math.Abs(y + w1 / pr - d / 2)); if (ro * ro + w1 * w1 / 4 < R * R || w1 < 80) break; }
                        ekran.Width = w1; ekran.Height = w1 / pr; ekran.Margin = new Thickness(0, y, 0, 0); ekran.CornerRadius = new CornerRadius(Math.Min(22, Math.Min(w1, w1 / pr) / 6)); ekran.Background = new DrawingBrush(new VideoDrawing { Player = m, Rect = new Rect(0, 0, w0, h0) }) { Stretch = Stretch.Fill, RelativeTransform = Obrot(kat) };
                    }
                    if (film1) { Uloz(0); ekran.Visibility = Visibility.Visible; ThreadPool.QueueUserWorkItem(_ => { int kat = 0; try { kat = ObrotFilmu(plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } if (kat != 0) Dispatcher.BeginInvoke(new Action(() => { if (nr == ktoryPodglad) Uloz(kat); })); }); }
                    sp.Visibility = Visibility.Visible; var od = TimeSpan.Zero; if ((film1 || wznow) && Ogladane.Znajdz(plik) is Slad sl && sl.Poz > 3 && dl > 0 && sl.Poz < dl - Math.Max(3, dl * 0.03)) { od = TimeSpan.FromSeconds(sl.Poz); m.Position = od; Powiedz(Tr("Dalej od ") + Zegarowo(sl.Poz)); } Pokaz(od); z.Start();
                };
                try { m.Open(new Uri(plik)); } catch (Exception ex) when (ex is UriFormatException || ex is InvalidOperationException) { Dziennik.Blad(ex, "podgląd"); Nie(); }
            }
            if (odRazu) Stan(true);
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
