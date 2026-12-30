using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🗂 zarządca plików: dwie kule obok siebie, „Skąd” i „Dokąd”, a między nimi Kopiuj, Przenieś i Zamień (makieta przyjęta przez właściciela 2026-12-25: „proste, czytelne, intuicyjne, przede wszystkim szybkie i działające”).
    // Wszystko da się zrobić pojedynczym kliknięciem: w ikonę = zaznacz, w nazwę folderu = wejdź. Klawisze z Total Commandera działają dodatkowo
    sealed partial class Okno
    {
        internal sealed class Wpis { internal string Nazwa, Sciezka; internal bool Folder, Ukryty; internal long Dl; internal DateTime Kiedy; internal ImageSource Rys; }
        // Folder = null: „Miejsca”, czyli dyski i najważniejsze foldery
        internal sealed class Bok { internal int DyskOd; internal string DyskByl; internal string Folder, Filtr = "", Blad; internal List<Wpis> Wszystkie, L = new List<Wpis>(); internal readonly HashSet<string> Zazn = new HashSet<string>(StringComparer.OrdinalIgnoreCase); internal readonly Stack<string> Byly = new Stack<string>(); internal int Kursor = -1, Nr; internal double Y; internal ListaPlikow Lista; internal TextBlock Dol; internal long Wolne = -1; }
        Bok zL, zP, zTu; List<(string l, long wolne, bool siec)> zDyski = new List<(string, long, bool)>(); bool zSzuka; PierscienPostepu zPier; TextBlock zProc, zIle, zTempo, zPodpis;
        Bok Druga(Bok s) => s == zL ? zP : zL;
        // skąd kopiujemy: tam, gdzie coś zaznaczono; bez zaznaczenia - gdzie ostatnio kliknięto
        Bok Zrodlo => zL.Zazn.Count > 0 ? zL : zP.Zazn.Count > 0 ? zP : zTu;

        internal void OtworzZarzadce(string folder = null, string zaznacz = null)
        {
            if (zL == null) { zL = new Bok { Folder = U.ObokL ?? cz.Pulpity[0] }; zP = new Bok { Folder = U.ObokP }; zTu = zL; }
            if (folder != null) { if (string.Equals(zP.Folder, folder, StringComparison.OrdinalIgnoreCase) && !string.Equals(zL.Folder, folder, StringComparison.OrdinalIgnoreCase)) zP.Folder = zL.Folder; zL.Folder = Kopiowanie.Czysta(folder); zL.Zazn.Clear(); zP.Zazn.Clear(); zTu = zL; }
            if (zaznacz != null) { zL.Zazn.Add(wraca1 = Kopiowanie.Czysta(zaznacz)); zL.Kursor = -1; }   // lista sama dojeżdża do pokazywanej rzeczy
            zL.Wszystkie = zP.Wszystkie = null; zL.Y = zP.Y = 0; CzytajDyski(); Czytaj(zL); Czytaj(zP); if (w.T == Typ.Zarzadca) Rysuj(null, false); else Wejdz(new Widok { T = Typ.Zarzadca, Tytul = Tr("Pliki obok siebie") }, null);
        }
        void CzytajDyski() => ThreadPool.QueueUserWorkItem(_ =>
        {
            var l = new List<(string, long, bool)>(); foreach (var d in DriveInfo.GetDrives()) { long f = -1; try { if (d.IsReady) f = d.AvailableFreeSpace; else if (d.DriveType != DriveType.Network) continue; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } l.Add((d.Name.Substring(0, 2), f, d.DriveType == DriveType.Network)); }
            Dispatcher.BeginInvoke(new Action(() => { if (l.SequenceEqual(zDyski)) return; zDyski = l; if (w.T == Typ.Zarzadca) Rysuj(null, false); }));
        });
        readonly Dictionary<string, List<Wpis>> zPamiec = new Dictionary<string, List<Wpis>>(StringComparer.OrdinalIgnoreCase);
        // w tle; zaznaczenie i miejsce na liście zostają, gdy to ten sam folder
        void Czytaj(Bok s)
        {
            int nr = ++s.Nr; string f = s.Folder, kl = (f ?? "") + (Czytnik.Ukryte ? "|u" : ""); if (s.Wszystkie == null && zPamiec.TryGetValue(kl, out var zp)) { s.Wszystkie = zp; Uloz(s); }   // folder już widziany stoi od razu, świeży odczyt go poprawi
            var t = new Thread(() =>
            {
                List<Wpis> l = null; string b = null; long wolne = -1; try { l = f == null ? Miejsca() : Zawartosc(f); if (f != null) wolne = Kopiowanie.Wolne(f); }
                catch (UnauthorizedAccessException) { b = Tr("Brak dostępu do tego folderu"); } catch (DirectoryNotFoundException) { b = Tr("Tego folderu już nie ma"); } catch (IOException) { b = Tr("Dysk niedostępny"); } catch (Exception ex) { Dziennik.Blad(ex, "zarządca"); b = Tr("Nie udało się otworzyć tego folderu"); }
                Dispatcher.BeginInvoke(new Action(() => { if (l != null) { if (zPamiec.Count > 120) zPamiec.Clear(); zPamiec[kl] = l; } else zPamiec.Remove(kl); if (nr != s.Nr) return; s.Wszystkie = l ?? new List<Wpis>(); s.Blad = b; s.Wolne = wolne; var sa = new HashSet<string>(s.Wszystkie.Select(x => x.Sciezka), StringComparer.OrdinalIgnoreCase); s.Zazn.RemoveWhere(x => !sa.Contains(x)); Uloz(s); }));
            }) { IsBackground = true, Name = "Velivo-zarzadca" }; t.Start();
        }
        static List<Wpis> Zawartosc(string f)
        {
            var l = new List<Wpis>(); foreach (var i in new DirectoryInfo(f).EnumerateFileSystemInfos()) { FileAttributes a; try { a = i.Attributes; } catch (IOException) { continue; } bool uk = (a & (FileAttributes.Hidden | FileAttributes.System)) != 0; if (uk && !Czytnik.Ukryte) continue; bool fo = (a & FileAttributes.Directory) != 0; l.Add(new Wpis { Nazwa = i.Name, Sciezka = i.FullName, Folder = fo, Ukryty = uk, Dl = fo ? -1 : ((FileInfo)i).Length, Kiedy = i.LastWriteTime }); }
            return l;
        }
        List<Wpis> Miejsca()
        {
            var l = new List<Wpis>(); void M(string n, string p) { if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) l.Add(new Wpis { Nazwa = n, Sciezka = Kopiowanie.Czysta(p), Folder = true, Dl = -1 }); } string S(Environment.SpecialFolder x) => Environment.GetFolderPath(x);
            M(Tr("Pulpit"), S(Environment.SpecialFolder.DesktopDirectory)); M(Tr("Pobrane"), System.IO.Path.Combine(S(Environment.SpecialFolder.UserProfile), "Downloads")); M(Tr("Dokumenty"), S(Environment.SpecialFolder.MyDocuments)); M(Tr("Zdjęcia"), S(Environment.SpecialFolder.MyPictures)); M(Tr("Muzyka"), S(Environment.SpecialFolder.MyMusic)); M(Tr("Filmy"), S(Environment.SpecialFolder.MyVideos));
            foreach (var r in Czytnik.Dyski()) l.Add(new Wpis { Nazwa = r.Nazwa.Split('\n')[0], Sciezka = r.Otworz, Folder = true, Dl = -1, Rys = Kolo.Rysunek("dyski") }); return l;
        }
        void Uloz(Bok s)
        {
            if (s.Wszystkie == null) return; var gdzie = s.Kursor >= 0 && s.Kursor < s.L.Count ? s.L[s.Kursor].Sciezka : null; var q = s.Wszystkie.Where(x => s.Filtr == "" || x.Nazwa.IndexOf(s.Filtr, StringComparison.CurrentCultureIgnoreCase) >= 0);
            if (s.Folder == null) s.L = q.ToList(); else { var o = q.OrderBy(x => x.Folder ? 0 : 1); switch (Uklada(s)) { case 1: o = o.ThenByDescending(x => x.Kiedy); break; case 2: o = o.ThenByDescending(x => x.Dl); break; case 3: o = o.ThenBy(x => x.Folder ? "" : System.IO.Path.GetExtension(x.Nazwa), StringComparer.OrdinalIgnoreCase); break; case 4: o = o.ThenBy(x => x.Kiedy); break; case 5: o = o.ThenBy(x => x.Dl); break; } s.L = o.ThenBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList(); }
            s.Kursor = gdzie == null ? -1 : s.L.FindIndex(x => x.Sciezka == gdzie); s.Lista?.Popraw(); Podpisy();
        }
        // układ listy: osobny dla każdej kuli i zapamiętany (właściciel 2026-12-27)
        int Uklada(Bok s) => s == zL ? U.ObokSort : U.ObokSortP ?? U.ObokSort;
        void WybierzUklad(Bok s, Point p)
        {
            var l = new[] { ("Nazwa A–Z", 0, "l-nazwa"), ("Rodzaj", 3, "l-rodzaj"), ("Najnowsze", 1, "l-nowe"), ("Najstarsze", 4, "l-stare"), ("Największe", 2, "l-duze"), ("Najmniejsze", 5, "l-male") }; int teraz = Uklada(s);
            WybierzTu(p, Tr("Układ"), Array.FindIndex(l, x => x.Item2 == teraz), l.Select(x => (Tr(x.Item1), (Action)(() => { if (U.ObokSortP == null) U.ObokSortP = U.ObokSort; if (s == zL) U.ObokSort = x.Item2; else U.ObokSortP = x.Item2; Zapisz(); s.Y = 0; Uloz(s); Dzwiek.Graj("odlozenie"); }))).ToList(), l.Select(x => x.Item3).ToArray());
        }
        ImageSource RysPliku(Wpis x) => x.Rys ?? (x.Rys = Kolo.Rysunek(x.Folder ? "folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(x.Nazwa, null) : RysTypu(x.Nazwa)));
        static string RysTypu(string n)
        {
            switch (System.IO.Path.GetExtension(n).ToLowerInvariant())
            {
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp": case ".tif": case ".tiff": case ".webp": case ".heic": case ".svg": case ".psd": return "grafika"; case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv": case ".webm": case ".m4v": case ".ts": return "kino";
                case ".mp3": case ".wav": case ".flac": case ".m4a": case ".ogg": case ".opus": case ".aac": case ".wma": case ".mid": return "muzyka"; case ".zip": case ".rar": case ".7z": case ".tar": case ".gz": return "o-paczka"; case ".exe": case ".msi": case ".lnk": case ".bat": case ".apk": return "programy"; default: return "praca";
            }
        }

        // ---------- rysunek ----------
        void RysujZarzadce(double W, double H)
        {
            bool most = W >= 1100 && H >= 520; double km = Math.Max(0.72, Math.Min(1.1, Math.Min(W / 1920, H / 950))); const double gora = 64; double dol = most ? 112 * km : 62; double R = Math.Min((H - gora - dol) / 2 - 3, (W / 2 - 14) / 2 / 1.235); bool jedna = R < 178; if (jedna && most) { most = false; dol = 62; } if (most) R *= 0.965; if (jedna) R = Math.Min((H - gora - dol) / 2 - 3, (W - 16) / 2 / 1.36); R = Math.Max(110, R); double k = Math.Max(0.62, Math.Min(1.15, R / 374)), cy = gora + (H - gora - dol) / 2; zPier = null; zProc = zIle = zTempo = null; zL.Lista = zP.Lista = null; zL.Dol = zP.Dol = null;
            void Na(FrameworkElement e, double x, double y) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(e, x - e.DesiredSize.Width / 2); Canvas.SetTop(e, y - e.DesiredSize.Height / 2); pole.Children.Add(e); }
            if (most) { mostek = new Mostek(W, H) { GoraY = Math.Max(67, 78 * km), DolY = H - dol + 2 }; pole.Children.Add(mostek); }
            var ty = Kolo.T(Tr("Pliki obok siebie"), Math.Max(19, Math.Min(28, 28 * k))); Na(ty, W / 2, 20); zPodpis = Kolo.T("", Math.Max(13, 16 * k), FontWeights.Normal, Kolo.Szary); Na(Wiersz(zPodpis, W - (W < 1000 ? 20 : 480)), W / 2, 49);
            Button G(string t, Action a) { var b = Przycisk(t, 15, a, false); b.Height = 42; return b; } var wr = G("", Wstecz); { var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(new Image { Source = PanelWindows.Obraz("M20,12 H5 M11,6 L5,12 L11,18", 0xFFF4F2FF), Width = 17, Height = 17, Margin = new Thickness(0, 2, 8, 0) }); p.Children.Add(Kolo.T(Tr("Wróć"), 15)); wr.Content = p; System.Windows.Automation.AutomationProperties.SetName(wr, Tr("Wróć")); } poczatek = wr; wr.Measure(new Size(999, 999)); Na(wr, 14 + wr.DesiredSize.Width / 2, 27); if (W >= 700) { var je = G(Tr(W < 1000 ? "Jeden folder" : "Jeden folder na cały ekran"), () => { var s = Zrodlo; if (s.Folder == null) OtworzDyski(Tr("Dyski"), null); else Wejdz(new Widok { T = Typ.Folder, Tytul = NazwaFolderu(s.Folder), Sciezka = s.Folder }, null); }); je.Measure(new Size(999, 999)); Na(je, W - 14 - je.DesiredSize.Width / 2, 27); }

            double sr = jedna ? W - 8 - 62 * k : W / 2; Point cL = new Point(jedna ? W / 2 - 8 : W / 2 - 74 * k - R, cy), cP = new Point(W / 2 + 74 * k + R, cy); var z = Zrodlo; if (jedna) { cL.X = 104 * k + R; RysujStrone(zTu, cL, R, k, true, z == zTu, W); } else { RysujStrone(zL, cL, R, k, true, z == zL, W); RysujStrone(zP, cP, R, k, false, z == zP, W); }

            bool wPrawo = z == zL; if (trwa != null)
            {
                double d = 176 * k; var kl = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), Background = Kolo.Kula(), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(3) }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; zProc = Kolo.T("", d * 0.25); zIle = Kolo.T("", Math.Max(11.5, d * 0.095), FontWeights.Normal); zTempo = Kolo.T("", Math.Max(11, d * 0.085), FontWeights.Normal, Kolo.Szary); sp.Children.Add(zProc); sp.Children.Add(zIle); sp.Children.Add(zTempo); kl.Child = sp; var cel = jedna ? null : string.Equals(zP.Folder, trwa.Dokad, StringComparison.OrdinalIgnoreCase) ? zP : string.Equals(zL.Folder, trwa.Dokad, StringComparison.OrdinalIgnoreCase) ? zL : null;
                // kula z procentem stoi tak wysoko, żeby zmieściła się między dużymi kulami razem z pierścieniem postępu (właściciel 2026-12-26: „podnieś trochę wyżej, bo nachodzi”)
                double od = R + d / 2 + 6 * k + Math.Max(cel == null ? 14.5 * k : 0, 6 + 5.5 * k), wys = jedna ? 60 * k : Math.Sqrt(Math.Max(0, od * od - (sr - cL.X) * (sr - cL.X))); Na(kl, sr, cy - wys);
                var st = new Kolo(112 * k, Kolo.TloProgram, Kolo.Linia).Tresc(PanelWindows.Obraz("M6,6 H18 V18 H6 Z", 0xFFFF8F6B), Tr("Zatrzymaj kopiowanie"), 38 * k, Math.Max(12, 15 * k), 100 * k); st.Click += (s, e) => ZatrzymajKopie(); st.Postaw(pole, new Point(sr, jedna ? cy + 120 * k : cy - wys + d / 2 + 78 * k));
                zPier = new PierscienPostepu(cel == null ? d / 2 + 9 * k : R + 6, 11 * k); Na(zPier, cel == null ? sr : cel == zL ? cL.X : cP.X, cel == null ? cy - wys : cy);
            }
            else
            {
                string s = wPrawo ? "M4,12 H20 M13,5 L20,12 L13,19" : "M20,12 H4 M11,5 L4,12 L11,19"; Kolo B(double d, string t, ImageSource o, Brush tlo, double y, Action a) { var b = new Kolo(d, tlo, tlo == Kolo.Mieta ? Kolo.Mieta : Kolo.Linia).Tresc(o, t, d * 0.34, Math.Max(12, d * 0.145), d * 0.86); b.Click += (q, e) => a(); b.Postaw(pole, new Point(sr, y)); return b; }
                var ko = B(136 * k, Tr("Kopiuj"), PanelWindows.Obraz(s, 0xFF0D1B22), Kolo.Mieta, cy - 110 * k, () => KopiujObok(false)); ((ko.Content as StackPanel)?.Children.OfType<TextBlock>().FirstOrDefault() ?? new TextBlock()).Foreground = Kolo.Ciemny; ko.ToolTip = Listwa.Dymek(Tr("Kopiuj") + " (F5)"); B(122 * k, Tr("Przenieś"), PanelWindows.Obraz(s, 0xFFFFD36B), Kolo.TloProgram, cy + 50 * k, () => KopiujObok(true)).ToolTip = Listwa.Dymek(Tr("Przenieś") + " (F6)");
                if (jedna) B(96 * k, Tr("Drugi folder"), PanelWindows.Obraz("M4,8 H18 M14,4 L18,8 L14,12 M20,16 H6 M10,12 L6,16 L10,20", 0xFFB5A6FF), Kolo.TloProgram, cy + 182 * k, () => { zTu = Druga(zTu); Rysuj(null, false); }); else B(88 * k, Tr("Zamień"), PanelWindows.Obraz("M4,8 H18 M14,4 L18,8 L14,12 M20,16 H6 M10,12 L6,16 L10,20", 0xFFB5A6FF), Kolo.TloProgram, cy + 184 * k, () => { var x = zL; zL = zP; zP = x; Zapamietaj(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); }).ToolTip = Listwa.Dymek(Tr("Zamień foldery miejscami"));
            }

            var rz = new StackPanel { Orientation = Orientation.Horizontal }; void D(string t, string znak, Action a, string klaw = null)
            {
                var b = Przycisk("", 15, a, false); b.Height = 44; b.Margin = new Thickness(5, 0, 5, 0); b.Padding = new Thickness(W < 1500 ? 12 : 16, 0, W < 1500 ? 12 : 16, 1); var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(new Image { Source = PanelWindows.Obraz(znak, 0xFF5FE3C0), Width = 20, Height = 20 }); if (W >= 1480) { var n = Kolo.T(t, 15); n.Margin = new Thickness(8, 0, 0, 0); n.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(n); } b.Content = p; b.ToolTip = Listwa.Dymek(t + (klaw == null ? "" : " (" + klaw + ")")); System.Windows.Automation.AutomationProperties.SetName(b, t); rz.Children.Add(b);
            }
            D(Tr("Nowy folder"), "M3,6 H9 L11,8 H21 V19 H3 Z M12,11 V16 M9.5,13.5 H14.5", NowyObok, "F7"); D(Tr("Zmień nazwę"), "M4,20 L5,15 L16,4 L20,8 L9,19 Z", NazwaObok, "F2"); D(Tr("Do kosza"), "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,20 H17 L18,7", KoszObok, "Delete"); D(Tr("Spakuj"), "M4,10 V20 H20 V10 M3,6 H21 V10 H3 Z M12,2 V15 M9,12.5 L12,15.5 L15,12.5", () => { var l = Wybrane(); if (l != null) Spakuj(l); }); D(Tr("Rozpakuj"), "M4,10 V20 H20 V10 M3,6 H21 V10 H3 Z M12,17 V3 M9,6 L12,3 L15,6", RozpakujObok); D(Tr("Zaznacz wszystko"), "M4,13 L9,18 L20,6", ZaznaczWszystko, "Ctrl+A"); D(Tr("Szukaj tutaj"), "M10,4 A6,6 0 1 1 9.99,4 M15,15 L20,20", SzukajObok, "Ctrl+F"); D(Tr(U.UkrytePliki ? "Schowaj ukryte" : "Pokaż ukryte"), U.UkrytePliki ? "M3,12 C7,5 17,5 21,12 C17,19 7,19 3,12 M4,21 L20,3" : "M3,12 C7,5 17,5 21,12 C17,19 7,19 3,12 M12,9 A3,3 0 1 1 11.99,9", PrzelaczUkryte, "Ctrl+H"); D(Tr("Informacje"), "M12,3 A9,9 0 1 1 11.99,3 M12,11 V17 M12,7 V7.5", () => InformacjeObok()); if (most) { double wolne = Przyrzady(W, H, km); rz.Measure(new Size(9999, 9999)); double sk = Math.Min(1, wolne / rz.DesiredSize.Width); if (sk < 0.8) { foreach (Button b in rz.Children) { var p = (StackPanel)b.Content; if (p.Children.Count > 1) p.Children.RemoveAt(1); b.Padding = new Thickness(12, 0, 12, 1); } rz.Measure(new Size(9999, 9999)); sk = Math.Min(1, wolne / rz.DesiredSize.Width); } if (sk < 1) rz.LayoutTransform = new ScaleTransform(sk, sk); Na(rz, W / 2, H - dol / 2 + 3); double hs = 58 * k; mostek.Strumien = new Rect(cL.X + R + 6, cy + 90 * k, cP.X - cL.X - 2 * R - 12, hs); pole.Children.Add(mostek.Swiatla()); KrokMostka(0, 0); } else Na(rz, W / 2, H - 30); Podpisy(); PokazPostep(); if (nakladka.Visibility != Visibility.Visible && !zSzuka && !szukaj.IsKeyboardFocused && IsActive) zTu.Lista?.Focus();
        }
        static readonly Brush Siec = Kolo.B(0xFF5AB8FF);
        void RysujStrone(Bok s, Point c, double R, double k, bool lewa, bool zrodlo, double W)
        {
            void Na(FrameworkElement e, double x, double y) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(e, x - e.DesiredSize.Width / 2); Canvas.SetTop(e, y - e.DesiredSize.Height / 2); pole.Children.Add(e); } void El(double r, Brush f, Brush o, double g, double dy = 0) { var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = f, Stroke = o, StrokeThickness = g, IsHitTestVisible = false }; Canvas.SetLeft(e, c.X - r); Canvas.SetTop(e, c.Y - r + dy); pole.Children.Add(e); }
            El(R * 1.14, Kolo.KulaCien, null, 0, R * 0.05); El(R, Kolo.Kula(), zrodlo ? Kolo.Mieta : Kolo.Linia, zrodlo ? 3 : 1.5); var li = s.Lista = new ListaPlikow(this, s, R, k); Canvas.SetLeft(li, c.X - R); Canvas.SetTop(li, c.Y - R); pole.Children.Add(li);
            var sk = Kolo.T(Tr(zrodlo ? "Skąd" : "Dokąd"), Math.Max(12, 16 * k), FontWeights.Normal, Kolo.Szary); Na(sk, c.X, c.Y - R * 0.905);
            // ścieżka: każdy kawałek jest przyciskiem
            var sc = new StackPanel { Orientation = Orientation.Horizontal }; double pt = Math.Max(15, 25 * k); void Cz(string t, string dokad, bool akt) { var x = Kolo.T(t, pt, akt ? FontWeights.Bold : FontWeights.SemiBold, akt ? Kolo.Napis : Kolo.Szary); if (!akt) { x.Cursor = Cursors.Hand; x.MouseEnter += (q, e) => x.Foreground = Kolo.Mieta; x.MouseLeave += (q, e) => x.Foreground = Kolo.Szary; x.MouseLeftButtonUp += (q, e) => { e.Handled = true; Idz(s, dokad); }; } sc.Children.Add(new Przewijany(x, R * (akt ? 0.72 : 0.4))); }
            if (s.Folder == null) Cz(Tr("Miejsca"), null, true); else
            {
                var cz1 = new List<(string n, string p)>(); for (var p = s.Folder; p != null;) { cz1.Insert(0, (NazwaFolderu(p), p)); var r = System.IO.Path.GetDirectoryName(p); p = string.IsNullOrEmpty(r) || r == p ? null : r; } if (cz1.Count > 3) { cz1.RemoveRange(1, cz1.Count - 3); cz1[1] = ("…", cz1[1].p); }
                for (int i = 0; i < cz1.Count; i++) { if (i > 0) { var st = Kolo.T(" › ", pt, FontWeights.Normal, Kolo.Szary); sc.Children.Add(st); } Cz(cz1[i].n, cz1[i].p, i == cz1.Count - 1); } sc.ToolTip = Listwa.Dymek(s.Folder);
            }
            Na(sc, c.X, c.Y - R * 0.785); if (sc.DesiredSize.Width > R * 1.12) { sc.LayoutTransform = new ScaleTransform(R * 1.12 / sc.DesiredSize.Width, R * 1.12 / sc.DesiredSize.Width); pole.Children.Remove(sc); Na(sc, c.X, c.Y - R * 0.785); }
            // w kole u góry, na środku: poprzedni folder i folder wyżej; na brzegu nachodziły na dyski, gdy było ich więcej (właściciel 2026-12-25)
            { double gd = Math.Max(30, 42 * k), bok = gd / 2 + 36 * k; void Gora(int str, string znak, string t, bool wolno, Action a) { var g = new Kolo(gd, Kolo.TloProgram, Kolo.Linia).Sama(PanelWindows.Obraz(znak, 0xFF5FE3C0), t, gd * 0.56); g.ToolTip = Listwa.Dymek(t); g.IsEnabled = wolno; g.Opacity = wolno ? 1 : 0.4; g.Click += (q, e) => a(); g.Postaw(pole, new Point(c.X + str * bok, c.Y - R * 0.905)); }
                Gora(-1, "M20,12 H5 M11,5 L4,12 L11,19", Tr("Poprzedni folder"), s.Byly.Count > 0, () => Poprzedni(s)); Gora(1, "M12,20 V5 M5,12 L12,5 L19,12", Tr("Folder wyżej"), s.Folder != null, () => Wyzej(s)); }
            if (zSzuka && s == zTu)
            {
                var (l, x) = PoleSzukania("Szukaj tutaj"); l.Width = R * 1.05; l.Height = Math.Max(34, 42 * k); l.CornerRadius = new CornerRadius(l.Height / 2); x.Text = s.Filtr; szukajTu = x; x.TextChanged += (q, e) => { s.Filtr = x.Text.Trim(); s.Y = 0; Uloz(s); }; x.PreviewKeyDown += (q, e) => { if (e.Key == Key.Enter || e.Key == Key.Down) { e.Handled = true; if (s.L.Count > 0) { s.Kursor = 0; s.Lista.InvalidateVisual(); } s.Lista.Focus(); } }; Na(l, c.X, c.Y + R * 0.7); x.Focus(); x.CaretIndex = x.Text.Length;
            }
            s.Dol = Kolo.T("", Math.Max(12, 16 * k), FontWeights.Normal, Kolo.Szary); if (!(zSzuka && s == zTu)) Na(Wiersz(s.Dol, R * 1.1), c.X, c.Y + R * 0.69);
            // szybkie przyciski u dołu koła (właściciel 2026-12-25): każdy dotyczy tej kuli, w której leży
            { double gd = Math.Max(30, 44 * k); void Dolny(int str, string znak, uint barwa, string t, string opis, bool wolno, Action a) { var g = new Kolo(gd, Kolo.TloProgram, Kolo.Linia).Sama(PanelWindows.Obraz(znak, barwa), t, gd * 0.56); g.ToolTip = Listwa.Dymek(opis); g.IsEnabled = wolno; g.Opacity = wolno ? 1 : 0.4; g.Click += (q, e) => a(); double x = c.X + (str - 2) * Math.Min(gd * 1.75, R * 0.27), y = c.Y + R * (str == 2 ? 0.835 : str == 1 || str == 3 ? 0.81 : 0.755); g.Postaw(pole, new Point(x, y)); if (R < 270) return; var n = Kolo.T(t, Math.Max(10.5, 12 * k)); n.Opacity = g.Opacity; n.IsHitTestVisible = false; Na(n, x, y + gd / 2 + 8 * k); }
                Dolny(0, "M12,4 L14.4,9.2 L20,9.9 L15.9,13.7 L17,19.3 L12,16.5 L7,19.3 L8.1,13.7 L4,9.9 L9.6,9.2 Z", 0xFFFFD36B, Tr("Ulubione"), Tr("Ulubione foldery"), true, () => UlubioneFoldery(s)); Dolny(1, "M8,5 H5 V20 H19 V5 H16 M9,3 H15 V7 H9 Z M12,10 V16 M9,13.5 L12,16.5 L15,13.5", 0xFF5FE3C0, Tr("Wklej"), Tr("Wklej to, co skopiowane, także w Windows"), s.Folder != null, () => Wklej(s.Folder)); Dolny(2, "M3,6 H9 L11,8 H21 V19 H3 Z M12,11 V16 M9.5,13.5 H14.5", 0xFFFFD36B, Tr("Nowy folder"), Tr("Zrób nowy folder w tej kuli"), s.Folder != null, () => NowyObok(s)); Dolny(3, "M19,12 A7,7 0 1 1 16.5,6.6 M17,3 V7 H13", 0xFF5FE3C0, Tr("Odśwież"), Tr("Odśwież"), true, () => { if (s.Folder == null) CzytajDyski(); Czytaj(s); Powiedz(Tr("Odświeżone")); });
                Dolny(4, "M7,4 V20 M4,17 L7,20 L10,17 M13,6 H21 M13,12 H19 M13,18 H17", 0xFF5FE3C0, Tr("Układ"), Tr("Jak ułożyć pliki w tej kuli"), s.Folder != null, () => WybierzUklad(s, pole.TranslatePoint(c, Ekran))); }
            // dyski jako księżyce na zewnętrznym brzegu; pierwszy - Miejsca; sieciowe mają niebieski brzeg i znak sieci (właściciel 2026-12-26)
            // miejsca na dyski są między górnym a dolnym pokładem; gdy dysków jest więcej, listę przewija kółko myszy albo strzałki na jej końcach, a „Miejsca” zostają na górze (właściciel 2026-12-27, makieta zatwierdzona)
            double dm = 84 * k, od = R + dm * 0.58 + 3, H = pole.ActualHeight, sd = 40 * k, krokD = 2 * Math.Asin((dm + 6) / 2 / od), krokS = 2 * Math.Asin((dm + sd + 6) / 4 / od); int strD = lewa ? -1 : 1; Point Gdzie(double a) => new Point(c.X + strD * od * Math.Cos(a), c.Y + od * Math.Sin(a));
            double Granica(bool dolna) { double g = 0; for (double a = 0; a < 1.3; a += 0.01) { var p = Gdzie(dolna ? a : -a); double kraw = mostek != null ? mostek.Krawedz(dolna, p.X / W).Y : dolna ? H - 62 : 64; if (dolna ? p.Y + dm / 2 + 8 > kraw : p.Y - dm / 2 - 8 < kraw) break; g = a; } return g; }
            double a0 = -Granica(false), a1 = Granica(true); int ileD = zDyski.Count; bool przewija = ileD + 1 > (int)((a1 - a0) / krokD) + 1; int widac = przewija ? Math.Max(1, Math.Min(ileD, (int)((a1 - a0 - 3 * krokS) / krokD) + 1)) : ileD, najD = ileD - widac;
            var tenD = s.Folder?.Length > 1 ? s.Folder.Substring(0, 2) : null; if (tenD + widac != s.DyskByl && ileD > 0) { s.DyskByl = tenD + widac; int nr = zDyski.FindIndex(x => x.l == tenD); if (nr >= 0) s.DyskOd = Math.Max(nr - widac + 1, Math.Min(nr, s.DyskOd)); } s.DyskOd = Math.Max(0, Math.Min(najD, s.DyskOd));   // dysk, na którym jesteśmy, sam wchodzi na widok
            var dy = new List<(string l, long f, bool siec)> { (null, 0, false) }; dy.AddRange(zDyski.Skip(s.DyskOd).Take(widac)); var katy = new List<double>(); if (!przewija) { double sr = Math.Max(a0 + krokD * ileD / 2, Math.Min(a1 - krokD * ileD / 2, 0)); for (int i = 0; i < dy.Count; i++) katy.Add(sr + (i - ileD / 2.0) * krokD); } else { katy.Add(a0); double od1 = a0 + 2 * krokS, co = widac < 2 ? 0 : (a1 - krokS - od1) / (widac - 1); for (int i = 0; i < widac; i++) katy.Add(od1 + i * co); }
            void Przewin(int o1) { int n = Math.Max(0, Math.Min(najD, s.DyskOd + o1)); if (n == s.DyskOd) return; s.DyskOd = n; Rysuj(null, false); } void Kolko(UIElement e) { if (przewija) e.MouseWheel += (x, z) => { z.Handled = true; Przewin(z.Delta > 0 ? -1 : 1); }; }
            mostek?.Szyna(c, od, dm * 1.22, 1.56, lewa); if (przewija)
            {
                var pasD = new StreamGeometry(); using (var x = pasD.Open()) { x.BeginFigure(Gdzie(a0), false, false); x.ArcTo(Gdzie(a1), new Size(od, od), 0, false, lewa ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, false); } pasD.Freeze(); var pas = new System.Windows.Shapes.Path { Data = pasD, Stroke = Brushes.Transparent, StrokeThickness = dm * 1.2 }; Kolko(pas); pole.Children.Add(pas);
                void Strzalka(double a, string znak, int o1, bool wolno) { var x = new Kolo(sd, Kolo.TloProgram, Kolo.Linia).Sama(PanelWindows.Obraz(znak, 0xFF5FE3C0), Tr(o1 < 0 ? "Poprzednie dyski" : "Następne dyski"), sd * 0.55); x.ToolTip = Listwa.Dymek(Tr(o1 < 0 ? "Poprzednie dyski" : "Następne dyski")); x.IsEnabled = wolno; x.Opacity = wolno ? 1 : 0.35; x.Click += (z, e) => Przewin(o1); Kolko(x); x.Postaw(pole, Gdzie(a)); }
                Strzalka(a0 + krokS, "M5,15 L12,8 L19,15", -1, s.DyskOd > 0); Strzalka(a1, "M5,9 L12,16 L19,9", 1, s.DyskOd < najD);
            }
            for (int i = 0; i < dy.Count; i++)
            {
                double a = katy[i]; var p = new Point(c.X + (lewa ? -1 : 1) * od * Math.Cos(a), c.Y + od * Math.Sin(a)); var d = dy[i]; bool tu = d.l == null ? s.Folder == null : s.Folder?.StartsWith(d.l, StringComparison.OrdinalIgnoreCase) == true; var x = new Kolo(dm, Kolo.TloMiejsce, tu ? Kolo.Mieta : d.siec ? Siec : Kolo.Linia, tu ? 3 : d.siec ? 2 : 1);
                if (d.l == null) x.Tresc(Kolo.Rysunek("o-gwiazda"), dm < 62 ? "" : Tr("Miejsca"), dm * (dm < 62 ? 0.55 : 0.42), Math.Max(10.5, dm * 0.15), dm * 0.86, 1); else { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; if (d.siec) sp.Children.Add(new Image { Source = PanelWindows.Obraz("M9,3 H15 V8 H9 Z M12,8 V13 M5,13 H19 M5,13 V16 M19,13 V16 M2,16 H8 V21 H2 Z M16,16 H22 V21 H16 Z", 0xFF5AB8FF), Width = dm * 0.27, Height = dm * 0.27, Margin = new Thickness(0, 0, 0, -dm * 0.02) }); sp.Children.Add(Kolo.T(d.l, dm * (d.siec ? 0.24 : 0.27))); var opis = d.f >= 0 ? KoszWindows.Rozmiar(d.f) : mostek == null ? null : Tr("nie działa"); if (opis != null) { var no = Kolo.T(opis, Math.Max(10, dm * 0.15), FontWeights.Normal, Kolo.Szary); no.TextWrapping = TextWrapping.NoWrap; if (dm < 64) no.Visibility = Visibility.Collapsed; sp.Children.Add(no); mostek?.Dyski.Add(new Mostek.Dysk { L = d.l, P = p, R = dm / 2, Lewa = lewa, Opis = no, Zwykly = opis }); } x.Content = sp; System.Windows.Automation.AutomationProperties.SetName(x, Tr(d.siec ? "Dysk sieciowy " : "Dysk ") + d.l); }
                x.ToolTip = d.l == null ? Listwa.Dymek(Tr("Pulpit, Pobrane, Dokumenty i dyski")) : DymekPliku.Daj(x, Tr(d.siec ? "Dysk sieciowy " : "Dysk ") + d.l, d.l + "\\", null); x.Click += (q, e) => Idz(s, d.l == null ? null : d.l + "\\"); Kolko(x); x.Postaw(pole, p);
            }
        }
        // jeden wiersz o zmiennej treści, zawsze na środku
        static FrameworkElement Wiersz(TextBlock t, double szer) { var g = new Grid { Width = szer, Height = t.FontSize * 1.5, IsHitTestVisible = false }; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Przewijany(t, szer)); return g; }
        static string NazwaFolderu(string p) { if (p.Length <= 3) return p.Substring(0, 2); var n = System.IO.Path.GetFileName(p); return n == "" ? p : n; }

        // ---------- podpisy ----------
        void Podpisy()
        {
            if (w.T != Typ.Zarzadca || zPodpis == null) return; var z = Zrodlo; foreach (var s in new[] { zL, zP }) if (s.Dol != null)
                { var za = s.Wszystkie?.Where(x => s.Zazn.Contains(x.Sciezka)).ToList(); long ra = za == null ? 0 : za.Where(x => !x.Folder).Sum(x => x.Dl); s.Dol.Text = za?.Count > 0 ? Tr("Zaznaczone: ") + za.Count + (ra > 0 ? " · " + (za.Any(x => x.Folder) ? Tr("pliki ") : Tr("razem ")) + KoszWindows.Rozmiar(ra) : "") : s.Folder == null ? Tr("Wybierz miejsce") : s.Wolne >= 0 ? Tr("Wolne miejsce: ") + KoszWindows.Rozmiar(s.Wolne) : ""; }
            zPodpis.Text = trwa != null ? Tr(trwa.Przenies ? "Przenoszę. Możesz w tym czasie robić coś innego" : "Kopiuję. Możesz w tym czasie robić coś innego") : z.Zazn.Count == 0 ? Tr("Jedno kliknięcie zaznacza, dwa otwierają. Kliknięcie w ikonę dokłada do zaznaczonych") : Druga(z).Folder == null ? Tr("Teraz wybierz miejsce w drugiej kuli") : Tr("Kopiuj albo Przenieś, a trafi tutaj: ") + NazwaFolderu(Druga(z).Folder);
        }
        // zaznaczenie po jednej stronie zdejmuje zaznaczenie z drugiej, więc zawsze wiadomo, co i dokąd
        internal void Zaznaczono(Bok s) { var bylo = zrodloRys; if (s.Zazn.Count > 0) Druga(s).Zazn.Clear(); zTu = s; zrodloRys = Zrodlo; if (bylo != zrodloRys) Rysuj(null, false); else { zL.Lista?.InvalidateVisual(); zP.Lista?.InvalidateVisual(); Podpisy(); } }
        Bok zrodloRys;
        internal void Tu(Bok s) { if (zTu == s) return; zTu = s; if (zSzuka) { zSzuka = false; s.Filtr = Druga(s).Filtr = ""; Uloz(zL); Uloz(zP); } zrodloRys = Zrodlo; Rysuj(null, false); }
        internal void Idz(Bok s, string folder, bool nowy = true)
        {
            if (folder != null) folder = Kopiowanie.Czysta(folder); if (nowy && folder != s.Folder) s.Byly.Push(s.Folder); Dzwiek.Graj("miejsce", 2); string skad = s.Folder; s.Folder = folder; s.Zazn.Clear(); s.Filtr = ""; if (zTu == s) zSzuka = false; s.Y = 0; s.Kursor = -1; s.Wszystkie = null; s.L = new List<Wpis>(); s.Blad = null; if (Druga(s).Zazn.Count == 0) zTu = s; zrodloRys = Zrodlo; Zapamietaj(); if (folder == null) CzytajDyski(); wraca1 = skad; Czytaj(s); Rysuj(null, false);
        }
        string wraca1;   // po wyjściu z folderu lista stoi na nim
        internal string Skad => wraca1;
        internal void Poprzedni(Bok s) { if (s.Byly.Count > 0) Idz(s, s.Byly.Pop(), false); }
        internal void Wyzej(Bok s) { if (s.Folder == null) return; var r = System.IO.Path.GetDirectoryName(s.Folder); Idz(s, string.IsNullOrEmpty(r) ? null : r); }
        void Zapamietaj() { U.ObokL = zL.Folder; U.ObokP = zP.Folder; Zapisz(); }
        internal void OtworzWpis(Bok s, Wpis x) { if (x.Folder) Idz(s, x.Sciezka); else { var m = Mouse.GetPosition(pole); if (U.Skok == Tunel.DoOkna) SkokDoOkna(x.Rys, m, x.Nazwa, false, null, System.IO.Path.GetExtension(x.Sciezka).ToLowerInvariant()); else Skok(false, x.Rys, m); Puszczaj(x.Sciezka, x.Nazwa, false); } }
        internal void ZobaczWpis(Bok s, Wpis x) { zTu = s; Zobacz(DoZobaczenia(x)); }
        internal void MenuWpisu(Bok s, Wpis x, Point p) { zTu = s; if (!s.Zazn.Contains(x.Sciezka)) { s.Zazn.Clear(); s.Zazn.Add(x.Sciezka); Zaznaczono(s); } var l = s.Zazn.ToList(); if (s.Folder == null) { Krag(p, x.Nazwa, new List<(string, Action)> { (Tr("Otwórz"), () => Idz(s, x.Sciezka)), (Tr("Informacje"), () => InformacjeObok()) }, x.Rys, null); return; } Krag(p, l.Count > 1 ? Tr("Rzeczy: ") + l.Count : x.Nazwa, MenuPlikow(l, x.Folder, p, () => OtworzWpis(s, x)), l.Count > 1 ? null : x.Rys, x.Folder ? null : x.Sciezka); }

        // ---------- przyciski ----------
        List<string> Wybrane() { var s = Zrodlo; if (s.Folder == null) { Powiedz(Tr("Najpierw wejdź do dysku albo folderu")); return null; } var l = s.Zazn.ToList(); if (l.Count == 0 && s.Kursor >= 0 && s.Kursor < s.L.Count) l.Add(s.L[s.Kursor].Sciezka); if (l.Count == 0) { Powiedz(Tr("Najpierw zaznacz: kliknij ikonę pliku albo folderu")); return null; } return l; }
        void KopiujObok(bool przenies) { var l = Wybrane(); if (l == null) return; var d = Druga(Zrodlo).Folder; if (d == null) { Powiedz(Tr("Teraz wybierz miejsce w drugiej kuli")); return; } KopiujDo(l, d, przenies); }
        void NowyObok() => NowyObok(zTu.Folder != null ? zTu : Druga(zTu));
        void NowyObok(Bok s) { if (s.Folder == null) { Powiedz(Tr("Najpierw wejdź do dysku albo folderu")); return; } var gdzie = s.Folder; Wpisz(Tr("Nowy folder tutaj: ") + NazwaFolderu(gdzie), Tr("Nowy folder"), n => ThreadPool.QueueUserWorkItem(_ => { string p = null, zle; try { zle = UtworzFolder(gdzie, n, out p); } catch (Exception ex) { Dziennik.Blad(ex, "nowy folder"); zle = Tr("Nie udało się: ") + ex.Message; } Dispatcher.BeginInvoke(new Action(() => { if (zle != null) { Powiedz(zle); return; } Dzwiek.Graj("odlozenie"); Zrobione(Tr("Nowy folder gotowy: ") + System.IO.Path.GetFileName(p)); PoPlikach(); })); }), 120); }
        void NazwaObok() { var l = Wybrane(); if (l == null) return; if (l.Count > 1) { Powiedz(Tr("Zaznacz jedną rzecz, żeby zmienić jej nazwę")); return; } ZmienNazwePliku(l[0]); }
        void RozpakujObok()
        {
            var l = Wybrane(); if (l == null) return; var a = l.Select(x => new Rzecz { Id = x.ToLowerInvariant(), Nazwa = System.IO.Path.GetFileName(x), Otworz = x, Folder = System.IO.Directory.Exists(x) }).Where(Archiwum.Jest).ToList(); if (a.Count == 0) { Powiedz(Tr("Zaznacz archiwum, na przykład ZIP, RAR albo 7z")); return; }
            if (a.Count == 1) RozpakujMenu(a[0]); else foreach (var r in a) Rozpakuj(r, System.IO.Path.GetDirectoryName(r.Otworz), null);
        }
        void KoszObok() { var l = Wybrane(); if (l != null) WyrzucPliki(l); }
        void InformacjeObok() { var s = Zrodlo; var l = s.Zazn.ToList(); if (l.Count == 0 && s.Kursor >= 0 && s.Kursor < s.L.Count) l.Add(s.L[s.Kursor].Sciezka); if (l.Count == 0 && s.Folder != null) l.Add(s.Folder); if (l.Count == 0) { Powiedz(Tr("Najpierw zaznacz: kliknij ikonę pliku albo folderu")); return; } Informacje(l); }
        void ZaznaczWszystko() { var s = zTu; if (s.Folder == null) { Powiedz(Tr("Najpierw wejdź do dysku albo folderu")); return; } bool calosc = s.L.Count > 0 && s.L.All(x => s.Zazn.Contains(x.Sciezka)); s.Zazn.Clear(); if (!calosc) foreach (var x in s.L) s.Zazn.Add(x.Sciezka); Zaznaczono(s); }
        // ulubione: folder dodaje i zdejmuje się stąd, stojąc w nim; ten sam spis dla obu kul
        void UlubioneFoldery(Bok s)
        {
            var l = new List<(string, Action)>(); var rys = new List<string>(); string f = s.Folder; bool jest = f != null && U.ObokUlubione.Contains(f, StringComparer.OrdinalIgnoreCase);
            if (f != null) { l.Add(jest ? (Tr("Zdejmij ten folder"), (Action)(() => { U.ObokUlubione.RemoveAll(x => x.Equals(f, StringComparison.OrdinalIgnoreCase)); Zapisz(); Powiedz(Tr("Zdjęte z ulubionych: ") + NazwaFolderu(f)); })) : (Tr("Dodaj ten folder"), () => { if (U.ObokUlubione.Count >= 15) { Powiedz(Tr("Ulubionych jest już 15. Najpierw zdejmij któryś")); return; } U.ObokUlubione.Add(f); Dzwiek.Graj("odlozenie"); Zapisz(); Zrobione(Tr("W ulubionych: ") + NazwaFolderu(f)); })); rys.Add(jest ? "o-gwiazda-" : "o-gwiazda+"); }
            foreach (var p in U.ObokUlubione) { l.Add((NazwaFolderu(p), () => Idz(s, p))); rys.Add(p.Length <= 3 ? "dyski" : "folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(NazwaFolderu(p), null)); }
            if (l.Count == 0) { Powiedz(Tr("Nie masz jeszcze ulubionych. Wejdź do folderu i kliknij tu jeszcze raz")); return; } Krag(Srodek(), Tr("Ulubione foldery"), l, true, rys.ToArray());
        }
        void PrzelaczUkryte() { U.UkrytePliki = Czytnik.Ukryte = !U.UkrytePliki; Zapisz(); Powiedz(Tr(U.UkrytePliki ? "Widać też ukryte pliki i foldery, są przygaszone" : "Ukryte pliki i foldery są schowane")); if (w.T == Typ.Zarzadca) { Czytaj(zL); Czytaj(zP); } else if (w.T == Typ.Folder) CzytajFolder(w); Rysuj(null, false); }
        void SzukajObok() { zSzuka = !zSzuka; if (!zSzuka) { zTu.Filtr = ""; Uloz(zTu); } Rysuj(null, false); }

        // ---------- klawisze, jak w Total Commanderze ----------
        bool KlawiszObok(Key k)
        {
            var s = zTu; bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0; if (ctrl) switch (k) { case Key.A: ZaznaczWszystko(); return true; case Key.C: case Key.X: { var l = Wybrane(); if (l != null) DoSchowka(l, k == Key.X); return true; } case Key.V: if (s.Folder != null) Wklej(s.Folder); return true; case Key.F: SzukajObok(); return true; case Key.H: PrzelaczUkryte(); return true; default: return false; }
            void Na(int i) { if (s.L.Count == 0) return; s.Kursor = Math.Max(0, Math.Min(s.L.Count - 1, i)); s.Lista?.Odslon(); s.Lista?.Focus(); }
            switch (k)
            {
                case Key.F2: NazwaObok(); return true; case Key.F5: KopiujObok(false); return true; case Key.F6: KopiujObok(true); return true; case Key.F7: NowyObok(); return true; case Key.F8: case Key.Delete: KoszObok(); return true; case Key.Tab: Tu(Druga(s)); if (zTu.Kursor < 0) { s = zTu; Na(0); } return true; case Key.Back: Wyzej(s); return true;
                case Key.Down: Na(s.Kursor + 1); return true; case Key.Up: Na(s.Kursor - 1); return true; case Key.PageDown: Na(s.Kursor + 8); return true; case Key.PageUp: Na(s.Kursor - 8); return true; case Key.Home: Na(0); return true; case Key.End: Na(s.L.Count - 1); return true;
                case Key.Enter: if (Keyboard.FocusedElement is Button || s.Kursor < 0 || s.Kursor >= s.L.Count) return false; OtworzWpis(s, s.L[s.Kursor]); return true; case Key.Space: case Key.Insert: if (Keyboard.FocusedElement is Button || s.Folder == null || s.Kursor < 0 || s.Kursor >= s.L.Count) return false; { var p = s.L[s.Kursor].Sciezka; if (!s.Zazn.Remove(p)) s.Zazn.Add(p); Zaznaczono(s); if (k == Key.Insert) { s = zTu; Na(s.Kursor + 1); } return true; }
            }
            return false;
        }

        // przeciągnięcie na drugą kulę: pyta, bo skopiować i przenieść to dwie różne rzeczy
        internal Bok StronaPod(Point p) => new[] { zL, zP }.FirstOrDefault(s => s.Lista != null && (p - new Point(Canvas.GetLeft(s.Lista) + s.Lista.R, Canvas.GetTop(s.Lista) + s.Lista.R)).Length <= s.Lista.R);
        internal Canvas PoleKul => pole; internal Point NaEkranie(MouseEventArgs e) => e.GetPosition(Ekran); internal Point NaEkranie(UIElement e, Point p) => e.TranslatePoint(p, Ekran);
        internal void UpuscPliki(Bok skad, Point p, Point ekran) { if (NadDziura(p)) { var z = skad.Zazn.ToList(); if (z.Count > 0) Wciagnij(z, skad.L.Where(x => x.Sciezka == z[0]).Select(RysPliku).FirstOrDefault(), p); return; } var d = StronaPod(p); if (d == null || d == skad) return; if (d.Folder == null) { Powiedz(Tr("Teraz wybierz miejsce w drugiej kuli")); return; } var l = skad.Zazn.ToList(); if (l.Count == 0) return; Krag(ekran, Tr("Co zrobić tutaj: ") + NazwaFolderu(d.Folder), new List<(string, Action)> { (Tr("Kopiuj"), () => KopiujDo(l, d.Folder, false)), (Tr("Przenieś"), () => KopiujDo(l, d.Folder, true)) }); }
        internal string StanWpisu(Bok s, Wpis x) { var t = trwa; if (t == null || !string.Equals(s.Folder, t.Dokad, StringComparison.OrdinalIgnoreCase)) return null; if (string.Equals(t.TerazDo, x.Sciezka, StringComparison.OrdinalIgnoreCase)) return Tr(t.Przenies ? "przenoszę…" : "kopiuję…"); lock (t.Powstalo) return t.Powstalo.Contains(x.Sciezka) ? Tr("gotowe") : null; }
        internal ImageSource Rys(Wpis x) => RysPliku(x);
    }

    // lista w kuli: rysuje tylko to, co widać, więc folder z tysiącami plików jest tak samo szybki jak mały; wiersze zwężają się przy brzegu kuli
    sealed class ListaPlikow : FrameworkElement
    {
        readonly Okno o; readonly Okno.Bok s; internal readonly double R; readonly double k, wys, gora, dol; int nad = -1; bool nadIkona, suwak, wziete, niesie; Point od; int odWiersz; Border cien;
        internal ListaPlikow(Okno o, Okno.Bok s, double r, double k)
        {
            this.o = o; this.s = s; R = r; this.k = k; Width = Height = 2 * r; wys = Math.Max(34, 52 * k); gora = -0.68 * r; dol = 0.63 * r; ClipToBounds = true; Focusable = true; FocusVisualStyle = null; ToolTipService.SetInitialShowDelay(this, 600);
            MouseMove += (q, e) => Rusz(e); MouseLeave += (q, e) => { nad = -1; InvalidateVisual(); }; MouseWheel += (q, e) => { e.Handled = true; Przewin(-Math.Sign(e.Delta) * wys * 2); }; LostMouseCapture += (q, e) => { suwak = wziete = false; Upusc(); }; Loaded += (q, e) => { if (s.L.Count > 0) Popraw(); };
        }
        double Cale => s.L.Count * wys; double Widac => dol - gora; double Naj => Math.Max(0, Cale - Widac + wys * 0.6);
        double Srodek(int i) => gora + wys * 0.5 + i * wys - s.Y;
        double Pol(double y) { double a = Math.Abs(y) + wys * 0.42; return a >= R ? 0 : Math.Min(R * 0.75, Math.Sqrt(R * R - a * a) - R * 0.085); }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => (p.HitPoint - new Point(R, R)).Length <= R ? new PointHitTestResult(this, p.HitPoint) : null;
        internal void Popraw() { if (o.Skad != null) { int i = s.L.FindIndex(x => x.Sciezka.Equals(o.Skad, StringComparison.OrdinalIgnoreCase)); if (i >= 0 && s.Kursor < 0) { s.Kursor = i; Odslon(); } } s.Y = Math.Max(0, Math.Min(Naj, s.Y)); InvalidateVisual(); }
        internal void Przewin(double ile) { double y = Math.Max(0, Math.Min(Naj, s.Y + ile)); if (y == s.Y) return; s.Y = y; InvalidateVisual(); }
        internal void Odslon() { double y = s.Kursor * wys; if (y < s.Y) s.Y = y; else if (y + wys > s.Y + Widac - wys * 0.4) s.Y = y + wys * 1.4 - Widac; s.Y = Math.Max(0, Math.Min(Naj, s.Y)); InvalidateVisual(); }
        // kontroler: false = koniec listy
        internal bool Krok(int o1) { int i = s.Kursor + o1; if (i < 0 || i >= s.L.Count) return false; s.Kursor = i; Odslon(); return true; }
        internal ListaPlikow Wejdz() { o.Tu(s); if (s.Kursor < 0 && s.L.Count > 0) s.Kursor = 0; s.Lista.Odslon(); return s.Lista; }
        internal void NacisnijA() { if (s.Kursor < 0 || s.Kursor >= s.L.Count) return; var x = s.L[s.Kursor]; if (x.Folder) { o.Idz(s, x.Sciezka); return; } if (!s.Zazn.Remove(x.Sciezka)) s.Zazn.Add(x.Sciezka); o.Zaznaczono(s); }
        internal void NacisnijX() { if (s.Kursor >= 0 && s.Kursor < s.L.Count) o.MenuWpisu(s, s.L[s.Kursor], o.NaEkranie(this, new Point(R, R + Srodek(s.Kursor)))); }
        int Wiersz(Point p) { double y = p.Y - R; if (y < gora || y > dol) return -1; int i = (int)Math.Floor((y - gora + s.Y) / wys); return i >= 0 && i < s.L.Count && Math.Abs(p.X - R) <= Pol(Srodek(i)) ? i : -1; }
        bool Ikona(Point p, int i) => i >= 0 && s.Folder != null && p.X - R < -Pol(Srodek(i)) + wys * 1.02;
        const double Luk = 34;
        bool NaSuwaku(Point p) { var v = p - new Point(R, R); return Naj > 0 && v.X > 0 && Math.Abs(Math.Atan2(v.Y, v.X) * 180 / Math.PI) < Luk + 4 && v.Length > R * 0.84; }
        void Suwaj(Point p) { double a = Math.Atan2(p.Y - R, p.X - R) * 180 / Math.PI, ile = Math.Max(0.12, Widac / Cale); s.Y = Math.Max(0, Math.Min(1, (a + Luk - Luk * ile) / (2 * Luk * (1 - ile)))) * Naj; InvalidateVisual(); }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true; Focus(); od = e.GetPosition(this); if (NaSuwaku(od)) { suwak = CaptureMouse(); Suwaj(od); return; } odWiersz = Wiersz(od); wziete = odWiersz >= 0 && CaptureMouse(); if (!wziete) o.Tu(s);
        }
        void Rusz(MouseEventArgs e)
        {
            var p = e.GetPosition(this); if (suwak) { Suwaj(p); return; }
            if (wziete && (niesie || (p - od).Length > 9 && s.Folder != null && odWiersz < s.L.Count))
            {
                if (!niesie) { niesie = true; var x = s.L[odWiersz].Sciezka; if (!s.Zazn.Contains(x)) { s.Zazn.Clear(); s.Zazn.Add(x); } var t = Kolo.T(s.Zazn.Count == 1 ? s.L[odWiersz].Nazwa : Tr("Rzeczy: ") + s.Zazn.Count, 15); t.MaxWidth = 260; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; cien = new Border { CornerRadius = new CornerRadius(20), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Padding = new Thickness(16, 7, 16, 8), Child = t, IsHitTestVisible = false }; Panel.SetZIndex(cien, 60); o.PoleKul.Children.Add(cien); InvalidateVisual(); }
                var q = e.GetPosition(o.PoleKul); Canvas.SetLeft(cien, q.X + 14); Canvas.SetTop(cien, q.Y + 10); return;
            }
            int i = Wiersz(p); bool ik = Ikona(p, i); Cursor = i >= 0 || NaSuwaku(p) ? Cursors.Hand : null; if (i == nad && ik == nadIkona) return; nad = i; nadIkona = ik; ToolTip = i < 0 ? null : DymekPliku.Daj(this, s.L[i].Nazwa, s.L[i].Sciezka, ik ? Tr("Kliknij, żeby dołożyć do zaznaczonych") : s.Folder == null ? Tr("Kliknij, żeby wejść. Prawy przycisk: więcej") : null); InvalidateVisual();
        }
        void Upusc() { if (cien != null) o.PoleKul.Children.Remove(cien); cien = null; niesie = false; }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            e.Handled = true; if (!wziete) { if (IsMouseCaptured) ReleaseMouseCapture(); return; } bool nios = niesie; int i = Wiersz(e.GetPosition(this)); int skad = odWiersz; ReleaseMouseCapture(); if (nios) { o.UpuscPliki(s, e.GetPosition(o.PoleKul), o.NaEkranie(e)); InvalidateVisual(); return; } if (i >= 0 && i == skad) Klikniete(i);
        }
        void Klikniete(int i)
        {
            var x = s.L[i]; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0, ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0; if (s.Folder == null || Wejscie(od, i)) { if (s.Folder != null && !x.Folder) o.ZobaczWpis(s, x); else o.OtworzWpis(s, x); return; }
            // jedno kliknięcie zaznacza, dwa tylko otwierają, a zaznaczenie wraca do tego sprzed pierwszego (właściciel 2026-12-27); ikona dokłada do zaznaczonych, więc kilka rzeczy da się wybrać bez klawiatury
            bool ikona = Ikona(od, i); if (unchecked(Environment.TickCount - ostKiedy) < 500 && ost == x.Sciezka && !shift && !ctrl) { ost = null; s.Zazn.Clear(); s.Zazn.UnionWith(ostZazn); s.Kursor = ostKursor; o.Zaznaczono(s); o.OtworzWpis(s, x); return; } ost = x.Sciezka; ostKiedy = Environment.TickCount; ostZazn = s.Zazn.ToArray(); ostKursor = s.Kursor; if (!shift && !ctrl && !ikona) { s.Zazn.Clear(); s.Zazn.Add(x.Sciezka); s.Kursor = i; o.Zaznaczono(s); return; }
            if (shift && s.Kursor >= 0) for (int j = Math.Min(i, s.Kursor); j <= Math.Max(i, s.Kursor); j++) s.Zazn.Add(s.L[j].Sciezka); else if (!s.Zazn.Remove(x.Sciezka)) s.Zazn.Add(x.Sciezka); s.Kursor = i; o.Zaznaczono(s);
        }
        static string ost; static int ostKiedy, ostKursor; static string[] ostZazn;
        // „Otwórz ›” na końcu zaznaczonego folderu i „Zobacz ›” na końcu zdjęcia, filmu, dźwięku albo tekstu: jedno kliknięcie
        bool Wejscie(Point p, int i) => i >= 0 && i < s.L.Count && (s.L[i].Folder || Okno.DaSieZobaczyc(s.L[i])) && s.Folder != null && s.Zazn.Count == 1 && s.Zazn.Contains(s.L[i].Sciezka) && p.X - R > Pol(Srodek(i)) - wys * 2.2;
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; int i = Wiersz(e.GetPosition(this)); if (i >= 0) o.MenuWpisu(s, s.L[i], o.NaEkranie(e)); else o.MenuPusteObok(s, o.NaEkranie(e)); }

        // układanie liter jest najdroższe, więc każdy napis układa się raz; za długi dostaje wielokropek, a szerokość skacze co 24, żeby przy przewijaniu nie liczyć go od nowa
        static readonly Typeface pismo = new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal); readonly Dictionary<(string, double, int), FormattedText> gotowe = new Dictionary<(string, double, int), FormattedText>();
        FormattedText T(string t, double w, Brush b, double maks)
        {
            FormattedText N(int ile) { if (gotowe.TryGetValue((t, w, ile), out var g)) return g; if (gotowe.Count > 600) gotowe.Clear(); g = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, pismo, w, b, 1.0); if (ile > 0) { g.MaxTextWidth = ile; g.MaxLineCount = 1; g.Trimming = TextTrimming.CharacterEllipsis; } return gotowe[(t, w, ile)] = g; }
            var c = N(0); return c.Width <= maks ? c : N(Math.Max(24, (int)(maks / 24) * 24));
        }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawEllipse(Brushes.Transparent, null, new Point(R, R), R, R); double pt = Math.Max(13, 19 * k), px = Math.Max(11.5, 15.5 * k);             if (s.L.Count == 0) { var t = T(s.Blad ?? Tr(s.Wszystkie == null ? "Czytam…" : s.Filtr != "" ? "Nic tu nie pasuje" : "Ten folder jest pusty"), pt, Kolo.Szary, R * 1.4); d.DrawText(t, new Point(R - t.Width / 2, R - t.Height / 2)); return; }
            d.PushClip(new RectangleGeometry(new Rect(0, R + gora, 2 * R, Widac))); int i0 = Math.Max(0, (int)(s.Y / wys)), i1 = Math.Min(s.L.Count - 1, (int)((s.Y + Widac) / wys) + 1); for (int i = i0; i <= i1; i++)
            {
                double y = Srodek(i), h = Pol(y); if (h < 50) continue; var x = s.L[i]; bool za = s.Zazn.Contains(x.Sciezka); double l = R - h, cy = R + y, hw = wys * 0.44, ik = wys * 0.62; var stan = o.StanWpisu(s, x); bool teraz = stan != null && stan != Tr("gotowe");
                if (za || teraz) d.DrawRoundedRectangle(Wskaznik.Przy(Kolo.Mieta, 0.25), new Pen(Kolo.Mieta, 1.3), new Rect(l, cy - hw, 2 * h, 2 * hw), hw, hw); else if (i == nad) d.DrawRoundedRectangle(Kolo.Wiersz, null, new Rect(l, cy - hw, 2 * h, 2 * hw), hw, hw); if (i == s.Kursor && !za) d.DrawRoundedRectangle(null, new Pen(Kolo.Orbita1, 1.3), new Rect(l, cy - hw, 2 * h, 2 * hw), hw, hw);
                if (x.Ukryty) d.PushOpacity(0.55); double ix = l + wys * 0.52; if (i == nad && nadIkona || za) { double r = wys * 0.3; if (i == nad && nadIkona) { d.DrawEllipse(za ? Kolo.Mieta : null, new Pen(Kolo.Mieta, 2), new Point(ix, cy), r, r); if (za) Ptaszek(d, ix, cy, r, Kolo.Ciemny); } else Obraz(d, x, ix, cy, ik); } else Obraz(d, x, ix, cy, ik);
                if (za && !(i == nad && nadIkona)) { double r = wys * 0.15; d.DrawEllipse(Kolo.Mieta, null, new Point(ix + ik * 0.4, cy + ik * 0.34), r, r); Ptaszek(d, ix + ik * 0.4, cy + ik * 0.34, r, Kolo.Ciemny); }
                bool wejdz = stan == null && za && s.Folder != null && s.Zazn.Count == 1 && (x.Folder || Okno.DaSieZobaczyc(x)); var op = T(wejdz ? Tr(x.Folder ? "Otwórz" : "Zobacz") + " ›" : stan ?? (s.Folder == null ? "" : x.Folder ? Tr("folder") : KoszWindows.Rozmiar(x.Dl)), px, wejdz ? Kolo.Mieta : Kolo.Szary, h); d.DrawText(op, new Point(R + h - op.Width - wys * 0.34, cy - op.Height / 2)); double tx = l + wys * 1.04; var na = T(x.Nazwa, pt, Kolo.Napis, R + h - op.Width - wys * 0.7 - tx); d.DrawText(na, new Point(tx, cy - na.Height / 2)); if (x.Ukryty) d.Pop();
            }
            d.Pop(); if (Naj <= 0) return; double ile = Math.Max(0.12, Widac / Cale), g = Math.Max(5, 7 * k), rr = R * 0.925; void A(Brush b, double a, double z) { Point P(double q) => new Point(R + rr * Math.Cos(q * Math.PI / 180), R + rr * Math.Sin(q * Math.PI / 180)); var ge = new StreamGeometry(); using (var c = ge.Open()) { c.BeginFigure(P(a), false, false); c.ArcTo(P(z), new Size(rr, rr), 0, false, SweepDirection.Clockwise, true, false); } d.DrawGeometry(null, Wskaznik.Kreska(b, g), ge); }
            A(Kolo.Tor, -Luk, Luk); double st = -Luk + 2 * Luk * (1 - ile) * s.Y / Naj; A(Kolo.Mieta, st, st + 2 * Luk * ile);
        }
        void Obraz(DrawingContext d, Okno.Wpis x, double cx, double cy, double b) { var i = o.Rys(x); if (i == null) return; double w = i.Width, h = i.Height, m = b / Math.Max(w, h); d.DrawImage(i, new Rect(cx - w * m / 2, cy - h * m / 2, w * m, h * m)); }
        static void Ptaszek(DrawingContext d, double x, double y, double r, Brush b) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(x - r * 0.45, y + r * 0.02), false, false); c.LineTo(new Point(x - r * 0.1, y + r * 0.38), true, true); c.LineTo(new Point(x + r * 0.48, y - r * 0.36), true, true); } d.DrawGeometry(null, Wskaznik.Kreska(b, Math.Max(1.4, r * 0.24)), g); }
    }

    // pierścień postępu: dookoła kuli „Dokąd” i dookoła przycisku zarządcy w Sterach
    sealed class PierscienPostepu : FrameworkElement
    {
        readonly double r, g; double p; internal PierscienPostepu(double r, double g) { this.r = r; this.g = g; Width = Height = 2 * r + g; IsHitTestVisible = false; }
        internal double P { get => p; set { if (Math.Abs(p - value) < 0.001) return; p = value; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d) { var c = new Point(Width / 2, Height / 2); d.DrawEllipse(null, new Pen(Kolo.Tor, g), c, r, r); if (p <= 0) return; if (p >= 0.999) { d.DrawEllipse(null, new Pen(Kolo.Mieta, g), c, r, r); return; } double a = 2 * Math.PI * p - Math.PI / 2; var ge = new StreamGeometry(); using (var x = ge.Open()) { x.BeginFigure(new Point(c.X, c.Y - r), false, false); x.ArcTo(new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)), new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, false); } d.DrawGeometry(null, Wskaznik.Kreska(Kolo.Mieta, g), ge); }
    }
}
