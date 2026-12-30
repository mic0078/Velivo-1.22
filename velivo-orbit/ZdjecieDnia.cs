using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌌 „Zdjęcie dnia” i nowości o planetach (właściciel 2026-12-27: „uzupełnianie z netą też by było ciekawe, to kopalnia wiedzy”). Lista z opisami po polsku i angielsku leży w naszym repozytorium (wiedza/orbit-dzien.json), same zdjęcia pobierają się z biblioteki NASA. Raz dziennie, w tle, tylko gdy widać Kosmos; niczego nie wysyła
    static class DzienKosmosu
    {
        public sealed class Wpis { public string swiat { get; set; } public bool bezFaktu { get; set; } public string id { get; set; } public string adres { get; set; } public string autor { get; set; } public bool caly { get; set; } public int x { get; set; } public int y { get; set; } public string[] pl { get; set; } public string[] en { get; set; } public string oPl { get; set; } public string oEn { get; set; } internal string[] T => En ? en : pl; internal string OZdjeciu => T.Length == 3 ? T[1] + "\n" + T[2] : En ? oEn : oPl; }
        public sealed class Nowosc { public string swiat { get; set; } public string bylo { get; set; } public string pl { get; set; } public string en { get; set; } }
        public sealed class Spis { public string od { get; set; } public List<Wpis> zdjecia { get; set; } public List<Nowosc> nowe { get; set; } public List<Wpis> galeria { get; set; } public List<Nowosc> fakty { get; set; } public List<Nowosc> poprawki { get; set; } internal DateTime Od; }

        internal const int Dni = 5, NaDysku = 30; const int NajSpis = 2 << 20, NajZdjecie = 15 << 20;
        internal static string Folder => System.IO.Path.Combine(PlikiRobocze.Folder ?? Dziennik.Folder, "dzien"); internal static string ZdjeciaZ = "https://images-assets.nasa.gov/image/"; static string PlikSpisu => System.IO.Path.Combine(Folder, "spis.json");
        internal static string[] Adresy = { "https://raw.githubusercontent.com/mic0078/Velivo-1.22/main/wiedza/orbit-dzien.json", "https://raw.githubusercontent.com/mic0078/Velivo-1.22/ekosystem-1.24/wiedza/orbit-dzien.json" };
        static readonly object _kl = new object(); static Spis spis; static bool czytany; static DateTime nastepne = DateTime.Now.AddMinutes(1); static int pracuje;

        internal static Spis Lista { get { lock (_kl) { if (!czytany) { czytany = true; try { if (File.Exists(PlikSpisu)) spis = Odczytaj(File.ReadAllText(PlikSpisu, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zdjęcie dnia"); } } return spis; } } }
        // null = to nie jest dobra lista; jeden zły wpis nie psuje reszty
        internal static Spis Odczytaj(string t)
        {
            try
            {
                var s = new JavaScriptSerializer { MaxJsonLength = NajSpis }.Deserialize<Spis>(t); if (s?.zdjecia == null || !DateTime.TryParseExact(s.od, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out s.Od)) return null; bool Dobre(string[] o, int ile) => o != null && o.Length == ile && o.All(a => !string.IsNullOrWhiteSpace(a) && a.Length < 600);
                bool Zly(Wpis z, int ile) => string.IsNullOrEmpty(z?.id) || z.adres == null || !z.adres.StartsWith(ZdjeciaZ, StringComparison.Ordinal) || string.IsNullOrEmpty(z.autor) || !Dobre(z.pl, ile) || !Dobre(z.en, ile); s.zdjecia.RemoveAll(z => Zly(z, 3)); if (s.galeria == null) s.galeria = new List<Wpis>(); s.galeria.RemoveAll(z => Zly(z, 1)); s.fakty?.RemoveAll(x => string.IsNullOrWhiteSpace(x?.pl) || string.IsNullOrWhiteSpace(x.en) || x.pl.Length > 300 || x.en.Length > 300); foreach (var z in s.zdjecia.Concat(s.galeria)) { z.x = Math.Sign(z.x); z.y = Math.Sign(z.y); }
                return s.zdjecia.Count == 0 ? null : s;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException) { Dziennik.Blad(ex, "zdjęcie dnia"); return null; }
        }
        // po ostatnim zdjęciu lista idzie od początku, więc nigdy nie jest pusto; nowe zdjęcia dopisuje się na końcu listy
        internal static Wpis Na(DateTime d) { var s = Lista; if (s == null) return null; int n = s.zdjecia.Count, i = (int)(d.Date - s.Od).TotalDays % n; return s.zdjecia[i < 0 ? i + n : i]; }
        internal static string Nowe(string swiat) { var n = Lista?.nowe?.LastOrDefault(x => x?.swiat == swiat); return n == null ? null : En ? n.en : n.pl; }
        internal static string Plik(Wpis w) => System.IO.Path.Combine(Folder, Regex.Replace(w.id, "[^A-Za-z0-9_-]", "_") + ".jpg");
        // zdjęcia wylosowane w oknie świata leżą osobno, bo „Zdjęcie dnia” sprząta swoje po 30 dniach; tu zostaje 40 ostatnio oglądanych
        internal const int WGalerii = 40; static string PlikGalerii(Wpis w) => System.IO.Path.Combine(Folder, "galeria", System.IO.Path.GetFileName(Plik(w)));
        internal static string Gotowe(Wpis w) { var p = Plik(w); if (File.Exists(p)) return p; p = PlikGalerii(w); return File.Exists(p) ? p : null; }
        internal static void DoGalerii(Wpis w, Action<string> potem) => ThreadPool.QueueUserWorkItem(_ =>
        {
            string p = null;
            try
            {
                var cel = PlikGalerii(w); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(cel)); if (PobierzZdjecie(w, cel)) { p = cel; foreach (var f in new DirectoryInfo(System.IO.Path.GetDirectoryName(cel)).GetFiles("*.jpg").OrderByDescending(x => x.LastWriteTimeUtc).Skip(WGalerii)) f.Delete(); }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zdjęcie świata"); PlikiRobocze.Zawiodl(); }
            potem(p);
        });
        internal const double NaZyczenie = 1 / 6.0;   // godziny: otwarcie okna świata i każde losowanie sprawdza listę najwyżej co 10 minut
        // lista bez ciekawostek pochodzi ze starszego Orbita i nie liczy się jako świeża (2026-12-27: przez 20 godzin zasłaniała nową, więc losowały się tylko wbudowane)
        internal static bool Stary(double godzin) => Lista?.fakty == null || !File.Exists(PlikSpisu) || (DateTime.Now - File.GetLastWriteTime(PlikSpisu)).Duration().TotalHours > godzin;

        // z zegara okna; tylko porównanie czasu, dopóki nie pora
        internal static void Sprawdz() { if (DateTime.Now < nastepne) return; nastepne = DateTime.Now.AddHours(1); bool bylo = Lista == null || File.Exists(Plik(Na(DateTime.Today))); Pobierz(1, ok => { if (ok && !bylo) Swieze?.Invoke(Na(DateTime.Today)); }); }
        // ile dni wstecz (0 = tylko świeża lista); potem(true) = wszystko jest na dysku. Wraca w innym wątku
        internal static void Pobierz(int dni, Action<bool> potem)
        {
            if (Interlocked.CompareExchange(ref pracuje, 1, 0) != 0) { if (potem != null) ThreadPool.QueueUserWorkItem(_ => { for (int i = 0; i < 600 && Volatile.Read(ref pracuje) != 0; i++) Thread.Sleep(100); Pobierz(dni, potem); }); return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = false;
                try
                {
                    Directory.CreateDirectory(Folder); double g = dni == 0 ? NaZyczenie : 20; bool stary = Stary(g); if (stary) PobierzSpis();
                    if (dni == 0) ok = !stary || !Stary(g); else if (Lista != null) { ok = true; for (int i = 0; i < dni; i++) { var w = Na(DateTime.Today.AddDays(-i)); ok &= PobierzZdjecie(w, Plik(w)); } if (ok) { nastepne = DateTime.Today.AddDays(1).AddMinutes(5); Sprzatnij(); } }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zdjęcie dnia"); ok = false; PlikiRobocze.Zawiodl(); }
                finally { Volatile.Write(ref pracuje, 0); }
                potem?.Invoke(ok);
            });
        }
        static void PobierzSpis()
        {
            foreach (var a in Adresy) { var b = Sciagnij(a, NajSpis); if (b == null) continue; var s = Odczytaj(Encoding.UTF8.GetString(b)); if (s == null) continue; Zapisz(PlikSpisu, b); lock (_kl) { spis = s; czytany = true; } return; }
        }
        internal static Action<Wpis> Swieze;
        static bool PobierzZdjecie(Wpis w, string p)
        {
            if (File.Exists(p)) return true; var b = Sciagnij(w.adres, NajZdjecie); if (b == null) return false;
            // ucięty albo zły plik nie może zostać na dysku, bo już by się nie pobrał ponownie
            try { using (var m = new MemoryStream(b)) if (BitmapDecoder.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0].PixelWidth < 100) return false; } catch (Exception ex) when (ex is NotSupportedException || ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is OverflowException) { Dziennik.Blad(ex, "zdjęcie dnia"); return false; }
            Zapisz(p, b); return true;
        }
        static void Zapisz(string p, byte[] b) { var t = p + ".tmp"; File.WriteAllBytes(t, b); if (File.Exists(p)) File.Replace(t, p, null); else File.Move(t, p); }
        static byte[] Sciagnij(string adres, int naj)
        {
            try
            {
                var r = (HttpWebRequest)WebRequest.Create(adres); r.Timeout = r.ReadWriteTimeout = 20000; r.UserAgent = "VelivoOrbit"; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var o = r.GetResponse()) using (var s = o.GetResponseStream()) using (var m = new MemoryStream()) { var k = new byte[65536]; int n; while ((n = s.Read(k, 0, k.Length)) > 0) { m.Write(k, 0, n); if (m.Length > naj) return null; } return o.ContentLength >= 0 && string.IsNullOrEmpty(o.Headers["Content-Encoding"]) && m.Length != o.ContentLength ? null : m.ToArray(); }
            }
            catch (Exception ex) when (ex is WebException || ex is IOException || ex is UriFormatException || ex is NotSupportedException || ex is InvalidOperationException) { return null; }   // brak internetu to nie błąd programu; okno mówi o tym słowami
        }
        static void Sprzatnij()
        {
            var zostaja = new HashSet<string>(Enumerable.Range(0, NaDysku).Select(i => Plik(Na(DateTime.Today.AddDays(-i)))), StringComparer.OrdinalIgnoreCase); foreach (var f in Directory.GetFiles(Folder, "*.jpg")) if (!zostaja.Contains(f)) File.Delete(f);
        }
        internal static string Kiedy(DateTime d, bool caly) { var k = CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL"); int i = (DateTime.Today - d.Date).Days; return caly ? d.ToString("dddd, d MMMM", k) : i == 0 ? Tr("dziś") : i == 1 ? Tr("wczoraj") : d.ToString("d MMMM", k); }
    }

    sealed partial class Okno
    {
        int dzienNr;   // które narysowanie okna jest teraz; spóźnione zdjęcie nie wpada do już zamkniętego okna
        internal void OtworzZdjecieDnia() { if (!U.Nowosci) { UstawNowosci(); return; } if (!WidacKosmos) DoKregow(); DymekSwiata.Zamknij(); Dzwiek.Graj("menu"); Nakladka(); RysujDzien(0, true); }
        static TextBlock NapisOkna(string x, double pt, bool gruby, Brush b, double w) { var t = Kolo.T(x, pt, gruby ? FontWeights.Bold : FontWeights.Normal, b); t.TextAlignment = TextAlignment.Left; t.HorizontalAlignment = HorizontalAlignment.Left; t.TextWrapping = TextWrapping.Wrap; if (w > 0) t.Width = w; return t; }
        Kolo ZamknijOkno() { var z = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Zamknij")), Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L11,11 M11,0 L0,11"), Stroke = Kolo.Napis, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } }; System.Windows.Automation.AutomationProperties.SetName(z, Tr("Zamknij")); z.Click += (s, e) => ZamknijNakladke(); return z; }
        static Brush Zloty => Kolo.Jasny ? Kolo.B(0xFF9A6400) : PanelWindows.Barwa(0xFFFFD36B);

        void RysujDzien(int wstecz, bool pobierz)
        {
            const double W = 1230, H = 890; int moj = ++dzienNr; nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H), true); var c = new Canvas(); kap.Children.Add(c); void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); } bool Moje() => moj == dzienNr && kap.IsLoaded && nakladka.Visibility == Visibility.Visible;
            var dzien = DateTime.Today.AddDays(-wstecz); var w = DzienKosmosu.Na(dzien); var ty = NapisOkna(Tr("Zdjęcie dnia"), 38, true, Kolo.Mieta, 0); ty.Measure(new Size(900, 100)); Na(ty, 44, 22); Na(NapisOkna(DzienKosmosu.Kiedy(dzien, true), 19, false, Kolo.Szary, 0), 44 + ty.DesiredSize.Width + 22, 41); var zam = ZamknijOkno(); Na(zam, W - 80, 28);
            void Pobieraj(Action<bool> potem) => DzienKosmosu.Pobierz(DzienKosmosu.Dni, ok => Dispatcher.BeginInvoke(new Action(() => { if (Moje()) potem(ok); })));
            if (w == null)
            {
                var sr = new StackPanel { Width = 620 }; var na = Kolo.T(Tr("Pobieram zdjęcie…"), 24, FontWeights.Bold, Kolo.Napis); na.TextWrapping = TextWrapping.Wrap; na.TextAlignment = TextAlignment.Center; na.HorizontalAlignment = HorizontalAlignment.Center; sr.Children.Add(na); Na(sr, (W - 620) / 2, 380); NaSrodek(kap, W, H); zam.Focus();
                Pobieraj(ok => { if (DzienKosmosu.Lista != null) { RysujDzien(wstecz, false); return; } na.Text = Tr("Nie udało się pobrać zdjęcia. Sprawdź, czy działa internet"); var b = Przycisk(Tr("Spróbuj ponownie"), 17, () => RysujDzien(wstecz, true), true); b.Height = 48; b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 24, 0, 0); sr.Children.Add(b); b.Focus(); }); return;
            }
            var ramka = new Grid { Width = 720, Height = 600 }; var f = new FotoSwiata(720, 600, 30); ramka.Children.Add(f); var stan = Kolo.T("", 19, FontWeights.Normal, Brushes.White); stan.TextWrapping = TextWrapping.Wrap; stan.TextAlignment = TextAlignment.Center; stan.MaxWidth = 520; ramka.Children.Add(stan); Na(ramka, 44, 96);
            var kolumna = new StackPanel { Width = 395 }; void Tekst(string x, double pt, bool gruby, Brush b, double dol, double wiersz) { var t = NapisOkna(x, pt, gruby, b, 0); if (wiersz > 0) t.LineHeight = wiersz; t.Margin = new Thickness(0, 0, 0, dol); kolumna.Children.Add(t); }
            for (double pt = 19; ; pt--)
            {
                kolumna.Children.Clear(); Tekst(w.T[0], 27, true, Kolo.Napis, 14, 0); foreach (var a in w.T[1].Split('\n')) Tekst(a, pt, false, Kolo.Napis, 12, Math.Round(pt * 1.45)); Tekst(Tr("Zdjęcie: ") + w.autor, 13, false, Kolo.Szary, 18, 0);
                var ci = new StackPanel(); ci.Children.Add(NapisOkna(Tr("Nowa ciekawostka"), 16, true, Zloty, 0)); var ct = NapisOkna(w.T[2], pt - 1, false, Kolo.Napis, 0); ct.LineHeight = Math.Round(pt * 1.38); ct.Margin = new Thickness(0, 6, 0, 0); ci.Children.Add(ct); kolumna.Children.Add(new Border { CornerRadius = new CornerRadius(26), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(22, 14, 18, 18), Child = ci });
                kolumna.Measure(new Size(395, double.PositiveInfinity)); if (kolumna.DesiredSize.Height <= 640 || pt <= 14) break;
            }
            Na(kolumna, 796, 100); Na(NapisOkna(Tr("Poprzednie dni"), 16, true, Kolo.Szary, 0), 44, 711); var czeka = new List<(FotoSwiata f, DzienKosmosu.Wpis w, bool duze)> { (f, w, true) };
            for (int i = 0; i < DzienKosmosu.Dni; i++)
            {
                int nr = i; var d = DateTime.Today.AddDays(-i); var ww = DzienKosmosu.Na(d); var m = new FotoSwiata(132, 98, 20); czeka.Add((m, ww, false)); var ra = new Rectangle { RadiusX = 20, RadiusY = 20, Stroke = i == wstecz ? Kolo.Mieta : Kolo.Linia, StrokeThickness = i == wstecz ? 3 : 1.2 }; var g = new Grid { Background = Brushes.Transparent }; g.Children.Add(m); g.Children.Add(ra); var b = new Button { Template = _sam, Content = g, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = Listwa.Dymek(ww.T[0]) }; System.Windows.Automation.AutomationProperties.SetName(b, ww.T[0]);
                void Swiec(bool tak) => ra.Stroke = tak || nr == wstecz ? Kolo.Mieta : Kolo.Linia; b.MouseEnter += (s, e) => Swiec(true); b.MouseLeave += (s, e) => Swiec(b.IsKeyboardFocused); b.GotKeyboardFocus += (s, e) => Swiec(true); b.LostKeyboardFocus += (s, e) => Swiec(b.IsMouseOver); b.Click += (s, e) => { if (nr == wstecz) return; Dzwiek.Graj("wiecej", 4); RysujDzien(nr, false); }; Na(b, 44 + i * 147, 740);
                var po = Kolo.T(DzienKosmosu.Kiedy(d, false), 13, FontWeights.Normal, Kolo.Szary); var pg = new Grid { Width = 132 }; pg.Children.Add(po); po.HorizontalAlignment = HorizontalAlignment.Center; Na(pg, 44 + i * 147, 843);
            }
            var tlo = Przycisk(Tr("Ustaw jako tło"), 16, () => TloZDnia(w), false); tlo.Height = 48; tlo.Width = 191; tlo.IsEnabled = false; Button dalej = null; if (wstecz + 1 < DzienKosmosu.Dni) { dalej = Przycisk("‹  " + DzienKosmosu.Kiedy(dzien.AddDays(-1), false), 16, () => { Dzwiek.Graj("wiecej", 4); RysujDzien(wstecz + 1, false); }, false); dalej.Height = 48; dalej.Width = 190; Na(dalej, 796, 768); } Na(tlo, 1000, 768);
            void Wstaw() { foreach (var x in czeka.ToArray()) { var p = DzienKosmosu.Plik(x.w); if (!File.Exists(p)) continue; x.f.Pokaz(p, x.duze, x.w.caly, x.w.x, x.w.y); if (x.duze) { stan.Text = ""; tlo.IsEnabled = true; } czeka.Remove(x); } }
            NaSrodek(kap, W, H); ((Control)dalej ?? zam).Focus(); Wstaw(); if (czeka.Count == 0 && !pobierz) return; if (!tlo.IsEnabled) stan.Text = Tr("Pobieram zdjęcie…");
            var staraLista = DzienKosmosu.Lista; Pobieraj(ok => { if (DzienKosmosu.Lista != staraLista && DzienKosmosu.Na(dzien)?.id != w.id) { RysujDzien(wstecz, false); return; } Wstaw(); if (!tlo.IsEnabled) stan.Text = Tr("Nie udało się pobrać zdjęcia. Sprawdź, czy działa internet"); });
        }
        // kopia obok, bo zdjęcia dnia po 30 dniach znikają
        void TloZDnia(DzienKosmosu.Wpis w)
        {
            var z = DzienKosmosu.Plik(w); var p = System.IO.Path.Combine(Dziennik.Folder, "tla", System.IO.Path.GetFileName(z)); try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)); File.Copy(z, p, true); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "tło ze zdjęcia dnia"); Powiedz(Tr("Nie udało się otworzyć tego zdjęcia. Wybierz inne")); return; }
            if (!TloKosmosu.Wczytaj(p)) { Powiedz(Tr("Nie udało się otworzyć tego zdjęcia. Wybierz inne")); return; } U.TloPlikTu = p; UstawWybraneTlo(TloKosmosu.Wlasne); Zapisz(); ZamknijNakladke(); Powiedz(Tr("Tło: ") + w.T[0]);
        }

        // ⚙ wyłącznik z wyjaśnieniem, co jest pobierane
        void UstawNowosci()
        {
            if (nakladka.Visibility != Visibility.Visible) Nakladka(); nakladka.Children.Clear(); dzienNr++; Dzwiek.Graj("menu"); const double W = 560; var sp = new StackPanel { Width = W - 72 }; void T(string x, double pt, bool gruby, Brush b, double gora) { var t = NapisOkna(x, pt, gruby, b, 0); t.LineHeight = Math.Round(pt * 1.42); t.Margin = new Thickness(0, gora, 0, 0); sp.Children.Add(t); }
            var gl = new DockPanel(); var z = ZamknijOkno(); DockPanel.SetDock(z, Dock.Right); gl.Children.Add(z); var ty = NapisOkna(Tr("Nowości z kosmosu"), 27, true, Kolo.Mieta, 0); ty.VerticalAlignment = VerticalAlignment.Center; gl.Children.Add(ty); sp.Children.Add(gl);
            var kula = new Ellipse { Width = 26, Height = 26, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 0, 4, 0) }; var tor = new Border { Width = 62, Height = 34, CornerRadius = new CornerRadius(17), Child = kula }; var pr = new DockPanel { Margin = new Thickness(24, 16, 22, 16) }; DockPanel.SetDock(tor, Dock.Right); pr.Children.Add(tor); var na = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; na.Children.Add(NapisOkna(Tr("Nowe zdjęcia i ciekawostki"), 18, true, Kolo.Napis, 0)); na.Children.Add(NapisOkna(Tr("z internetu, raz dziennie"), 15, false, Kolo.Szary, 0)); pr.Children.Add(na);
            var tlo = new Border { CornerRadius = new CornerRadius(26), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1.2), Child = pr }; var guzik = new Button { Template = _sam, Content = tlo, Cursor = Cursors.Hand, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 18, 0, 0) }; void Swiec() => tlo.BorderBrush = guzik.IsMouseOver || guzik.IsKeyboardFocused ? Kolo.Mieta : Kolo.Linia; guzik.MouseEnter += (s, e) => Swiec(); guzik.MouseLeave += (s, e) => Swiec(); guzik.GotKeyboardFocus += (s, e) => Swiec(); guzik.LostKeyboardFocus += (s, e) => Swiec();
            void Stan(bool plynnie) { tor.Background = U.Nowosci ? Kolo.Mieta : Kolo.Tor; var m = new Thickness(U.Nowosci ? 32 : 4, 0, 4, 0); System.Windows.Automation.AutomationProperties.SetName(guzik, Tr("Nowości z kosmosu: ") + Tr(U.Nowosci ? "włączone" : "wyłączone")); if (plynnie) kula.BeginAnimation(MarginProperty, new ThicknessAnimation(m, TimeSpan.FromMilliseconds(180))); else { kula.BeginAnimation(MarginProperty, null); kula.Margin = m; } }
            Button zo = null; guzik.Click += (s, e) => { U.Nowosci = !U.Nowosci; Zapisz(); Stan(true); dolny.Buduj(); zo.IsEnabled = U.Nowosci; }; Stan(false); sp.Children.Add(guzik);
            T(Tr("Orbit pobiera jedno zdjęcie i kilka zdań dziennie. Niczego o Tobie nie wysyła."), 17, false, Kolo.Napis, 20); T(Tr("Bez internetu albo po wyłączeniu zostaje to, co już jest: zdjęcia, liczby i ciekawostki wbudowane w program."), 17, false, Kolo.Napis, 12); T(Tr("Ostatnie 30 zdjęć zostaje na dysku, starsze usuwają się same."), 17, false, Kolo.Napis, 12);
            zo = Przycisk(Tr("Pokaż zdjęcie dnia"), 16, () => { Dzwiek.Graj("wiecej", 4); RysujDzien(0, true); }, true); zo.Height = 46; zo.HorizontalAlignment = HorizontalAlignment.Left; zo.Margin = new Thickness(0, 20, 0, 0); zo.IsEnabled = U.Nowosci; sp.Children.Add(zo);
            sp.Measure(new Size(W, double.PositiveInfinity)); double h = sp.DesiredSize.Height + 60; var kap = Kapsula(new Size(W, h), true); sp.HorizontalAlignment = HorizontalAlignment.Center; sp.VerticalAlignment = VerticalAlignment.Center; kap.Children.Add(sp); NaSrodek(kap, W, h); guzik.Focus();
        }
    }
}
