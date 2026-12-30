using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using static Velivo.Jezyk;
using Path = System.IO.Path;

namespace VelivoOrbit
{
    // 🗂 zarządca programów (makieta właściciela 2026-12-28): wszystko, co jest zainstalowane, w grupach, od A do Z, od najnowszych albo od największych, z prostym odinstalowaniem - także kilku programów po kolei.
    // Spis prowadzi Windows. Rozmiar bierze stamtąd, a gdy go nie ma, Orbit liczy folder programu w tle i pamięta wynik. Orbit sam niczego z dysku nie kasuje
    sealed class Zainstalowany
    {
        internal Odinstalowanie.Wpis W; internal string Klucz, Nazwa, Grupa, Dysk = ""; internal long Rozmiar = -1; internal DateTime Od; internal Rzecz R, Ikona; internal List<Rzecz> Rzeczy; internal string DoPoliczenia;
    }
    public sealed class MiaryProgramow { public sealed class Miara { public long B { get; set; } public long K { get; set; } } public Dictionary<string, Miara> Foldery { get; set; } = new Dictionary<string, Miara>(); }

    static class SpisProgramow
    {
        internal const string Skladniki = "skladniki"; internal static readonly (string id, string nazwa, string rys)[] Grupy = { ("", "Wszystkie", "programy"), ("gry", "Gry", "gry"), ("internet", "Internet", "internet"), ("muzyka", "Muzyka i filmy", "muzyka"), ("obraz", "Zdjęcia i obraz", "grafika"), ("praca", "Dokumenty i praca", "praca"), ("narzedzia", "Narzędzia", "narzedzia"), ("programowanie", "Programowanie", "programowanie"), (Skladniki, "Składniki Windows", "u-panel") };
        // bez nich inne programy przestają się uruchamiać
        static readonly Regex _skladnik = new Regex(@"redistributable|\bvisual c\+\+|\.net\b.*(runtime|framework|host|sdk)|(windows desktop|asp\.net core|webview2|app|windows app) runtime|\bdirectx\b|windows sdk|windows software development|\bdriver\b|\bdrivers\b|sterownik|physx|\bvulkan\b|\bopenal\b|java\b.*(runtime|update|\d)|update health tools|^microsoft edge update", RegexOptions.IgnoreCase);
        internal static bool Skladnik(string n) => _skladnik.IsMatch(n);
        static string ZMiejsca(string m)
        {
            switch (m) { case "gry": return "gry"; case "internet": case "rozmowy": return "internet"; case "muzyka": case "kino": case "wideo": return "muzyka"; case "grafika": case "zdjecia": return "obraz"; case "praca": case "ksiazki": case "nauka": case "finanse": return "praca"; case "programowanie": return "programowanie"; case "komputer": case "pliki": case "narzedzia": case "bezpieczenstwo": case "dyski": return "narzedzia"; default: return null; }
        }
        internal static string Grupa(string nazwa, string klucz, Rzecz r) => klucz.StartsWith("Steam App ", StringComparison.Ordinal) || r?.Dom == "gry" ? "gry" : Skladnik(nazwa) ? Skladniki : ZMiejsca(Rysunki.DlaNazwy(nazwa) == "programowanie" ? "programowanie" : r?.Dom) ?? ZMiejsca(Rozpoznanie.Slowa(nazwa)) ?? ZMiejsca(Rysunki.DlaNazwy(nazwa)) ?? "narzedzia";

        // wołane w tle
        internal static List<Zainstalowany> Zbierz(List<Rzecz> programy)
        {
            var spis = Odinstalowanie.Odswiez().GroupBy(w => w.Nazwa + "|" + w.Polecenie).Select(g => g.First()).ToList(); var maja = new Dictionary<Odinstalowanie.Wpis, List<Rzecz>>(); var sklep = new Dictionary<string, List<Rzecz>>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in programy)
            {
                var s = Odinstalowanie.ZeSklepu(r); if (s != null) { if (s.Pakiet.EndsWith("_cw5n1h2txyewy", StringComparison.OrdinalIgnoreCase)) continue; if (!sklep.TryGetValue(s.Pakiet, out var l1)) sklep[s.Pakiet] = l1 = new List<Rzecz>(); l1.Add(r); continue; }   // cw5n1h2txyewy to części samego Windows, których nie da się usunąć
                var w = Odinstalowanie.Znajdz(r, spis); if (w == null) continue; if (!maja.TryGetValue(w, out var l2)) maja[w] = l2 = new List<Rzecz>(); l2.Add(r);
            }
            var wynik = new List<Zainstalowany>();
            foreach (var w in spis)
            {
                maja.TryGetValue(w, out var rz); var r = rz == null ? null : Odinstalowanie.Znajdz(w, rz); var f = FolderProgramu(w); var gdzie = f != "" ? f : w.Ikona; var z = new Zainstalowany { W = w, Klucz = (w.Uzytkownika ? "u:" : w.Stary ? "s:" : "m:") + w.Klucz, Nazwa = w.Nazwa, Rzeczy = rz ?? new List<Rzecz>(), R = r, Rozmiar = w.Rozmiar > 0 ? w.Rozmiar : -1, Od = w.Od, Dysk = gdzie.Length > 2 && gdzie[1] == ':' ? gdzie.Substring(0, 2).ToUpperInvariant() : "" };
                z.Grupa = Grupa(w.Nazwa, w.Klucz, r); z.Ikona = r ?? new Rzecz { Id = "odi:" + z.Klucz, Nazwa = w.Nazwa, Otworz = w.Ikona, Cel = w.Ikona, IkonaZ = w.Ikona == "" ? null : w.Ikona, Program = true }; Folder(z, f); wynik.Add(z);
            }
            var pakiety = Pakiety(); foreach (var p in sklep)
            {
                var r = p.Value[0]; pakiety.TryGetValue(p.Key, out var f); f = f ?? ""; var z = new Zainstalowany { W = new Odinstalowanie.Wpis { Nazwa = r.Nazwa.Split('\n')[0], Pakiet = p.Key, Klucz = p.Key }, Klucz = "p:" + p.Key, Nazwa = r.Nazwa.Split('\n')[0], Rzeczy = p.Value, R = r, Ikona = r, Dysk = f.Length > 2 && f[1] == ':' ? f.Substring(0, 2).ToUpperInvariant() : "" }; z.Grupa = p.Key.StartsWith("Microsoft.WindowsStore_", StringComparison.OrdinalIgnoreCase) ? Skladniki : Grupa(z.Nazwa, p.Key, r); Folder(z, f); wynik.Add(z);
            }
            return wynik;
        }
        static void Folder(Zainstalowany z, string f)
        {
            if (f == "") return; if (z.Od == default) try { if (Directory.Exists(f)) z.Od = Directory.GetCreationTime(f); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { }
            if (z.Rozmiar >= 0) return; z.DoPoliczenia = f; lock (_kl) if (M.Foldery.TryGetValue(f.ToLowerInvariant(), out var m)) z.Rozmiar = m.B;
        }
        // folder tylko tego programu; program usuwający wskazuje go tylko wtedy, gdy leży razem z programem, a nie w sklepie z grami albo w składzie instalatorów
        internal static string FolderProgramu(Odinstalowanie.Wpis w)
        {
            if (Odinstalowanie.Wlasny(w.Folder)) return w.Folder; if (w.Klucz.StartsWith("Steam App ", StringComparison.Ordinal)) return "";
            string Z(string p) { try { var f = p.Length > 3 && p[1] == ':' ? Path.GetDirectoryName(p) ?? "" : ""; return Odinstalowanie.Wlasny(f) && f.IndexOf("\\Package Cache", StringComparison.OrdinalIgnoreCase) < 0 && f.IndexOf("\\InstallShield Installation Information", StringComparison.OrdinalIgnoreCase) < 0 ? f : ""; } catch (ArgumentException) { return ""; } }
            var u = Odinstalowanie.Rozbij(w.Polecenie).plik; int i = u.LastIndexOf('\\'); return i > 0 && u.IndexOf("unins", i, StringComparison.OrdinalIgnoreCase) >= 0 ? Z(u) : w.Ikona.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Z(w.Ikona) : "";
        }
        // aplikacje ze sklepu Microsoft: Windows zapisuje, w którym folderze leżą
        static Dictionary<string, string> Pakiety()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")) foreach (var n in k?.GetSubKeyNames() ?? new string[0]) { var c = n.Split('_'); if (c.Length < 5 || c[c.Length - 2] != "" && c[c.Length - 2].StartsWith("split", StringComparison.OrdinalIgnoreCase)) continue; using (var p = k.OpenSubKey(n)) if (p?.GetValue("PackageRootFolder") is string f) d[c[0] + "_" + c[c.Length - 1]] = f; } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { Dziennik.Blad(ex, "foldery aplikacji"); } return d;
        }

        // ---------- liczenie folderów ----------
        internal static readonly PlikDanych<MiaryProgramow> Dane = new PlikDanych<MiaryProgramow>("programy-rozmiary.json"); static MiaryProgramow miary; static readonly object _kl = new object(); static MiaryProgramow M { get { if (miary == null) { miary = Dane.Wczytaj(); miary.Foldery = miary.Foldery ?? new Dictionary<string, MiaryProgramow.Miara>(); } return miary; } }
        // jeden wątek o najniższym priorytecie; wynik sprzed tygodnia liczy od nowa, a przy zamkniętym oknie przerywa
        internal static void Licz(List<Zainstalowany> l, Func<bool> dalej, Action<Zainstalowany, long> gotowe, Action koniec)
        {
            var obce = l.Where(z => z.DoPoliczenia != null || z.W.Folder?.Length > 3).Select(z => (z.DoPoliczenia ?? z.W.Folder).TrimEnd('\\')).ToList(); var t = new Thread(() =>
            {
                try
                {
                    foreach (var z in l.Where(z => z.DoPoliczenia != null).OrderBy(z => z.Rozmiar >= 0))
                    {
                        if (!dalej()) return; var k = z.DoPoliczenia.ToLowerInvariant(); lock (_kl) if (M.Foldery.TryGetValue(k, out var m) && DateTime.UtcNow.Ticks - m.K < TimeSpan.FromDays(7).Ticks) continue;
                        var bez = new HashSet<string>(obce.Where(o => o.Length > z.DoPoliczenia.Length && o.StartsWith(z.DoPoliczenia + "\\", StringComparison.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase); long b = Zmierz(z.DoPoliczenia, bez, dalej); if (!dalej()) return; if (b < 0) continue; lock (_kl) { M.Foldery[k] = new MiaryProgramow.Miara { B = b, K = DateTime.UtcNow.Ticks }; Dane.Zachowaj(M); } gotowe(z, b);
                    }
                }
                catch (Exception ex) { Dziennik.Blad(ex, "rozmiary programów"); }
                finally { koniec(); }
            }) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "rozmiary programów" }; t.Start();
        }
        // -1: nie da się odczytać; „bez” to foldery innych programów, na przykład gry w folderze sklepu
        internal static long Zmierz(string f, HashSet<string> bez, Func<bool> dalej)
        {
            long b = 0; bool cos = false; var st = new Stack<DirectoryInfo>(); st.Push(new DirectoryInfo(f)); while (st.Count > 0 && dalej())
            {
                var d = st.Pop(); try { foreach (var x in d.EnumerateFileSystemInfos()) { cos = true; if ((x.Attributes & FileAttributes.ReparsePoint) != 0) continue; if (x is FileInfo p) b += p.Length; else if (!bez.Contains(x.FullName)) st.Push((DirectoryInfo)x); } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return cos ? b : -1;
        }
    }

    sealed partial class Okno
    {
        List<Zainstalowany> programyZ; readonly HashSet<string> zaznP = new HashSet<string>(); string grupaP = "", szukaP = ""; double miejsceP; bool programyWidac, liczyP; Action listaP1, cofnijOkno;
        string GrupaP(Zainstalowany z) => U.GrupyProgramow != null && U.GrupyProgramow.TryGetValue(z.Klucz, out var g) && SpisProgramow.Grupy.Any(x => x.id == g) ? g : z.Grupa;

        // prawy przycisk na programie znalezionym w zarządcy: to samo menu co wszędzie (właściciel 2026-12-30)
        void MenuZainstalowanego(Zainstalowany z)
        {
            if (z == null) return; if (z.R != null) { ZamknijNakladke(); PoPowrocie(() => Menu(new Kolo(60, Kolo.TloMiejsce, Kolo.Linia) { R = z.R, Srodek = new Point(pole.ActualWidth / 2, pole.ActualHeight / 2) }, Srodek())); return; }
            Krag(Srodek(), z.Nazwa, new List<(string, Action)> { (Tr("Odinstaluj"), () => PytajOdinstaluj(z.Ikona, z.W, z)), (Tr("Do innej grupy"), () => WybierzGrupeP(z)) });
        }
        internal void OtworzProgramy()
        {
            Zrobil(Rada.ZarzadcaP); Dzwiek.Graj("menu"); Nakladka(); programyWidac = true; szukaP = ""; miejsceP = 0; zaznP.Clear(); poZamknieciu = () => { programyWidac = false; listaP1 = null; }; RysujProgramy(); CzytajProgramy(); PierwszyRaz("programyz");
        }
        // od razu z pamięci, a świeży spis w tle; rysuje tylko wtedy, gdy coś się zmieniło
        void CzytajProgramy()
        {
            var pr = Wszystko.Where(r => r.Program).ToList(); ThreadPool.QueueUserWorkItem(_ =>
            {
                List<Zainstalowany> l; try { l = SpisProgramow.Zbierz(pr); } catch (Exception ex) { Dziennik.Blad(ex, "zarządca programów"); Dispatcher.BeginInvoke(new Action(() => { if (programyWidac && programyZ == null) { ZamknijNakladke(); Melduj(Meldunki.Blad, Tr("Nie udało się odczytać spisu programów"), ex.Message, Tr("Spróbuj znowu"), OtworzProgramy); } })); return; }
                Dispatcher.BeginInvoke(new Action(() => { if (zamyka) return; string S(List<Zainstalowany> q) => q == null ? null : string.Join("|", q.Select(z => z.Klucz + z.Nazwa + z.Rozmiar + z.Od.Ticks + (z.R?.Id ?? "")).OrderBy(x => x, StringComparer.Ordinal)); bool inne = S(programyZ) != S(l); programyZ = l; zaznP.RemoveWhere(k => l.All(z => z.Klucz != k)); if (programyWidac && inne) OdswiezProgramy(); LiczProgramy(); }));
            });
        }
        void LiczProgramy()
        {
            if (liczyP || !programyWidac || programyZ == null) return; liczyP = true; bool jest = false; var zeg = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; zeg.Tick += Dziennik.Pewnie(() => { if (jest && programyWidac) { jest = false; listaP1?.Invoke(); } }); zeg.Start();
            SpisProgramow.Licz(programyZ, () => programyWidac && !zamyka, (z, b) => Dispatcher.BeginInvoke(new Action(() => { var t = programyZ?.FirstOrDefault(q => q.Klucz == z.Klucz); if (t == null || t.Rozmiar == b) return; t.Rozmiar = b; jest = true; })), () => Dispatcher.BeginInvoke(new Action(() => { zeg.Stop(); liczyP = false; if (programyWidac) listaP1?.Invoke(); })));
        }
        // otwarte nad listą pytanie zostaje na miejscu
        void OdswiezProgramy() { if (cofnijOkno == null && !(oknoElipsy != null && nakladka.Children.Contains(oknoElipsy))) RysujProgramy(); else listaP1?.Invoke(); }

        bool PasujeP(Zainstalowany z, string grupa) => (szukaP == "" || Ma(z.Nazwa, szukaP)) && (grupa == "" || GrupaP(z) == grupa); int IleP(string grupa) => programyZ?.Count(z => PasujeP(z, grupa)) ?? 0;
        List<Zainstalowany> DaneP() { var q = programyZ.Where(z => PasujeP(z, grupaP)); var az = StringComparer.CurrentCultureIgnoreCase; return (U.ProgramyKolej == 0 ? q.OrderBy(z => z.Nazwa, az) : U.ProgramyKolej == 1 ? q.OrderByDescending(z => z.Od).ThenBy(z => z.Nazwa, az) : q.OrderByDescending(z => z.Rozmiar).ThenBy(z => z.Nazwa, az)).ToList(); }
        string RazemP(List<Zainstalowany> l) => l.Count == 0 ? "" : Tr(l.All(z => z.Rozmiar >= 0) ? "Razem zajmują " : "Razem co najmniej ") + KoszWindows.Rozmiar(l.Sum(z => Math.Max(0, z.Rozmiar))) + (liczyP && l.Any(z => z.Rozmiar < 0 && z.DoPoliczenia != null) ? " · " + Tr("liczę dalej") : "");
        string OpisP(Zainstalowany z, out bool dziala1) { bool dz = dziala1 = z.Rzeczy.Any(Dziala); return string.Join(" · ", new[] { NaInnymP(z) ? Tr("inny komputer") : z.Dysk, dz ? Tr("działa teraz") : z.Od.Year < 1990 ? "" : Tr("od ") + z.Od.ToString(z.Od.Year == DateTime.Now.Year ? Tr("d MMMM") : Tr("d MMM yyyy"), Ku) }.Where(q => q != "")); }
        static bool NaInnymP(Zainstalowany z) => GryZeSklepow.NaInnym(z.W) || z.R?.Siec == true; string RozmiarP(Zainstalowany z) => z.Rozmiar >= 0 ? KoszWindows.Rozmiar(z.Rozmiar) : z.DoPoliczenia != null && liczyP ? Tr("liczę…") : "—";

        void RysujProgramy()
        {
            if (WElipsie) { ProgramyWElipsie(); return; }
            const double W = 1500, H = 880, X = 372, LW = 1080, Rz = 53, LH = 11 * Rz; PanelSieci(W, H, Tr("Zarządca programów"), Tr("Wszystko, co jest zainstalowane na komputerze. Wybierz grupę albo kolejność."), null, ZamknijNakladke, out var Na, Ekran.ActualHeight > 900 ? 0.88 : 1);
            var (linia, x) = PoleSzukania("Szukaj po nazwie"); linia.Width = 360; linia.Height = 50; linia.CornerRadius = new CornerRadius(25); x.Text = szukaP; Na(linia, 112, 34, true);
            var grupy = new Canvas(); Na(grupy, 48, 150, false); var pole1 = new Canvas(); Na(pole1, X, 212, false); var dol = new Canvas(); Na(dol, 0, H - 82, false); var razem = Lad("", 17, false, Kolo.Szary); Na(razem, 48, 162, true); global::VelivoOrbit.Spis sp = null; List<Zainstalowany> l = null; string slad = null; (int a, int b) widac = (0, 0); Button wy = null, ni = null; TextBlock ktore = null;
            double kx = X; foreach (var (t, nr) in new[] { ("Nazwa A–Z", 0), ("Najnowsze", 1), ("Największe", 2) }) { var b = Przycisk(Tr(t), 18, () => { if (U.ProgramyKolej == nr) return; U.ProgramyKolej = nr; Zapisz(); miejsceP = 0; RysujProgramy(); }, U.ProgramyKolej == nr); if (U.ProgramyKolej == nr) b.BorderThickness = new Thickness(2.5); b.Height = 48; Na(b, kx, 150, false); kx += Szer(b) + 12; }

            void Grupy1()
            {
                grupy.Children.Clear(); double y = 0; foreach (var g in SpisProgramow.Grupy)
                {
                    int ile = IleP(g.id); bool tu = g.id == grupaP; var b = Przycisk("", 17.5, () => { if (grupaP == g.id) return; grupaP = g.id; miejsceP = 0; Dzwiek.Graj("menu"); Lista(true); }, tu); if (tu) b.BorderThickness = new Thickness(2.5); b.Width = 292; b.Height = 54; b.Padding = new Thickness(12, 0, 18, 0); var c = new Canvas { Width = 262, Height = 40 }; var im = new Image { Source = Kolo.Rysunek(g.rys), Width = 38, Height = 38 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); c.Children.Add(im); var n = new Przewijany(Lad(Tr(g.nazwa), 17.5, true), 166); Canvas.SetLeft(n, 50); Canvas.SetTop(n, 8); c.Children.Add(n); var il = Lad(programyZ == null ? "" : ile.ToString(), 16.5, false, Kolo.Szary); Canvas.SetRight(il, 0); Canvas.SetTop(il, 9); c.Children.Add(il);
                    b.Content = c; System.Windows.Automation.AutomationProperties.SetName(b, Tr(g.nazwa) + ": " + ile); if (g.id == SpisProgramow.Skladniki) b.ToolTip = Listwa.Dymek(Tr("Korzystają z nich inne programy. Zostaw je, jeśli nie wiesz, do czego służą")); Canvas.SetTop(b, y); grupy.Children.Add(b); y += 63;
                }
            }
            void Lista(bool grupyTez)
            {
                if (grupyTez) Grupy1(); if (programyZ == null) { Pusto(Tr("Sprawdzam, co jest zainstalowane…")); return; } var nowe = DaneP(); var s = grupaP + "\n" + string.Join("|", nowe.Select(z => z.Klucz)); razem.Text = RazemP(nowe); l = nowe; if (nowe.Count == 0) { Pusto(Tr(szukaP != "" ? "Nie ma takiego programu" : "W tej grupie nie ma programów")); return; }
                if (s == slad && sp != null) { sp.Odnow(); return; } slad = s; pole1.Children.Clear(); sp = new global::VelivoOrbit.Spis(l.Count, Rz, LW, Math.Min(LH, l.Count * Rz), miejsceP, i => { var wi = Wiersz(l[i]); var zi = l[i]; wi.MouseRightButtonUp += (q, f) => { f.Handled = true; MenuZainstalowanego(zi); }; return wi; }, 2.9) { HorizontalAlignment = HorizontalAlignment.Left }; var tenSp = sp; pole1.Children.Add(sp); sp.Widac += (a, b) => { widac = (a, b); if (ktore != null) ktore.Text = Ktore(); }; sp.ScrollChanged += (q, e) => { if (tenSp != sp) return; miejsceP = sp.Teraz; Strzalki(); }; sp.Loaded += (q, e) => Strzalki(); sp.Zglos(); Dol();
            }
            void Pusto(string t) { sp = null; slad = null; pole1.Children.Clear(); var pu = NapisOkna(t, 19, false, Kolo.Szary, 0); Canvas.SetTop(pu, 40); pole1.Children.Add(pu); Dol(); }
            void Strzalki() { ni?.Czynny(sp != null && sp.VerticalOffset < sp.ScrollableHeight - 1); wy?.Czynny(sp != null && sp.VerticalOffset > 1); }
            string Ktore() => sp == null || l.Count == 0 ? "" : widac.a + 1 + "–" + Math.Min(l.Count, Math.Max(widac.a + 1, l.Count * Rz <= LH ? l.Count : widac.a + 11)) + Tr(" z ") + l.Count;
            void Dol()
            {
                dol.Children.Clear(); void N(FrameworkElement e, double px, double py = 0) { Canvas.SetLeft(e, px); Canvas.SetTop(e, py); dol.Children.Add(e); } wy = Przycisk(Tr("Wyżej"), 17, () => sp?.Przesun(-10), false); ni = Przycisk(Tr("Niżej"), 17, () => sp?.Przesun(10), false); wy.Height = ni.Height = 48; N(wy, 48); double px1 = 48 + Szer(wy) + 12; N(ni, px1); px1 += Szer(ni) + 20; ktore = Lad(Ktore(), 17, false, Kolo.Szary); N(ktore, px1, 11); Strzalki(); if (programyZ == null) return; double p0 = X;
                if (zaznP.Count > 0)
                {
                    var za = programyZ.Where(z => zaznP.Contains(z.Klucz)).ToList(); long s = za.Sum(z => Math.Max(0, z.Rozmiar)); var od = LadB(Tr("Odinstaluj zaznaczone: ") + za.Count + (s > 0 ? " · " + KoszWindows.Rozmiar(s) : ""), "odinstaluj", () => PytajKilka(za), false, 48, 17); od.BorderBrush = PanelWindows.Barwa(0xFFFF6B81); od.BorderThickness = new Thickness(2); N(od, p0 + 90); p0 += 90 + Szer(od) + 12; var zd = Przycisk(Tr("Odznacz"), 17, () => { zaznP.Clear(); sp?.Odnow(); Dol(); }, false); zd.Height = 48; N(zd, p0);
                }
                else if (usuwanieIle > 0) { var t = Lad(Tr("Trwa odinstalowanie: ") + usuwanieNr + Tr(" z ") + usuwanieIle, 17, true); N(t, p0 + 90, 11); var pr = Przycisk(Tr("Przerwij"), 17, () => { KoniecKolejki(); Dol(); }, false); pr.Height = 48; N(pr, p0 + 110 + Szer(t)); }
                else { N(new Przewijany(Lad(Tr("Kliknij ikony, żeby zaznaczyć kilka programów"), 17, false, Kolo.Szary), 420), p0 + 90, 11); bool st = U.ProgramyWSterach; var b = LadB(Tr(st ? "Zdejmij ze Sterów" : "Połóż w Sterach"), st ? "o-zdejmij" : "o-listwa", () => { ZarzadcaWSterach(!U.ProgramyWSterach); Dol(); }, false, 48, 17); b.ToolTip = Listwa.Dymek(Tr(st ? "Przycisk Zarządcy programów zniknie ze Sterów" : "Zarządca programów będzie na dole ekranu, na jedno kliknięcie")); Canvas.SetLeft(b, W - 190 - Szer(b)); dol.Children.Add(b); }
            }
            FrameworkElement Wiersz(Zainstalowany z)
            {
                var g = new Grid(); void T(double bok, double gora, double dolM, string p, double k) { var b = new Border { CornerRadius = new CornerRadius(23), Margin = new Thickness(bok, gora, bok, dolM), Opacity = k }; b.SetResourceReference(Border.BackgroundProperty, p); g.Children.Add(b); } T(2, 4, 0, "PigulkaCien", 0.3); T(0, 0, 4, "TloDymka", 1); bool za = zaznP.Contains(z.Klucz); var ramka = new Border { CornerRadius = new CornerRadius(23), Margin = new Thickness(0, 0, 0, 4), BorderBrush = za ? Kolo.Mieta : Kolo.Linia, BorderThickness = new Thickness(za ? 2 : 1), IsHitTestVisible = false }; g.Children.Add(ramka); g.MouseEnter += (s, e) => { if (!zaznP.Contains(z.Klucz)) ramka.BorderBrush = Kolo.Mieta; }; g.MouseLeave += (s, e) => { if (!zaznP.Contains(z.Klucz)) ramka.BorderBrush = Kolo.Linia; };
                var c = new Canvas { Margin = new Thickness(0, 0, 0, 4) }; g.Children.Add(c); void N(FrameworkElement e, double px, double py, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, px); else Canvas.SetLeft(e, px); Canvas.SetTop(e, py); c.Children.Add(e); }
                var im = new Image { Width = 28, Height = 28 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); im.Source = za ? PanelWindows.Obraz(PtaszekL, 0xFF5FE3C0) : z.Ikona.Ikona ?? Kolo.Rysunek("programy"); if (!za && z.Ikona.Ikona == null && (z.R != null || z.W.Ikona != "")) DajIkone(z.Ikona, i => { if (i != null && !zaznP.Contains(z.Klucz)) im.Source = i; });
                var zn = Przycisk("", 14, () => { if (!zaznP.Remove(z.Klucz)) zaznP.Add(z.Klucz); sp?.Odnow(); Dol(); }, za); zn.Width = zn.Height = 38; zn.Padding = new Thickness(0); zn.Content = im; zn.ToolTip = Listwa.Dymek(Tr(za ? "Odznacz" : "Zaznacz, żeby odinstalować kilka naraz")); System.Windows.Automation.AutomationProperties.SetName(zn, Tr("Zaznacz: ") + z.Nazwa); N(zn, 4, 4); if (GryZeSklepow.NaInnym(z.W) || z.R?.Siec == true) N(Kolo.ZnakS(16), 3, 2);
                N(new Przewijany(Lad(z.Nazwa, 17.5, true), 250), 54, 10); var gr = GrupaP(z); var pg = Przycisk(Tr(SpisProgramow.Grupy.First(q => q.id == gr).nazwa), 13.5, () => WybierzGrupeP(z), false); pg.Width = 156; pg.Height = 32; pg.Padding = new Thickness(8, 0, 8, 2); pg.ToolTip = Listwa.Dymek(Tr("Kliknij, żeby przenieść do innej grupy")); System.Windows.Automation.AutomationProperties.SetName(pg, Tr("Grupa: ") + z.Nazwa); N(pg, 314, 7);
                var op = OpisP(z, out bool dz); N(new Przewijany(Lad(op, 15, false, dz ? Kolo.Mieta : Kolo.Szary), 148), 478, 12);
                long naj = Math.Max(1, l.Max(q => q.Rozmiar)); N(new Border { Width = 70, Height = 9, CornerRadius = new CornerRadius(4.5), Background = Kolo.Tor }, 634, 18); if (z.Rozmiar > 0) N(new Border { Width = Math.Max(3, 70.0 * z.Rozmiar / naj), Height = 9, CornerRadius = new CornerRadius(4.5), Background = Kolo.Mieta }, 634, 18); var ro = Lad(RozmiarP(z), 16.5, true); if (z.Rozmiar < 0 && !(z.DoPoliczenia != null && liczyP)) ro.ToolTip = Listwa.Dymek(Tr("Windows nie zna rozmiaru tego programu")); N(ro, LW - 802, 11, true);
                Button B(string t, string rys, Action a) { var b = LadB(t, rys, a, false, 36, 15); b.Padding = new Thickness(13, 0, 15, 2); return b; } var od = B(Tr("Odinstaluj"), "odinstaluj", () => PytajOdinstaluj(z.Ikona, z.W, z)); od.BorderBrush = PanelWindows.Barwa(0xFFFF6B81); od.BorderThickness = new Thickness(2); N(od, 5, 5, true); System.Windows.Automation.AutomationProperties.SetName(od, Tr("Odinstaluj") + ": " + z.Nazwa);
                if (z.R != null) { var ot = B(Tr("Otwórz"), "o-otworz", () => { ZamknijNakladke(); Otworz(z.R, Srodek()); }); N(ot, 5 + Szer(od) + 7, 5, true); System.Windows.Automation.AutomationProperties.SetName(ot, Tr("Otwórz") + ": " + z.Nazwa); } return g;
            }
            DispatcherTimer pisze = null; x.TextChanged += (s, e) => { if (pisze == null) { pisze = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; pisze.Tick += (q, f) => { pisze.Stop(); szukaP = x.Text.Trim(); miejsceP = 0; Lista(true); }; } pisze.Stop(); pisze.Start(); }; bool czekaL = false;
            // gdy przychodzą rozmiary, kolejność zmienia się tylko wtedy, gdy nikt akurat nie celuje w listę
            listaP1 = () => { if (U.ProgramyKolej == 2 && (pole1.IsMouseOver || pole1.IsKeyboardFocusWithin)) { if (!czekaL) { czekaL = true; pole1.MouseLeave += Pozniej; } sp?.Odnow(); return; } Lista(true); }; void Pozniej(object s, MouseEventArgs e) { pole1.MouseLeave -= Pozniej; czekaL = false; Lista(true); }
            Lista(true); x.Focus(); x.CaretIndex = x.Text.Length;
        }

        // pytanie nad listą: lista zostaje przygaszona pod spodem, a Esc i kliknięcie obok wracają do niej
        Action NadOknem(FrameworkElement kap, double W, double H)
        {
            void Czynne(bool tak) { foreach (UIElement e in nakladka.Children) { e.IsHitTestVisible = tak; KeyboardNavigation.SetTabNavigation(e, tak ? KeyboardNavigationMode.Continue : KeyboardNavigationMode.None); } } Czynne(false); int bylo = nakladka.Children.Count; var ciemno = new Rectangle { Width = Ekran.ActualWidth, Height = Ekran.ActualHeight, Opacity = 0.72 }; ciemno.SetResourceReference(Shape.FillProperty, "Zaslona"); nakladka.Children.Add(ciemno);
            void Zdejmij() { if (cofnijOkno != Zdejmij) return; cofnijOkno = null; if (nakladka.Children.Count > bylo) nakladka.Children.RemoveRange(bylo, nakladka.Children.Count - bylo); Czynne(true); }
            ciemno.MouseLeftButtonUp += (s, e) => { e.Handled = true; Zdejmij(); }; cofnijOkno = Zdejmij; NaSrodek(kap, W, H); return Zdejmij;
        }
        void WybierzGrupeP(Zainstalowany z)
        {
            const double W = 660, H = 452; Dzwiek.Graj("menu"); var kap = Kapsula(new Size(W, H), true); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); } Action zdejmij = null; var tu = GrupaP(z);
            Na(new Przewijany(Lad(Tr("Do której grupy przenieść?"), 27, true, Kolo.Mieta), W - 90), 44, 30); Na(new Przewijany(Lad(z.Nazwa, 18, false, Kolo.Szary), W - 90), 44, 70); int i = 0; Button pierwszy = null; foreach (var g in SpisProgramow.Grupy.Skip(1)) { var b = LadB(Tr(g.nazwa), g.rys, () => { zdejmij(); if (g.id == tu) return; U.GrupyProgramow = U.GrupyProgramow ?? new Dictionary<string, string>(); if (g.id == z.Grupa) U.GrupyProgramow.Remove(z.Klucz); else U.GrupyProgramow[z.Klucz] = g.id; Zapisz(); Dzwiek.Graj("odlozenie"); listaP1?.Invoke(); Zrobione(Krotka(z.Nazwa), Tr("teraz w grupie: ") + Tr(g.nazwa)); }, g.id == tu, 56, 17); b.Width = 280; b.HorizontalContentAlignment = HorizontalAlignment.Left; Na(b, 44 + i % 2 * 292, 112 + i / 2 * 64); i++; if (g.id == tu) pierwszy = b; }
            var wr = Przycisk(Tr("Wróć"), 18, () => zdejmij(), true); wr.Height = 48; wr.MinWidth = 120; Na(wr, W - 44 - 120, H - 74); zdejmij = NadOknem(kap, W, H); pierwszy.Focus();
        }
        void PytajKilka(List<Zainstalowany> za)
        {
            if (za.Count == 1) { PytajOdinstaluj(za[0].Ikona, za[0].W, za[0]); return; } Dzwiek.Graj("menu"); const double W = 900; var p = new StackPanel { Width = W - 100 }; Action zdejmij = null; void T(string t, double pt, bool gruby, Brush b, double nad) { var x = NapisOkna(t, pt, gruby, b, W - 100); x.Margin = new Thickness(0, nad, 0, 0); p.Children.Add(x); }
            long s = za.Sum(z => Math.Max(0, z.Rozmiar)); T(Tr("Odinstalować zaznaczone programy?"), 30, true, Kolo.Mieta, 0); T(za.Count + Tr(" · zwolni się około ") + KoszWindows.Rozmiar(s), 18, false, Kolo.Szary, 2); T(string.Join(", ", za.Take(8).Select(z => z.Nazwa)) + (za.Count > 8 ? Tr(" i jeszcze ") + (za.Count - 8) : ""), 18.5, true, Kolo.Napis, 16);
            var dz = za.Where(z => z.Rzeczy.Any(Dziala)).Select(z => z.Nazwa).ToList(); if (dz.Count > 0) p.Children.Add(Ostrzezenie(Tr("Teraz działają: ") + string.Join(", ", dz.Take(5)) + ".", Tr("Zapisz w nich swoją pracę i zamknij je, zanim zaczniesz."))); var ta = za.Where(z => GryZeSklepow.NaInnym(z.W)).Select(z => z.Nazwa).ToList(); if (ta.Count > 0) p.Children.Add(Ostrzezenie(Tr("Leżą na innym komputerze: ") + string.Join(", ", ta.Take(5)) + (ta.Count > 5 ? Tr(" i jeszcze ") + (ta.Count - 5) : "") + ".", Tr("Znikną także tam. Żeby znowu w nie zagrać, trzeba będzie pobrać je od nowa."))); if (za.Any(z => GrupaP(z) == SpisProgramow.Skladniki)) p.Children.Add(Ostrzezenie(Tr("Są tu składniki Windows."), Tr("Bez nich inne programy mogą przestać się uruchamiać."))); T(Tr("Orbit przejdzie przez nie po kolei. Każdy zwykły program otworzy własne okno usuwania; dokończ w nim, a Orbit otworzy następne."), 18, false, Kolo.Napis, 18);
            var od = LadB(Tr("Zacznij"), "odinstaluj", () => { ZamknijNakladke(); zaznP.Clear(); ZacznijKolejke(za.Select(z => z.W).ToList()); }, false, 54, 18); od.BorderBrush = PanelWindows.Barwa(0xFFFF6B81); od.BorderThickness = new Thickness(2); PokazPytanie(p, W, new[] { od }, () => zdejmij(), d => zdejmij = d);
        }
        static Border Ostrzezenie(string gruby, string dalej) { var t = NapisOkna("", 18.5, false, Kolo.Napis, 740); t.Inlines.Clear(); t.Inlines.Add(new System.Windows.Documents.Run(gruby + " ") { FontWeight = FontWeights.Bold, Foreground = PanelWindows.Barwa(Zol) }); t.Inlines.Add(new System.Windows.Documents.Run(dalej)); return new Border { CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1.5), BorderBrush = PanelWindows.Barwa(Zol), Background = Kolo.B(0x2EFFD36B), Padding = new Thickness(26, 13, 26, 14), Margin = new Thickness(0, 18, 0, 0), Child = t }; }
        // treść pytania ma swoją wysokość, a przyciski stoją pod nią; z listy programów otwiera się nad listą
        void PokazPytanie(StackPanel p, double W, IEnumerable<Button> lewe, Action nie, Action<Action> zdejmij)
        {
            p.Measure(new Size(W - 100, double.PositiveInfinity)); double H = 42 + p.DesiredSize.Height + 30 + 54 + 36; var kap = Kapsula(new Size(W, H), true); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); Canvas.SetLeft(p, 50); Canvas.SetTop(p, 38); c.Children.Add(p); double x = 50; foreach (var b in lewe) { b.Height = 54; Canvas.SetLeft(b, x); Canvas.SetTop(b, H - 90); c.Children.Add(b); x += Szer(b) + 12; }
            var n = Przycisk(Tr("Nie, zostaw"), 18, nie, true); n.Height = 54; Canvas.SetRight(n, 50); Canvas.SetTop(n, H - 90); c.Children.Add(n); if (programyWidac) zdejmij(NadOknem(kap, W, H)); else { Nakladka(); zdejmij(ZamknijNakladke); NaSrodek(kap, W, H); } n.Focus();
        }
        void ZarzadcaWSterach(bool tak) { U.ProgramyWSterach = tak; Zapisz(); OdswiezStery(); MeldujZmiane(Meldunki.Gotowe, Tr("Zarządca programów"), Tr(tak ? "Leży w Sterach" : "Zdjęty ze Sterów")); }

        // ---------- kilka programów po kolei ----------
        const string KluczUsuwania = "usuwanie"; readonly Queue<Odinstalowanie.Wpis> doUsuniecia = new Queue<Odinstalowanie.Wpis>(); readonly List<string> zostalyP = new List<string>(); int usuwanieNr, usuwanieIle, usunieteP, usuwanieKtore;
        void ZacznijKolejke(List<Odinstalowanie.Wpis> l) { doUsuniecia.Clear(); foreach (var x in l) doUsuniecia.Enqueue(x); zostalyP.Clear(); usuwanieNr = usunieteP = 0; usuwanieIle = l.Count; Nastepny(); }
        void Nastepny()
        {
            BezMeldunku(KluczUsuwania); int ktore = ++usuwanieKtore; if (doUsuniecia.Count == 0) { KoniecKolejki(); return; } var x = doUsuniecia.Dequeue(); usuwanieNr++;
            void Wynik(bool tak) { if (ktore != usuwanieKtore || zamyka) return; if (tak) usunieteP++; else zostalyP.Add(x.Nazwa); Nastepny(); }
            Melduj(Meldunki.Nowe, usuwanieNr + Tr(" z ") + usuwanieIle + ": " + x.Nazwa, Tr(x.Pakiet != null ? "Windows usuwa tę aplikację" : "Dokończ w jego oknie, a otworzę następny"), x.Pakiet != null ? null : Tr(doUsuniecia.Count > 0 ? "Pomiń" : "Zakończ"), x.Pakiet != null ? (Action)null : () => Wynik(false), Kolo.Rysunek("odinstaluj"), KluczUsuwania); Odinstaluj(x, Wynik, () => ktore == usuwanieKtore);
        }
        void KoniecKolejki()
        {
            if (usuwanieIle == 0) return; usuwanieKtore++; BezMeldunku(KluczUsuwania); zostalyP.AddRange(doUsuniecia.Select(x => x.Nazwa)); doUsuniecia.Clear(); int ile = usuwanieIle, tak = usunieteP; usuwanieIle = usuwanieNr = 0; Melduj(tak == ile ? Meldunki.Gotowe : Meldunki.Nowe, Tr("Odinstalowane: ") + tak + Tr(" z ") + ile, zostalyP.Count == 0 ? Tr("Nie ma ich już na komputerze") : Tr("Zostały: ") + string.Join(", ", zostalyP), Tr("Pokaż listę"), OtworzProgramy, Kolo.Rysunek("odinstaluj")); Wczytaj(); if (programyWidac) CzytajProgramy();
        }
    }
}
