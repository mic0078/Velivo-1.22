using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // foldery wzięte za osłonę w całości: Orbit pamięta, które programy w nich zna, i mówi o nowych
    static class FolderyTarczy
    {
        public sealed class Fol { public string Sciezka { get; set; } public int Poziom { get; set; } internal bool Program => Sciezka.EndsWith(".exe", StringComparison.OrdinalIgnoreCase); public List<string> Znane { get; set; } = new List<string>(); }
        internal static string Plik = Path.Combine(Dziennik.Folder, "tarcza.json"); static List<Fol> l; static readonly object _kl = new object();
        internal static List<Fol> Lista { get { lock (_kl) { if (l == null) { try { if (File.Exists(Plik)) l = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Fol>>(File.ReadAllText(Plik, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { Dziennik.Blad(ex, "tarcza"); } if (l == null) l = new List<Fol>(); l.RemoveAll(x => string.IsNullOrEmpty(x?.Sciezka) || x.Znane == null); } return l.ToList(); } } }
        internal static void Ustaw(string folder, int poziom, IEnumerable<string> znane) { var _ = Lista; lock (_kl) { l.RemoveAll(x => x.Sciezka.Equals(folder, StringComparison.OrdinalIgnoreCase)); if (poziom != Zapora.Bez) l.Add(new Fol { Sciezka = folder, Poziom = poziom, Znane = znane.ToList() }); Zapisz(); } }
        static void Zapisz() { try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "tarcza"); } }
        internal static bool Windows(string p) { var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\"; return (p.TrimEnd('\\') + "\\").StartsWith(win, StringComparison.OrdinalIgnoreCase); }
        // programy w folderze i podfolderach; miejsca bez dostępu i dowiązania pomija
        internal static List<string> Programy(string folder)
        {
            var r = new List<string>(); var kolej = new Stack<string>(); kolej.Push(folder); while (kolej.Count > 0 && r.Count < 3000)
            {
                var f = kolej.Pop(); try { r.AddRange(Directory.GetFiles(f, "*.exe").Where(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))); foreach (var d in Directory.GetDirectories(f)) if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0 && !Windows(d)) kolej.Push(d); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return r;
        }
        // program to często kilka plików: przeglądarkę otwiera mały plik, a z internetem łączy się inny obok niego. Osłona obejmuje jego własny folder, o ile nie mieszka w nim inny znany program
        internal static List<string> Rodzina(string glowny, IEnumerable<string> innePliki)
        {
            var r = new List<string> { glowny }; string f = Path.GetDirectoryName(glowny); var wspolne = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments }.Select(Environment.GetFolderPath).Concat(new[] { Path.GetDirectoryName(typeof(FolderyTarczy).Assembly.Location) }).ToList();
            bool wlasny = f != null && f.Length > 3 && !Windows(f) && !wspolne.Any(x => x.Length > 0 && (x + "\\").StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase)) && !Path.GetFileName(f).Equals("Downloads", StringComparison.OrdinalIgnoreCase) && !innePliki.Any(p => p.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase) && !p.Equals(glowny, StringComparison.OrdinalIgnoreCase) && !Path.GetFileNameWithoutExtension(p).EndsWith("_proxy", StringComparison.OrdinalIgnoreCase));
            // strona „zainstalowana” jako program: skrót wskazuje chrome_proxy.exe, a działa chrome.exe obok
            if (Path.GetFileNameWithoutExtension(glowny).EndsWith("_proxy", StringComparison.OrdinalIgnoreCase)) { var wl = Path.Combine(f ?? "", Path.GetFileNameWithoutExtension(glowny).Substring(0, Path.GetFileNameWithoutExtension(glowny).Length - 6) + ".exe"); if (File.Exists(wl)) r.Add(wl); }
            if (wlasny) { var l = Programy(f); if (l.Count <= 200) r.AddRange(l); } return r.Where(p => !Path.GetFileName(p).Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        // działające procesy tych programów razem ze wszystkim, co uruchomiły
        internal static Func<List<string>, Dictionary<uint, string>> Drzewo = pliki =>
        {
            var sa = new HashSet<string>(pliki, StringComparer.OrdinalIgnoreCase); var nazwy = new HashSet<string>(pliki.Select(Path.GetFileNameWithoutExtension), StringComparer.OrdinalIgnoreCase); var d = new Dictionary<uint, string>(); foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p) if (nazwy.Contains(p.ProcessName)) { var s = Win.PlikProcesu((uint)p.Id); if (sa.Contains(s)) d[(uint)p.Id] = s; }
            if (d.Count == 0) return d; var rodzice = GlosProgramu.Rodzice(); for (bool nowe = true; nowe;) { nowe = false; foreach (var x in rodzice) if (!d.ContainsKey(x.Key) && d.ContainsKey(x.Value)) { d[x.Key] = Win.PlikProcesu(x.Key); nowe = true; } } foreach (var k in d.Where(x => x.Value == "").Select(x => x.Key).ToList()) d.Remove(k); return d;
        };
    }

    static class Tarcza1
    {
        // odinstalowanie: sieć wraca zawsze; osłony założone w Orbicie tylko wtedy, gdy użytkownik tak zdecyduje, bo bez Orbita nie miałby gdzie ich zdjąć
        internal static int Odinstaluj()
        {
            Sluza.Zakoncz(); try { var l = Zapora.Czyta().Values.Where(x => x.ZOrbita).Select(x => x.Sciezka).ToList(); if (l.Count > 0 && MessageBox.Show(Tr("Programy odcięte w Orbicie od internetu: ") + l.Count + ".\n\n" + Tr("Przywrócić im internet i sieć domową? Windows zapyta o zgodę."), "Velivo Orbit", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { Sluza.Zrob(new[] { "TARCZA", "0" }.Concat(l).ToArray()); using (var ja = System.Security.Principal.WindowsIdentity.GetCurrent()) Sluza.Zrob(new[] { "STRONY", ja.User.Value, "0" }.Concat(l).ToArray()); Sluza.Zakoncz(); } } catch (Exception ex) { Dziennik.Blad(ex, "odinstalowanie"); } return 0;
        }
    }

    // 🛡 Tarcza: który program ma internet i sieć domową (makieta właściciela 2026-12-28: „jak tarcza na Star Treku”). Trzy osłony: bez, przed internetem, pełna. Listy zostają tylko na tym komputerze
    sealed partial class Okno
    {
        sealed class Chroniony { internal string Nazwa, Folder; internal Rzecz R; internal List<string> Pliki; internal int Poziom, BezOslony; internal bool Zapisany; internal DateTime Dodano; internal string Klucz => Folder ?? Pliki[0]; }
        volatile Dictionary<string, Zapora.Wpis> oslony; bool zaporaDziala = true, oslonyCzyta, tarczaPracuje, tarczaTylko; string tarczaSzuka = "", tarczaCzeka; double tarczaY; Action poOslonach; readonly List<FileSystemWatcher> straze = new List<FileSystemWatcher>();

        void CzytajOslony(Action potem)
        {
            poOslonach += potem; if (oslonyCzyta) return; oslonyCzyta = true; ThreadPool.QueueUserWorkItem(_ =>
            {
                Dictionary<string, Zapora.Wpis> d = null; bool dziala = false; try { d = Zapora.Czyta(); dziala = Zapora.Dziala(); brakPlikow = new HashSet<string>(d.Where(x => x.Value.Poziom > 0 && !File.Exists(x.Value.Sciezka)).Select(x => x.Key)); } catch (Exception ex) { Dziennik.Blad(ex, "zapora"); }   // usługa Zapory wyłączona albo zablokowana: mówimy to słowami w oknie
                Dispatcher.BeginInvoke(new Action(() => { oslonyCzyta = false; oslony = d ?? new Dictionary<string, Zapora.Wpis>(); zaporaDziala = dziala; var p = poOslonach; poOslonach = null; p?.Invoke(); }));
            });
        }
        volatile HashSet<string> brakPlikow = new HashSet<string>();   // o pliki pytamy tylko w tle: śpiący albo sieciowy dysk nie może zatrzymać okna
        string SkrotOslon() => oslony == null ? "" : zaporaDziala + "|" + brakPlikow.Count + "|" + string.Join("|", oslony.Select(x => x.Key + x.Value.Poziom));
        int PoziomPliku(string p) => oslony != null && oslony.TryGetValue(Zapora.Norm(p), out var x) ? x.Poziom : 0;
        // null = to nie jest program z własnym plikiem .exe (na przykład aplikacja ze sklepu)
        Chroniony DlaTarczy(Rzecz r)
        {
            if (!r.Program || r.Cel.Length < 4 || r.Cel[1] != ':' || !r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || FolderyTarczy.Windows(r.Cel)) return null; var n = Krotka(r.Nazwa).Split('\n')[0];
            // program uruchamiany przez własny aktualizator ma po każdej aktualizacji nowy folder, więc osłona obejmuje cały jego folder
            if (PrzezAktualizator(r) != null) { var f = System.IO.Path.GetDirectoryName(r.Cel); return new Chroniony { Nazwa = n, R = r, Folder = f, Pliki = null, Dodano = r.Dodano }; }
            return new Chroniony { Nazwa = n, R = r, Pliki = new List<string> { r.Cel }, Poziom = PoziomPliku(r.Cel), Dodano = r.Dodano };
        }
        List<Chroniony> SpisTarczy()
        {
            var l = new List<Chroniony>(); var foldery = FolderyTarczy.Lista; var wFolderach = new HashSet<string>(foldery.SelectMany(f => f.Znane).Select(Zapora.Norm)); var byly = new HashSet<string>(); var programy = Wszystko.Select(DlaTarczy).Where(x => x != null).ToList();
            foreach (var f in foldery.Where(f => f.Program)) { byly.Add(Zapora.Norm(f.Sciezka)); var p = programy.FirstOrDefault(x => x.Folder == null && x.Pliki[0].Equals(f.Sciezka, StringComparison.OrdinalIgnoreCase)); var n = System.IO.Path.GetFileNameWithoutExtension(f.Sciezka); l.Add(new Chroniony { Nazwa = p?.Nazwa ?? n, R = p?.R ?? new Rzecz { Id = "tarcza:" + f.Sciezka.ToLowerInvariant(), Nazwa = n, Otworz = f.Sciezka, Cel = f.Sciezka, Program = true }, Pliki = new[] { f.Sciezka }.Union(f.Znane, StringComparer.OrdinalIgnoreCase).ToList(), Poziom = PoziomPliku(f.Sciezka), Zapisany = true, Dodano = p?.Dodano ?? default(DateTime) }); }
            foreach (var f in foldery.Where(f => !f.Program)) { var p = programy.FirstOrDefault(x => x.Folder != null && x.Folder.Equals(f.Sciezka, StringComparison.OrdinalIgnoreCase)); int bez = f.Znane.Count(x => PoziomPliku(x) < f.Poziom); l.Add(new Chroniony { Nazwa = p?.Nazwa ?? Tr("Folder: ") + NazwaFolderu(f.Sciezka), R = p?.R, Folder = f.Sciezka, Pliki = f.Znane, Poziom = bez == f.Znane.Count ? 0 : f.Poziom, BezOslony = bez, Zapisany = true }); byly.Add(f.Sciezka.ToLowerInvariant()); }
            foreach (var p in programy) if (byly.Add(p.Folder?.ToLowerInvariant() ?? Zapora.Norm(p.Pliki[0]))) l.Add(p);
            if (oslony != null) foreach (var x in oslony) if (!wFolderach.Contains(x.Key) && byly.Add(x.Key)) l.Add(new Chroniony { Nazwa = System.IO.Path.GetFileNameWithoutExtension(x.Value.Sciezka), R = Wszystko.FirstOrDefault(r => r.Program && Zapora.Norm(r.Cel) == x.Key) ?? new Rzecz { Id = "tarcza:" + x.Key, Nazwa = System.IO.Path.GetFileNameWithoutExtension(x.Value.Sciezka), Otworz = x.Value.Sciezka, Cel = x.Value.Sciezka, Program = true }, Pliki = new List<string> { x.Value.Sciezka }, Poziom = x.Value.Poziom });
            return l;
        }
        // za osłoną zawsze na początku, dalej według wybranej kolejności
        IEnumerable<Chroniony> UlozTarcze(IEnumerable<Chroniony> l) { var a = l.OrderByDescending(x => x.Poziom > 0); return U.TarczaKolej == 1 ? a.ThenByDescending(x => x.Dodano).ThenBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase) : a.ThenBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase); }
        string KolejTarczy => Tr(U.TarczaKolej == 1 ? "Ostatnio dodane" : "Nazwa A–Z"); void ZmienKolejTarczy() { U.TarczaKolej = 1 - U.TarczaKolej; Zapisz(); }
        void IkonaDo(Image im, Chroniony x) { RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); if (x.R == null) { im.Tag = x; im.Source = Kolo.Rysunek("folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(x.Folder == null ? "" : NazwaFolderu(x.Folder), null)); return; } im.Tag = x; im.Source = x.R.Ikona ?? Kolo.Rysunek("programy"); if (x.R.Ikona == null) DajIkone(x.R, i => { if (i != null && ReferenceEquals(im.Tag, x)) im.Source = i; }); }   // wiersz mógł już dostać inny program

        // ---------- lista ----------
        internal void OtworzTarcze()
        {
            Zrobil(Rada.Tarcza); Dzwiek.Graj("menu"); Nakladka(); tarczaWidac = true; tarczaY = 0; tarczaSzuka = ""; string stan = SkrotOslon(); poZamknieciu = () => { tarczaWidac = false; if (WidacSiec && stan != SkrotOslon()) Rysuj(null, false); }; RysujTarcze(true); void Odswiez() { if (ListaTarczyWidac) RysujTarcze(false); } CzytajOslony(() => { if (stan == SkrotOslon()) return; if (elipsaRusza) poElipsie = Odswiez; else Odswiez(); }); PierwszyRaz("tarcza", true);
        }
        // odczyt albo zmiana kończy się w tle: odświeżamy tylko samą listę, nigdy pytanie ani wybór, które użytkownik zdążył na niej otworzyć
        UIElement listaTarczy; bool ListaTarczyWidac => tarczaWidac && listaTarczy != null && nakladka.Children.Contains(listaTarczy);
        static readonly string[] _osRys = { "internet", "dom", "p-klodka" }, _osNazwa = { "Internet i sieć domowa", "Tylko sieć domowa", "Odcięty od wszystkiego" };
        string StanTarczy(out Brush kolor, out bool gruby) { gruby = tarczaPracuje || !zaporaDziala; kolor = tarczaPracuje ? Kolo.Mieta : zaporaDziala ? Kolo.Szary : PanelWindows.Barwa(0xFFFF6B81); return tarczaPracuje ? tarczaCzeka : zaporaDziala ? Tr("Zapora Windows włączona, osłony działają. Lista zostaje tylko na tym komputerze.") : Tr("Zapora Windows jest wyłączona, więc osłony teraz nie działają"); }
        void PrzywrocWszystkim() { var pl = oslony.Values.Where(q => q.Poziom > 0).Select(q => q.Sciezka).ToList(); Pytanie(Tr("Opuścić tarczę? Wszystkie programy odzyskają internet i sieć domową."), Tr("Opuść tarczę"), () => Osloni(Tr("Wszystkie programy"), pl, 0, null, true)); }
        void WlaczZapore() { ZamknijNakladke(); Strona("=control.exe /name Microsoft.WindowsFirewall"); }
        void RysujTarcze(bool wjazd)
        {
            if (WElipsie) { RysujElipse(wjazd); return; } oknoElipsy = null;
            const double W = 1120, H = 828, Sz = (W - 122) / 2; var wsz = SpisTarczy(); int za = oslony?.Count(x => x.Value.Poziom > 0) ?? 0; PanelSieci(W, H, Tr(za > 0 ? "Tarcza podniesiona" : "Tarcza opuszczona"), (oslony == null ? Tr("Sprawdzam Zaporę Windows…") : Tr("Programy za osłoną: ") + za) + ". " + Tr("Przy każdym programie kliknij jedną z trzech kul."), ObrazTarczy(za > 0 ? 1 : -1, Kolo.Rysunek("internet")), ZamknijNakladke, out var Na, SkalaOkna(H)); listaTarczy = nakladka.Children[0];
            if (wjazd && za > 0) { var im = nakladka.Children.OfType<Viewbox>().SelectMany(v => ((Grid)v.Child).Children.OfType<Canvas>()).SelectMany(c => c.Children.OfType<Image>()).First(); var sk = new ScaleTransform(0.6, 0.6, 48, 48); im.RenderTransform = sk; var an = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } }; sk.BeginAnimation(ScaleTransform.ScaleXProperty, an); sk.BeginAnimation(ScaleTransform.ScaleYProperty, an); }
            Button Duzy(string t, string rys, Action a) { var b = LadB(t, rys, a, true, 50, 18); return b; } var d1 = Duzy(Tr("Dodaj program"), "o-dodaj", WybierzProgramy); var d2 = Duzy(Tr("Dodaj cały folder"), "folder:" + U.Foldery + ":+", WskazFolderTarczy); Na(d1, 52, 122, false); Na(d2, 52 + Szer(d1) + 14, 122, false); if (wjazd) d1.Loaded += (s, e) => d1.Focus();
            var (linia, x) = PoleSzukania("Szukaj programu"); linia.Width = 340; linia.Height = 50; linia.CornerRadius = new CornerRadius(25); x.Text = tarczaSzuka; Na(linia, 52, 122, true);
            double lx = 52; for (int i = 0; i < 3; i++) { var im = new Image { Source = Kolo.Rysunek(_osRys[i]), Width = 26, Height = 26 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Na(im, lx, 184, false); var n = NapisOkna(Tr(_osNazwa[i]), 16, false, Kolo.Napis, 0); Na(n, lx + 34, 186, false); lx += 34 + Szer(n) + 34; }
            const double RzT = 57, LH = 8 * RzT;   // niskie paski jak w zarządcy programów: szesnaście naraz zamiast ośmiu (właściciel 2026-12-28)
            var pole1 = new Canvas(); Na(pole1, 52, 222, false); Spis sp = null; Button nizej = null, wyzej = null; var pusto = NapisOkna("", 19, false, Kolo.Szary, 0);
            void Lista()
            {
                pole1.Children.Clear(); var l = UlozTarcze(wsz.Where(q => (!tarczaTylko || q.Poziom > 0) && (tarczaSzuka == "" || Ma(q.Nazwa, tarczaSzuka)))).ToList(); if (l.Count == 0) { pusto.Text = Tr(tarczaTylko ? "Żaden program nie jest za osłoną" : "Nie ma takiego programu. Możesz go wskazać na dysku: Dodaj program"); Canvas.SetTop(pusto, 40); pole1.Children.Add(pusto); }
                sp = new Spis((l.Count + 1) / 2, RzT, W - 104, LH, tarczaY, i => { var c = new Canvas(); for (int j = 0; j < 2 && i * 2 + j < l.Count; j++) { var e = WierszTarczy(l[i * 2 + j], Sz); Canvas.SetLeft(e, j * (Sz + 18)); Canvas.SetTop(e, 3); c.Children.Add(e); } return c; }, 1); ((Canvas)sp.Content).VerticalAlignment = VerticalAlignment.Top; pole1.Children.Add(sp); void St() { tarczaY = sp.Teraz; nizej?.Czynny(sp.VerticalOffset < sp.ScrollableHeight - 1 && (l.Count + 1) / 2 * RzT > LH); wyzej?.Czynny(sp.VerticalOffset > 1); } sp.ScrollChanged += (s, e) => St(); sp.Loaded += (s, e) => St();
            }
            x.TextChanged += (s, e) => { tarczaSzuka = x.Text.Trim(); tarczaY = 0; Lista(); };
            var rz = new[] { Przycisk(Tr("Wszystkie"), 17, () => { tarczaTylko = false; tarczaY = 0; RysujTarcze(false); }, !tarczaTylko), Przycisk(Tr("Za osłoną"), 17, () => { tarczaTylko = true; tarczaY = 0; RysujTarcze(false); }, tarczaTylko), Przycisk(KolejTarczy, 17, () => { ZmienKolejTarczy(); tarczaY = 0; RysujTarcze(false); }, false), wyzej = Przycisk(Tr("Wyżej"), 17, () => sp.Przesun(-7), false), nizej = Przycisk(Tr("Niżej"), 17, () => sp.Przesun(7), false) };
            double bx = 52; for (int i = 0; i < rz.Length; i++) { if (i == 3) bx += 28; rz[i].Height = 46; Na(rz[i], bx, 690, false); bx += Szer(rz[i]) + 12; } if (za > 0) { var p = Przycisk(Tr("Przywróć wszystkim"), 17, PrzywrocWszystkim, false); p.Height = 46; Na(p, 52, 690, true); }
            Lista(); Na(new Przewijany(NapisOkna(StanTarczy(out var kolor, out bool gruby), 17, gruby, kolor, 0), zaporaDziala ? W - 260 : 620), 56, H - 68, false);
            if (!zaporaDziala && !tarczaPracuje) { var b = Przycisk(Tr("Włącz Zaporę Windows"), 17, WlaczZapore, true); b.Height = 50; Na(b, 190, H - 82, true); }
        }
        FrameworkElement WierszTarczy(Chroniony x, double sz)
        {
            var g = new Grid { Width = sz, Height = 51 }; g.Children.Add(new Border { CornerRadius = new CornerRadius(25.5), Background = Kolo.TloProgram, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }); var c = new Canvas(); g.Children.Add(c); void N(FrameworkElement e, double a, double b) { Canvas.SetLeft(e, a); Canvas.SetTop(e, b); c.Children.Add(e); }
            var im = new Image { Width = 36, Height = 36 }; IkonaDo(im, x); N(im, 18, 7.5); double nw = sz - 66 - 156; var n = Lad(x.Nazwa, 17, true); N(new Przewijany(n, nw), 66, 4); var (s, kolor) = OpisOslony(x); N(new Przewijany(Lad(s, 13.5, false, kolor), nw), 66, 26);
            for (int i = 0; i < 3; i++) N(KulaOslony(x, i, 41), sz - 150 + i * 47, 5); return g;
        }
        (string, Brush) OpisOslony(Chroniony x)
        {
            bool jest = x.Pliki == null || x.Folder != null || oslony == null || x.Poziom == 0 || !brakPlikow.Contains(Zapora.Norm(x.Pliki[0]));
            return (!jest ? Tr("Tego programu już tu nie ma") : (x.Poziom == 0 ? Tr("Ma internet i sieć domową") : Tr(_osNazwa[x.Poziom])) + (x.Folder != null && x.Poziom > 0 ? ", " + Tr("programów: ") + x.Pliki.Count : "") + (x.BezOslony > 0 && x.Poziom > 0 ? ", " + Tr("bez osłony: ") + x.BezOslony : ""), x.Poziom == 0 ? Kolo.Mieta : PanelWindows.Barwa(x.Poziom == 1 ? Zol : Pom));
        }
        // jedna z trzech kul przy programie
        Kolo KulaOslony(Chroniony x, int p, double d) { var k = KulaOslony(() => x, p, d); StanKuli(k, x, p); return k; }
        void StanKuli(Kolo k, Chroniony x, int p) { bool on = oslony != null && x.Poziom == p; k.BorderBrush = on ? Kolo.Mieta : Kolo.Linia; k.Tag = on ? 3.0 : 1.0; ((UIElement)k.Content).Opacity = on ? 1 : 0.5; System.Windows.Automation.AutomationProperties.SetName(k, x.Nazwa + ": " + Tr(_osNazwa[p])); }
        Kolo KulaOslony(Func<Chroniony> kto, int p, double d)
        {
            var k = new Kolo(d, Kolo.TloMiejsce, Kolo.Linia); k.Sama(Kolo.Rysunek(_osRys[p]), Tr(_osNazwa[p]), d * 0.61); k.ToolTip = Listwa.Dymek(Tr(_osNazwa[p])); k.Click += (q, e) => { var x = kto(); if (oslony != null && (x.Poziom != p || x.BezOslony > 0 || p > 0 && !x.Zapisany)) OsloniWszystko(x.Nazwa, new List<Chroniony> { x }, p); }; return k;
        }

        // ---------- dodawanie ----------
        void WybierzProgramy()
        {
            Dzwiek.Graj("menu"); var zazn = new HashSet<string>(); string szuka = ""; double y1 = 0; var wsz = SpisTarczy().Where(x => x.Pliki == null || x.Folder == null).ToList(); string Kl(Chroniony x) => x.Folder ?? x.Pliki[0]; if (WElipsie) { WybierzWElipsie(wsz, Kl); return; } Rysuj2(true);
            void Rysuj2(bool pierwszy)
            {
                const double W = 1120, H = 805, Rz = 57, LH = 9 * Rz, Sz = (W - 122) / 2; PanelSieci(W, H, Tr("Które programy?"), Tr("Zaznacz jeden albo kilka. Orbit zna już Twoje programy, nie trzeba szukać plików."), null, () => RysujTarcze(false), out var Na, SkalaOkna(H)); var (linia, x) = PoleSzukania("Szukaj programu"); linia.Width = 340; linia.Height = 50; linia.CornerRadius = new CornerRadius(25); x.Text = szuka; Na(linia, 52, 124, false); if (pierwszy) x.Loaded += (s, e) => x.Focus();
                var ko = Przycisk(KolejTarczy, 17, () => { ZmienKolejTarczy(); y1 = 0; Rysuj2(false); }, false); ko.Height = 50; Na(ko, 406, 124, false); var zd = LadB(Tr("Nie ma go tutaj, wskażę na dysku"), "dyski", WskazProgramTarczy, false, 50, 17); Na(zd, 52, 124, true); var pole1 = new Canvas(); Na(pole1, 52, 196, false); Spis sp = null; var ile = NapisOkna("", 18, true, Kolo.Mieta, 0); Na(ile, 56, H - 70, false);
                var da = Przycisk(Tr("Dalej"), 18, () => { var l = wsz.Where(q => zazn.Contains(Kl(q))).ToList(); if (l.Count > 0) JakaOslona(l); }, true); da.Height = 50; da.MinWidth = 120; Na(da, 184, H - 82, true); void Stan() { ile.Text = zazn.Count == 0 ? "" : Tr("Zaznaczone: ") + zazn.Count; da.Czynny(zazn.Count > 0); } Stan(); var wy = Przycisk(Tr("Wyżej"), 17, () => sp.Przesun(-9), false); var ni = Przycisk(Tr("Niżej"), 17, () => sp.Przesun(9), false); foreach (var b in new[] { wy, ni }) b.Height = 46; Na(wy, 420, H - 80, false); Na(ni, 420 + Szer(wy) + 12, H - 80, false);
                void Lista()
                {
                    pole1.Children.Clear(); var l = UlozTarcze(wsz.Where(q => szuka == "" || Ma(q.Nazwa, szuka))).ToList(); if (l.Count == 0) { var pu = NapisOkna(Tr("Nie ma takiego programu na liście"), 19, false, Kolo.Szary, 0); Canvas.SetTop(pu, 40); pole1.Children.Add(pu); }
                    sp = new Spis((l.Count + 1) / 2, Rz, W - 104, LH, y1, i => { var c = new Canvas(); for (int j = 0; j < 2 && i * 2 + j < l.Count; j++) { var e = Wybor1(l[i * 2 + j]); Canvas.SetLeft(e, j * (Sz + 18)); Canvas.SetTop(e, 3); c.Children.Add(e); } return c; }, 1); ((Canvas)sp.Content).VerticalAlignment = VerticalAlignment.Top; pole1.Children.Add(sp); void Str() { y1 = sp.Teraz; ni.Czynny(sp.VerticalOffset < sp.ScrollableHeight - 1); wy.Czynny(sp.VerticalOffset > 1); } sp.ScrollChanged += (s, e) => Str(); sp.Loaded += (s, e) => Str();
                }
                Button Wybor1(Chroniony q)
                {
                    Button b = null; Border pt = null; void Zn() { bool on = zazn.Contains(Kl(q)); b.BorderBrush = on ? Kolo.Mieta : Kolo.Linia; pt.Opacity = on ? 1 : 0; System.Windows.Automation.AutomationProperties.SetItemStatus(b, on ? Tr("Zaznaczone") : ""); } b = Przycisk("", 19, () => { if (!zazn.Remove(Kl(q))) zazn.Add(Kl(q)); Dzwiek.Graj("wiecej", 3); Zn(); Stan(); }, false); b.Template = _kafel; b.Width = Sz; b.Height = 51; b.Padding = new Thickness(18, 0, 16, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; System.Windows.Automation.AutomationProperties.SetName(b, q.Nazwa);
                    var p = new DockPanel { Width = Sz - 36, LastChildFill = true }; var ob = new Grid { Width = 28, Height = 28 }; ob.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Kolo.Linia, StrokeThickness = 2 }); ob.Children.Add(pt = Ptaszek(28)); DockPanel.SetDock(ob, Dock.Right); p.Children.Add(ob); var im = new Image { Width = 36, Height = 36, Margin = new Thickness(0, 0, 12, 0) }; IkonaDo(im, q); p.Children.Add(im); var n = Lad(q.Nazwa, 17, true); n.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(new Przewijany(n, Sz - 130)); b.Content = p; Zn(); return b;
                }
                x.TextChanged += (s, e) => { szuka = x.Text.Trim(); y1 = 0; Lista(); }; Lista();
            }
        }
        void ZWyboru() { while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); Rysuj(null, true); }
        void WskazProgramTarczy() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Który program osłonić?"), Kazdy = true, Wybor = r =>
        {
            if (r.Folder) return; var p = !string.IsNullOrEmpty(r.Cel) && r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? r.Cel : r.Otworz; if (!p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { Powiedz(Tr("To nie jest program. Wskaż plik z końcówką .exe albo skrót programu")); return; } ZWyboru();
            var x = new Rzecz { Id = "tarcza:" + Zapora.Norm(p), Nazwa = System.IO.Path.GetFileNameWithoutExtension(p), Otworz = p, Cel = p, Program = true }; OknoTarczy(); JakaOslona(new List<Chroniony> { new Chroniony { Nazwa = x.Nazwa, R = x, Pliki = new List<string> { p }, Poziom = PoziomPliku(p) } });
        } }, null);
        void WskazFolderTarczy() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Który folder osłonić?"), Kazdy = true, Cel = true, Tak = Tr("Ten folder"), Wybor = r => { if (!r.Folder) return; var f = SciezkaFolderu(r); if (f == null || f.Length <= 3 || FolderyTarczy.Windows(f)) { Powiedz(Tr("Cały dysk i folder Windows zostają bez osłony, bo komputer przestałby działać dobrze. Wybierz folder programu")); return; } ZWyboru(); OknoTarczy(); JakaOslona(new List<Chroniony> { new Chroniony { Nazwa = Tr("Folder: ") + NazwaFolderu(f), Folder = f } }); } }, null);
        void OknoTarczy() { if (tarczaWidac) return; Nakladka(); tarczaWidac = true; poZamknieciu = () => { tarczaWidac = false; if (WidacSiec) Rysuj(null, false); }; if (oslony == null) CzytajOslony(null); }
        // z menu programu na planecie: „Dostęp do sieci”
        void DostepDoSieci(Chroniony x) { OknoTarczy(); JakaOslona(new List<Chroniony> { x }, true); }
        void JakaOslona(List<Chroniony> l, bool zPlanety = false)
        {
            const double W = 1300, H = 800; int nr = ++oslonaNr; bool wjazd = zPlanety; Dzwiek.Graj("menu"); void Rys()
            {
                var x = l[0]; ImageSource znak = x.R != null ? x.R.Ikona ?? Kolo.Rysunek("programy") : Kolo.Rysunek("folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(NazwaFolderu(x.Folder), null)); if (l.Count > 1) znak = Kolo.Rysunek("programy"); int plikow = l.Sum(q => q.Pliki?.Count ?? 0); bool liczy = l.Any(q => q.Pliki == null);
                var opis = l.Count > 1 ? string.Join(", ", l.Select(q => q.Nazwa)) : x.Nazwa; if (l.Any(q => q.Folder != null)) opis += ". " + (liczy ? Tr("Szukam programów w środku…") : Tr("Programy w środku i w podfolderach: ") + plikow); int teraz = l.All(q => q.Poziom == l[0].Poziom) ? l[0].Poziom : -1; void Wroc() { oslonaNr++; if (zPlanety) ZamknijNakladke(); else RysujTarcze(false); } void Wybor(int p) { if (zPlanety) ZamknijNakladke(); OsloniWszystko(l.Count == 1 ? x.Nazwa : Tr("Programy: ") + l.Count, l, p); if (!zPlanety) RysujTarcze(false); }
                string dol = !liczy && plikow == 0 ? Tr("W tym folderze nie ma żadnego programu") : zPlanety ? Tr("Wszystkie osłony znajdziesz w Ustawienia, Internet i sieć, Tarcza") : Tr("Ten sam wybór otwiera się po kliknięciu programu na planecie: Dostęp do sieci");
                var co = new[] { (1, "Osłona przed internetem", "Bez internetu. W domu działa dalej: drugi komputer, dysk sieciowy, telewizor."), (2, "Pełna osłona", "Bez internetu i bez sieci domowej. Program działa tylko na tym komputerze."), (0, "Bez osłony", "Ma internet i sieć domową, jak przed osłoną.") };
                if (WElipsie) { OslonaWElipsie(wjazd, znak, opis, teraz, !liczy && plikow > 0, co, Wybor, dol, Wroc); wjazd = false; return; }
                PanelSieci(W, H, Tr("Jaka osłona?"), opis, znak, Wroc, out var Na, SkalaOkna(H) * 0.87); double kol = (W - 104) / 3;
                for (int i = 0; i < 3; i++)
                {
                    var (p, t, o) = co[i]; double cx = 52 + (i + 0.5) * kol; var im = new Image { Source = ObrazTarczy(p, znak), Width = 270, Height = 270 }; var b = new Button { Template = _goly, Content = im, Width = 290, Height = 290, Cursor = System.Windows.Input.Cursors.Hand, FocusVisualStyle = null, RenderTransformOrigin = new Point(0.5, 0.5), IsEnabled = !liczy && plikow > 0, Opacity = !liczy && plikow > 0 ? 1 : 0.45 }; void Nad() => b.RenderTransform = b.IsMouseOver || b.IsKeyboardFocused ? new ScaleTransform(1.07, 1.07) : null; b.MouseEnter += (s, e) => Nad(); b.MouseLeave += (s, e) => Nad(); b.IsKeyboardFocusedChanged += (s, e) => Nad(); System.Windows.Automation.AutomationProperties.SetName(b, Tr(t));
                    b.Click += (s, e) => Wybor(p); Na(b, cx - 145, 142, false); if (i == 0) b.Loaded += (s, e) => b.Focus();
                    var ty = Kolo.T(Tr(t), 24, null, teraz == p ? Kolo.Mieta : null); ty.Width = kol - 20; Na(ty, cx - ty.Width / 2, 446, false); var op = Kolo.T((teraz == p ? Tr("Tak jest teraz") + ". " : "") + Tr(o), 18, FontWeights.Normal, Kolo.Szary); op.Width = kol - 44; Na(op, cx - op.Width / 2, 486, false);
                }
                var pas = new Border { Width = W - 104, Height = 58, CornerRadius = new CornerRadius(29), Background = Kolo.TloPola, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }; var dn = Kolo.T(dol, 18, FontWeights.Normal); dn.TextWrapping = TextWrapping.NoWrap; pas.Child = new Przewijany(dn) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) }; Na(pas, 52, 610, false);
                Na(new Przewijany(NapisOkna(Tr("Osłona zostaje na stałe, także bez Orbita. Windows pyta o zgodę raz."), 17, false, Kolo.Szary, 0), W - 260), 56, H - 68, false);
            }
            Rys(); if (oslony == null) CzytajOslony(() => { foreach (var q in l) if (q.Pliki != null && q.Folder == null) q.Poziom = PoziomPliku(q.Pliki[0]); if (nr == oslonaNr && tarczaWidac) Rys(); });
            if (l.Any(q => q.Pliki == null)) ThreadPool.QueueUserWorkItem(_ => { var r = l.Where(q => q.Pliki == null).Select(q => (q, FolderyTarczy.Programy(q.Folder))).ToList(); Dispatcher.BeginInvoke(new Action(() => { foreach (var (q, p) in r) { q.Pliki = p; q.Poziom = FolderyTarczy.Lista.FirstOrDefault(f => f.Sciezka.Equals(q.Folder, StringComparison.OrdinalIgnoreCase))?.Poziom ?? 0; } if (nr == oslonaNr && tarczaWidac) Rys(); })); });
        }
        int oslonaNr;

        // ---------- zmiana ----------
        void OsloniWszystko(string nazwa, List<Chroniony> l, int poziom)
        {
            // przy każdej zmianie pliki szukane są na nowo: w folderze mogły przybyć programy, a program mógł się zaktualizować
            var inne = Wszystko.Where(r => r.Program && r.Cel.Length > 3 && r.Cel[1] == ':').Select(r => r.Cel).ToList(); ThreadPool.QueueUserWorkItem(_ => { var z = l.Select(x => (x, (x.Folder != null ? FolderyTarczy.Programy(x.Folder) : FolderyTarczy.Rodzina(x.Pliki[0], inne)).ToList())).ToList(); Dispatcher.BeginInvoke(new Action(() => { foreach (var (x, p) in z) x.Pliki = (x.Pliki ?? new List<string>()).Union(p, StringComparer.OrdinalIgnoreCase).ToList(); Osloni(nazwa, l.SelectMany(x => x.Pliki).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), poziom, l); })); });
        }
        // foldery - te, które mają być odtąd pilnowane jako całość; komunikat dopiero po sprawdzeniu w Zaporze, że osłona naprawdę jest
        void Osloni(string nazwa, List<string> pliki, int poziom, List<Chroniony> foldery, bool wszystkie = false)
        {
            if (tarczaPracuje) { Powiedz(Tr("Chwileczkę, kończę poprzednią osłonę")); return; } pliki = pliki.Where(p => poziom == 0 || !FolderyTarczy.Windows(p)).ToList(); if (pliki.Count == 0) { Powiedz(Tr("Tu nie ma czego osłonić")); return; }
            tarczaPracuje = true; tarczaCzeka = Tr(Sluza.Dziala() ? "Zmieniam osłonę…" : "Czekam na Twoją zgodę w oknie Windows…"); if (ListaTarczyWidac) RysujTarcze(false);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var blad = Sluza.Zrob(new[] { "TARCZA", poziom.ToString() }.Concat(pliki).ToArray()); Dictionary<string, Zapora.Wpis> d = null; try { d = Zapora.Czyta(); } catch (Exception ex) { Dziennik.Blad(ex, "zapora"); }
                int zle = d == null ? pliki.Count : pliki.Count(p => (d.TryGetValue(Zapora.Norm(p), out var q) ? q.Poziom : 0) != poziom); if (zle == 0) { if (wszystkie) foreach (var f in FolderyTarczy.Lista) FolderyTarczy.Ustaw(f.Sciezka, 0, null); else if (foldery != null) foreach (var f in foldery) FolderyTarczy.Ustaw(f.Klucz, poziom, f.Pliki); }
                var strony = zle == 0 ? OslonStrony(poziom, pliki) : null; var dzialaja = zle > 0 ? new Dictionary<uint, string>() : FolderyTarczy.Drzewo(pliki); bool odNowa = zle == 0 && (dzialaja.Values.Any(p => System.IO.Path.GetFileName(p).Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase)) || SilnikStron.Procesy(pliki).Count > 0); var stare = zle == 0 && poziom > 0 ? new HashSet<int>(Polaczenia.Teraz().Select(x => x.port)) : null;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    tarczaPracuje = false; if (zamyka) return; silnikMowil.Clear(); if (d != null) oslony = d; if (ListaTarczyWidac) RysujTarcze(false); else if (WidacSiec && nakladka.Visibility != Visibility.Visible) Rysuj(null, false); PilnujFolderow();
                    if (zle > 0) MeldujZmiane(Meldunki.Blad, Tr("Osłona się nie zmieniła: ") + nazwa, blad ?? Tr("Windows nie przyjął zmiany dla programów: ") + zle, Tr("Spróbuj ponownie"), () => Osloni(nazwa, pliki, poziom, foldery, wszystkie));
                    else if (strony != null) MeldujZmiane(Meldunki.Blad, Tr("Osłona niepełna: ") + nazwa, Tr("Program jest odcięty, ale strony wyświetlane w nim mogą się łączyć. ") + strony, Tr("Spróbuj ponownie"), () => Osloni(nazwa, pliki, poziom, foldery, wszystkie));
                    else if (odNowa && (foldery?.Count == 1 ? foldery[0].R : null) is var odN) Melduj(Meldunki.Nowe, nazwa, Tr(poziom > 0 ? "Najpierw zapisz to, co w nim piszesz. Osłona zadziała po ponownym otwarciu, tylko ten jeden raz trzeba to zrobić" : "Najpierw zapisz to, co w nim piszesz. Internet wróci po ponownym otwarciu"), Tr(odN != null ? "Otwórz od nowa" : "Zamknij teraz"), () => ZamknijOslonione(nazwa, pliki, odN), ObrazTarczy(Math.Max(poziom, 0), Kolo.Rysunek("programy")));
                    else MeldujZmiane(Meldunki.Gotowe, nazwa, Tr(new[] { "Osłona opuszczona: internet i sieć domowa działają", "Osłona przed internetem podniesiona, sieć domowa działa", "Pełna osłona podniesiona: bez internetu i sieci domowej" }[poziom]));
                    if (zle == 0 && poziom > 0 && !odNowa) SprawdzPrzecieki(nazwa, pliki, stare);
                }));
            });
        }

        // strony wyświetlane w programie wspólnym silnikiem Windows; null = zrobione. Wynik czytamy z rejestru, bo śluza uruchomiona przed aktualizacją Orbita tego polecenia jeszcze nie zna
        static string OslonStrony(int poziom, List<string> pliki)
        {
            string sid; using (var ja = System.Security.Principal.WindowsIdentity.GetCurrent()) sid = ja.User.Value; var co = new[] { "STRONY", sid, poziom.ToString() }.Concat(pliki).ToArray(); string blad = null;
            for (int raz = 0; raz < 2; raz++) { blad = Sluza.Zrob(co); if (SilnikStron.Jest(poziom, pliki)) return null; if (blad != null || Sluza.Stan != 0) break; Sluza.Zrob("KONIEC"); for (int i = 0; i < 50 && Sluza.Dziala(); i++) Thread.Sleep(100); } return blad ?? Tr("Uruchom komputer ponownie i osłoń program jeszcze raz");
        }
        void ZamknijOslonione(string nazwa, List<string> pliki, Rzecz odNowa = null)
        {
            Powiedz(Tr("Zamykam: ") + nazwa); var sa = new HashSet<string>(pliki, StringComparer.OrdinalIgnoreCase); var okna = Win.Otwarte().Where(h => sa.Contains(Win.Program(h))).ToList(); if (okna.Count > 0) Win.Zamknij(okna);
            // przeglądarki i komunikatory po zamknięciu okna zostają przy zegarze, a sam silnik stron w tle, i wtedy strony dalej by się łączyły
            Potem(okna.Count > 0 ? 5000 : 300, () => ThreadPool.QueueUserWorkItem(_ => { foreach (var x in FolderyTarczy.Drzewo(pliki).Where(x => sa.Contains(x.Value)).Select(x => x.Key).Concat(SilnikStron.Procesy(pliki)).ToList()) try { using (var p = Process.GetProcessById((int)x)) p.Kill(); } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is ArgumentException || ex is InvalidOperationException) { } Thread.Sleep(700); bool zyje = FolderyTarczy.Drzewo(pliki).Values.Any(sa.Contains) || SilnikStron.Procesy(pliki).Count > 0; Dispatcher.BeginInvoke(new Action(() => { if (!zamyka && !zyje && odNowa != null) Otworz(odNowa, Srodek()); else if (!zamyka) MeldujZmiane(zyje ? Meldunki.Blad : Meldunki.Gotowe, nazwa, Tr(zyje ? "Nie dał się zamknąć. Zamknij go sam, także przy zegarze" : "Zamknięty. Otwórz go od nowa, a zmiana zadziała")); })); }));
        }
        // przez 30 sekund patrzymy, czy osłonięty program nawiązuje nowe połączenia z internetem: „podniesiona” ma znaczyć, że naprawdę działa
        readonly HashSet<string> silnikMowil = new HashSet<string>(); void PilnujPrzeciekow(string nazwa, string cel) { var f = FolderyTarczy.Lista.FirstOrDefault(x => x.Poziom > 0 && x.Znane.Contains(cel, StringComparer.OrdinalIgnoreCase)); if (f != null) ThreadPool.QueueUserWorkItem(_ => SprawdzPrzecieki(Krotka(nazwa).Split('\n')[0], f.Znane, new HashSet<int>(Polaczenia.Teraz().Select(x => x.port)))); }
        void SprawdzPrzecieki(string nazwa, List<string> pliki, HashSet<int> stare) => ThreadPool.QueueUserWorkItem(_ =>
        {
            var sa = new HashSet<string>(pliki, StringComparer.OrdinalIgnoreCase); for (int i = 0; i < 15 && !zamyka; i++)
            {
                Thread.Sleep(2000); if (PoziomPliku(pliki[0]) == 0) return; var d = FolderyTarczy.Drzewo(pliki).Where(x => sa.Contains(x.Value) || System.IO.Path.GetFileName(x.Value).Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase)).ToDictionary(x => x.Key, x => x.Value); if (d.Count == 0) continue; var zly = Polaczenia.Teraz().Where(x => !stare.Contains(x.port) && d.ContainsKey(x.pid)).FirstOrDefault(); if (zly.pid == 0) continue;
                string pelny = d[zly.pid], plik = System.IO.Path.GetFileName(pelny); bool silnik = plik.Equals(SilnikStron.Silnik, StringComparison.OrdinalIgnoreCase); string pol = null; if (silnik) SilnikStron.Polecenia().TryGetValue(zly.pid, out pol); var pr = SilnikStron.Przyjal(pol);
                // adres tylko wtedy, gdy strony są odcięte: to własne połączenie silnika, a nie strona, którą ktoś otworzył
                Dziennik.Uwaga("tarcza: mimo osłony łączy się " + plik + (silnik ? ", polecenie dla silnika: " + (pr == null ? "nieznane" : pr.Value ? "przyjęte, " + System.Text.RegularExpressions.Regex.Match(pol, @"--utility-sub-type=\S+|--type=\S+").Value + " " + zly.adres : "pominięte") : ""));
                // silnik, który nie słucha polecenia, można odciąć tylko cały, razem z innymi programami, które z niego korzystają: o tym decyduje użytkownik
                if (silnik) { int poz = PoziomPliku(pliki[0]); Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; bool drugi = !silnikMowil.Add(pliki[0] + pr); if (pr == true && drugi) return;
                    // stary silnik został w tle: zwykle wystarczy zamknąć go razem z programem
                    if (pr != true && !drugi) { var rz = Wszystko.FirstOrDefault(x => x.Program && x.Cel.Equals(pliki[0], StringComparison.OrdinalIgnoreCase)); Melduj(Meldunki.Blad, Tr("Strony mimo osłony: ") + nazwa, Tr("W tle działa jeszcze silnik stron sprzed osłony. Zanim klikniesz, zapisz to, co w nim piszesz"), Tr(rz != null ? "Otwórz od nowa" : "Zamknij teraz"), () => ZamknijOslonione(nazwa, pliki, rz)); return; }
                    Melduj(pr == true ? Meldunki.Nowe : Meldunki.Blad, Tr(pr == true ? "Strony odcięte: " : "Strony mimo osłony: ") + nazwa, Tr(pr == true ? "Sam silnik stron Windows nadal łączy się z siecią" : "Wspólny silnik stron Windows nie przyjął osłony"), Tr("Co zrobić?"), () => Pytanie(Tr("Odciąć cały silnik stron? Internet stracą też inne programy, które wyświetlają w sobie strony, na przykład komunikatory."), Tr("Odetnij silnik"), () => Osloni(Tr("Silnik stron Windows"), new List<string> { pelny }, poz, null))); })); return; }
                Dispatcher.BeginInvoke(new Action(() => { if (!zamyka) Melduj(Meldunki.Blad, Tr("Mimo osłony łączy się z internetem: ") + nazwa, Tr("Robi to plik ") + plik + ". " + Tr("Zapisz to, co w nim piszesz, zamknij go całkiem i otwórz od nowa"), Tr("Zamknij teraz"), () => ZamknijOslonione(nazwa, pliki)); })); return;
            }
        });

        // ---------- nowe programy w osłoniętych folderach ----------
        int strazNr; void PilnujFolderow()
        {
            foreach (var f in straze) f.Dispose(); straze.Clear(); var l = FolderyTarczy.Lista.Where(f => !f.Program).ToList(); if (l.Count == 0) return; int nr = ++strazNr;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var nowe = new List<FileSystemWatcher>(); foreach (var f in l) try { if (!Directory.Exists(f.Sciezka)) continue; var s = new FileSystemWatcher(f.Sciezka, "*.exe") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName }; void Zm() => Dispatcher.BeginInvoke(new Action(() => { if (nr == strazNr) ZaChwileSprawdz(); })); s.Created += (a, e) => Zm(); s.Renamed += (a, e) => Zm(); s.Error += (a, e) => Zm(); s.EnableRaisingEvents = true; nowe.Add(s); } catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "tarcza"); }
                Dispatcher.BeginInvoke(new Action(() => { if (nr != strazNr || zamyka) { foreach (var s in nowe) s.Dispose(); return; } straze.AddRange(nowe); ZaChwileSprawdz(); }));
            });
        }
        int sprawdzNr; void ZaChwileSprawdz() { int nr = ++sprawdzNr; Potem(3000, () => { if (nr == sprawdzNr && !zamyka) SprawdzFoldery(); }); }   // instalator dogrywa wiele plików naraz
        readonly object sprawdzaF = new object();   // jedno sprawdzenie naraz, inaczej o tym samym programie byłyby dwa meldunki
        void SprawdzFoldery() => ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (sprawdzaF) foreach (var f in FolderyTarczy.Lista.Where(f => !f.Program))
            {
                if (!Directory.Exists(f.Sciezka)) continue; var znane = new HashSet<string>(f.Znane, StringComparer.OrdinalIgnoreCase); var nowe = FolderyTarczy.Programy(f.Sciezka).Where(p => !znane.Contains(p)).ToList(); if (nowe.Count == 0) continue; FolderyTarczy.Ustaw(f.Sciezka, f.Poziom, f.Znane.Concat(nowe)); var fo = f;
                Dispatcher.BeginInvoke(new Action(() => { if (!zamyka) Melduj(Meldunki.Nowe, Tr("Nowy program bez osłony: ") + (nowe.Count == 1 ? System.IO.Path.GetFileNameWithoutExtension(nowe[0]) : nowe.Count.ToString()), Tr("Jest w osłoniętym folderze ") + NazwaFolderu(fo.Sciezka), Tr("Osłoń"), () => Osloni(nowe.Count == 1 ? System.IO.Path.GetFileNameWithoutExtension(nowe[0]) : NazwaFolderu(fo.Sciezka), nowe, fo.Poziom, null), ObrazTarczy(1, Kolo.Rysunek("programy"))); }));
            }
        });

        // pole siłowe z sześciokątów wokół tego, co chroni; pełna osłona ma drugi, złoty pierścień, a opuszczona tarcza (-1) tylko ślad
        static readonly Dictionary<(int, ImageSource), ImageSource> _tarcze = new Dictionary<(int, ImageSource), ImageSource>();
        internal static ImageSource ObrazTarczy(int poziom, ImageSource co)
        {
            if (_tarcze.TryGetValue((poziom, co), out var o)) return o; if (_tarcze.Count > 60) _tarcze.Clear(); var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 200, 200))));
            double b0 = poziom < 0 ? 124 : 88, k = co.Width > 0 && co.Height > 0 ? Math.Min(b0 / co.Width, b0 / co.Height) : 1, sz = co.Width > 0 ? co.Width * k : b0, wy = co.Height > 0 ? co.Height * k : b0; if (poziom < 0) g.Children.Add(new GeometryDrawing(null, new Pen(Kolo.B(0x705FE3C0), 3) { DashStyle = new DashStyle(new[] { 1.5, 3.0 }, 0) }, new EllipseGeometry(new Point(100, 100), 92, 92))); g.Children.Add(new ImageDrawing(co, new Rect(100 - sz / 2, 100 - wy / 2, sz, wy)));
            if (poziom > 0)
            {
                Color C(uint x) => ((SolidColorBrush)Kolo.B(x)).Color; var pole = new RadialGradientBrush(); foreach (var (c, p) in new[] { (0x085FE3C0u, 0.55), (0x575FE3C0u, 0.9), (0xBFC8FFF0u, 1.0) }) pole.GradientStops.Add(new GradientStop(C(c), p)); g.Children.Add(new GeometryDrawing(pole, new Pen(Kolo.B(0xFF9FF7DE), 2), new EllipseGeometry(new Point(100, 100), 92, 92)));
                var siatka = new DrawingGroup { ClipGeometry = new EllipseGeometry(new Point(100, 100), 91, 91) }; for (int r = -7; r <= 7; r++) for (int q = -6; q <= 6; q++) { double x = 100 + q * 17.3 + (r & 1) * 8.65, y = 100 + r * 15, d = Math.Sqrt((x - 100) * (x - 100) + (y - 100) * (y - 100)); if (d > 96) continue; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(x, y - 9.6), false, true); foreach (var (a, b) in new[] { (8.3, -4.8), (8.3, 4.8), (0.0, 9.6), (-8.3, 4.8), (-8.3, -4.8) }) c.LineTo(new Point(x + a, y + b), true, true); } siatka.Children.Add(new GeometryDrawing(null, new Pen(Kolo.B((uint)(20 + 160 * Math.Pow(Math.Min(1, d / 90), 3)) << 24 | 0x9FF7DE), 1.1), s)); }
                g.Children.Add(siatka); g.Children.Add(new GeometryDrawing(null, new Pen(Kolo.B(0xBFFFFFFF), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse("M45,52 A74,74 0 0 1 92,26")));
            }
            if (poziom > 1) g.Children.Add(new GeometryDrawing(null, new Pen(Kolo.B(0xFFFFD36B), 3) { DashStyle = new DashStyle(new[] { 8.6, 2.4 }, 0) }, new EllipseGeometry(new Point(100, 100), 98, 98))); var i = new DrawingImage(g); if (i.CanFreeze) i.Freeze(); return _tarcze[(poziom, co)] = i;
        }
    }
}
