using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VelivoSchowek
{
    // 🗑 Kosz Velivo (makieta dokumentacja/makieta-schowek-kosz.html, zatwierdzona 2026-12-22): usunięte i nadpisane pliki wspólnych folderów, 30 dni; <kosz>\<folder>\<data>\ścieżka.
    //    Miejsce i największą wielkość ustala użytkownik (osobno na każdym komputerze); bez jego wyboru nic nie znika z powodu wielkości. Kasowane są tylko podfoldery z datą założone przez ten program.
    static class Kosz
    {
        internal const int Dni = 30;
        const string Format = "yyyy-MM-dd HH-mm-ss";
        internal sealed class Pozycja { public string Nazwa, Folder; public int Wersje; public long Rozmiar; }
        internal sealed class Obraz { public long Rozmiar; public int Pliki; public DateTime? Najstarszy; public List<Pozycja> Najwieksze = new List<Pozycja>(); }
        sealed class Partia { public string Sciezka, Folder; public DateTime Czas; public long Rozmiar; public int Pliki; }

        static string Domyslne => Path.Combine(Log.Dir, "kosz");
        static string Wybrane => Ustawienia.Get_("kosz-miejsce");
        // wybrany dysk odłączony - do jego powrotu zwykłe miejsce (usuwany plik nigdy nie przepada)
        internal static string Dir { get { var w = Wybrane; return !string.IsNullOrEmpty(w) && Directory.Exists(Path.GetPathRoot(w)) ? w : Domyslne; } }
        internal static int LimitGB { get => int.TryParse(Ustawienia.Get_("kosz-limit"), out var g) && g > 0 ? g : 0; set => Ustawienia.Put("kosz-limit", value.ToString()); }   // 0 = bez limitu
        static string[] Poprzednie => (Ustawienia.Get_("kosz-poprzednie") ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        // bieżące miejsce i te, z których zawartość jest jeszcze przenoszona
        internal static List<string> Miejsca => new[] { Dir, Domyslne }.Concat(Poprzednie).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();

        static long rozmiar; internal static long Rozmiar => Interlocked.Read(ref rozmiar);
        internal static volatile Obraz Stan; internal static volatile string Praca;   // Praca: co teraz robi (opróżnianie, przenoszenie) - do pokazania w oknie
        static readonly AutoResetEvent znak = new AutoResetEvent(false); static volatile bool oproznij;

        internal static void Start() => new Thread(() =>
        {
            while (true)
            {
                try { if (oproznij) { oproznij = false; Usun(Partie(), Tr("Opróżniam kosz…")); } Przenies(); Policz(); }
                catch (Exception ex) { Log.Pisz("kosz: " + ex.Message); }
                Praca = null; znak.WaitOne(oproznij ? 0 : 12 * 3600 * 1000);   // stare pliki znikają także na komputerze, który się nie wyłącza
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        internal static void Oproznij() { oproznij = true; Praca = Tr("Opróżniam kosz…"); znak.Set(); }
        internal static void Przelicz() => znak.Set();
        internal static void Doszedl(long b) { if (Interlocked.Add(ref rozmiar, b) > LimitGB * (1L << 30) && LimitGB > 0) znak.Set(); }

        // null = zmienione; inaczej powód słowami
        internal static string ZmienMiejsce(string wybrany)
        {
            try
            {
                var p = Path.GetFullPath(wybrany).TrimEnd('\\');
                if (!string.Equals(Path.GetFileName(p), "Velivo Kosz", StringComparison.OrdinalIgnoreCase)) p = Path.Combine(p + "\\", "Velivo Kosz");
                if (string.Equals(p, Dir, StringComparison.OrdinalIgnoreCase)) return null;
                List<Folder> l; lock (Foldery.Zamek) l = Foldery.Lista.ToList();
                foreach (var f in l) if ((p + "\\").StartsWith(Path.GetFullPath(f.Sciezka).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return Tr("Kosz nie może być we wspólnym folderze – poszedłby na wszystkie komputery. Wybierz inne miejsce.");
                bool tenSamDysk = string.Equals(Path.GetPathRoot(p), Path.GetPathRoot(Dir), StringComparison.OrdinalIgnoreCase);
                if (!tenSamDysk) { var wolne = new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace; if (wolne - Rozmiar < 2L << 30) return Tr("Za mało miejsca na tym dysku: kosz zajmuje ") + Foldery.Wielkosc(Rozmiar) + Tr(", wolne jest ") + Foldery.Wielkosc(wolne) + Tr(". Opróżnij kosz albo wybierz inny dysk."); }
                Directory.CreateDirectory(p); var proba = Path.Combine(p, ".velivo-proba"); File.WriteAllText(proba, ""); File.Delete(proba);
                Ustawienia.Put("kosz-poprzednie", string.Join("|", Poprzednie.Concat(new[] { Dir }).Where(x => !string.Equals(x, p, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase)));
                Ustawienia.Put("kosz-miejsce", p); Praca = Tr("Przenoszę kosz…"); znak.Set(); return null;
            }
            catch (Exception ex) { return Tr("Nie mogę użyć tego miejsca: ") + ex.Message; }
        }

        static List<Partia> Partie(Dictionary<string, Pozycja> nazwy = null)
        {
            var l = new List<Partia>();
            foreach (var m in Miejsca) foreach (var d in Directory.GetDirectories(m)) foreach (var t in Directory.GetDirectories(d))
            {
                if (!DateTime.TryParseExact(Path.GetFileName(t), Format, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var czas)) continue;
                var p = new Partia { Sciezka = t, Folder = Path.GetFileName(d), Czas = czas }; l.Add(p);
                try
                {
                    foreach (var f in new DirectoryInfo(t).EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        p.Rozmiar += f.Length; p.Pliki++; if (nazwy == null) continue;
                        var k = p.Folder + f.FullName.Substring(t.Length); if (!nazwy.TryGetValue(k, out var z)) nazwy[k] = z = new Pozycja { Nazwa = f.Name, Folder = p.Folder };
                        z.Wersje++; z.Rozmiar += f.Length;
                    }
                }
                catch (Exception ex) { Log.Pisz("kosz " + t + ": " + ex.Message); }
            }
            return l;
        }
        // po 30 dniach i ponad ustaloną wielkość - od najstarszych; potem stan do okna
        static void Policz()
        {
            var nazwy = new Dictionary<string, Pozycja>(StringComparer.OrdinalIgnoreCase); var l = Partie(nazwy).OrderBy(x => x.Czas).ToList();
            long suma = l.Sum(x => x.Rozmiar), max = LimitGB * (1L << 30); var stare = new List<Partia>();
            foreach (var p in l) if ((DateTime.Now - p.Czas).TotalDays > Dni || max > 0 && suma > max) { stare.Add(p); suma -= p.Rozmiar; } else if (max == 0 || suma <= max) break;
            if (stare.Count > 0 && !oproznij) { Usun(stare, null); nazwy.Clear(); l = Partie(nazwy); }
            Interlocked.Exchange(ref rozmiar, l.Sum(x => x.Rozmiar));
            Stan = new Obraz { Rozmiar = Rozmiar, Pliki = l.Sum(x => x.Pliki), Najstarszy = l.Where(x => x.Pliki > 0).Select(x => (DateTime?)x.Czas).Min(), Najwieksze = nazwy.Values.OrderByDescending(x => x.Rozmiar).Take(4).ToList() };
        }
        static void Usun(List<Partia> l, string praca)
        {
            if (praca != null) Praca = praca; long b = 0; int n = 0;
            foreach (var p in l)
                try
                {
                    foreach (var f in new DirectoryInfo(p.Sciezka).EnumerateFiles("*", SearchOption.AllDirectories)) if (f.IsReadOnly) f.IsReadOnly = false;
                    Directory.Delete(p.Sciezka, true); Interlocked.Add(ref rozmiar, -p.Rozmiar); b += p.Rozmiar; n += p.Pliki; PustyFolder(Path.GetDirectoryName(p.Sciezka));
                }
                catch (Exception ex) { Log.Pisz("kosz - nie usunięte " + p.Sciezka + ": " + ex.Message); }
            if (n > 0) Log.Pisz("kosz: usunięte " + n + " plików, " + Foldery.Wielkosc(b));
        }
        static void PustyFolder(string d) { try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (Exception) { } }

        // zawartość z poprzednich miejsc do bieżącego; przerwane (zamknięty program) - dokończone przy następnym starcie: źródło znika dopiero po skopiowaniu
        static void Przenies()
        {
            var cel = Dir; if (!string.IsNullOrEmpty(Wybrane) && !string.Equals(cel, Wybrane, StringComparison.OrdinalIgnoreCase)) return;   // wybrany dysk odłączony
            foreach (var z in Miejsca.Where(x => !string.Equals(x, cel, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var d in Directory.GetDirectories(z)) foreach (var t in Directory.GetDirectories(d))
                {
                    if (oproznij) return;
                    if (!DateTime.TryParseExact(Path.GetFileName(t), Format, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)) continue;
                    Praca = Tr("Przenoszę kosz…");
                    try
                    {
                        var dt = Path.Combine(cel, Path.GetFileName(d), Path.GetFileName(t));
                        foreach (var f in Directory.GetFiles(t, "*", SearchOption.AllDirectories))
                        {
                            if (oproznij) return;
                            var df = dt + f.Substring(t.Length); Directory.CreateDirectory(Path.GetDirectoryName(df));
                            if (string.Equals(Path.GetPathRoot(f), Path.GetPathRoot(df), StringComparison.OrdinalIgnoreCase) && !File.Exists(df)) File.Move(f, df);
                            else { File.Copy(f, df, true); File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
                        }
                        Directory.Delete(t, true); PustyFolder(d);
                    }
                    catch (Exception ex) { Log.Pisz("kosz - przenoszenie " + t + ": " + ex.Message); }
                }
                PustyFolder(z);
            }
            Ustawienia.Put("kosz-poprzednie", string.Join("|", Poprzednie.Where(x => Directory.Exists(x) || !Directory.Exists(Path.GetPathRoot(x)))));
        }
        internal static string Pliki(int n) => n.ToString("N0") + (n == 1 ? Tr(" plik") : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? Tr(" pliki") : Tr(" plików"));
    }

    // okno Kosza
    sealed partial class Okno
    {
        Window koszW; Action koszOdswiez;
        static string KoszNapis => Tr("🗑 Kosz") + " · " + (Kosz.Stan == null ? "…" : Foldery.Wielkosc(Kosz.Rozmiar));

        void PokazKosz()
        {
            if (koszW != null) { koszW.Activate(); return; }
            Kosz.Przelicz();
            TextBlock Wiersz(string t, double s, Brush c = null, bool b = false) { var x = Txt(t, s, c, b); x.TextTrimming = TextTrimming.CharacterEllipsis; x.TextWrapping = TextWrapping.NoWrap; return x; }
            Border Karta(UIElement e, int kol, int kols = 1) { var b = new Border { Background = Card, BorderBrush = Velivo.VelivoTlo.K(0x22, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 13, 16, 13), Margin = new Thickness(kol == 0 ? 0 : 6, 0, kol == kols - 1 ? 0 : 6, 0), Child = e }; Grid.SetColumn(b, kol); return b; }
            Button Duzy(string t, Action a, Brush bg = null, string tip = null) { var b = Btn(t, a, bg, tip); b.FontSize = 16; b.Padding = new Thickness(15, 9, 15, 9); return b; }

            var g = new Grid { Width = 1060, Height = 548 }; foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star) }) g.RowDefinitions.Add(new RowDefinition { Height = h });
            // nagłówek i „Opróżnij kosz”
            var opr = Duzy(Tr("🗑 Opróżnij kosz"), () =>
            {
                var s = Kosz.Stan; if (s == null || s.Pliki == 0) return;
                if (Pytanie(Tr("Opróżnić kosz?"), Tr("Zniknie na stałe ") + Kosz.Pliki(s.Pliki) + Tr(" i odzyskasz ") + Foldery.Wielkosc(s.Rozmiar) + Tr(".\nWspólne foldery i inne komputery zostają bez zmian."), Tr("Opróżnij kosz"))) { Kosz.Oproznij(); koszOdswiez(); }
            }, B(0xA8, 0x32, 0x4A), Tr("Usuwa na stałe wszystko z kosza na tym komputerze"));
            opr.FontSize = 18; opr.Padding = new Thickness(22, 12, 22, 12); opr.Margin = new Thickness(12, 0, 0, 0);
            var na = new DockPanel(); DockPanel.SetDock(opr, Dock.Right); na.Children.Add(opr);
            na.Children.Add(new StackPanel { Children = { Txt(Tr("Kosz na tym komputerze"), 22, Fg, true), Txt(Tr("Usunięte pliki i poprzednie wersje ze wspólnych folderów. Po 30 dniach znikają same."), 15, Dim) } }); g.Children.Add(na);
            // trzy kafelki
            var kaf = new Grid { Margin = new Thickness(0, 14, 0, 14) }; Grid.SetRow(kaf, 1); g.Children.Add(kaf);
            foreach (var s in new[] { 1.25, 1, 1 }) kaf.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(s, GridUnitType.Star) });
            (TextBlock t, TextBlock a, TextBlock b) Kafel(int i, string t) { var x = (Txt(t, 15, Dim), Wiersz("…", 30, Fg, true), Wiersz("", 15, Dim)); kaf.Children.Add(Karta(new StackPanel { Children = { x.Item1, x.Item2, x.Item3 } }, i, 3)); return x; }
            var kIle = Kafel(0, Tr("W koszu jest")); var kMax = Kafel(1, Tr("Największa wielkość")); var kWol = Kafel(2, "");
            // co zajmuje miejsce | gdzie i ile
            var dol = new Grid(); Grid.SetRow(dol, 2); g.Children.Add(dol); dol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star) }); dol.ColumnDefinitions.Add(new ColumnDefinition());
            var lista = new StackPanel { Margin = new Thickness(0, 6, 0, 0) }; var otw = Duzy(Tr("📁 Otwórz folder kosza"), () => { Directory.CreateDirectory(Kosz.Dir); Uruchom(Kosz.Dir); }, null, Tr("Usunięte i poprzednie wersje plików – przywrócisz, przenosząc z powrotem")); otw.HorizontalAlignment = HorizontalAlignment.Left; otw.Margin = new Thickness(0, 8, 0, 0);
            var lewa = new DockPanel(); var lt = Txt(Tr("Co zajmuje miejsce"), 18, Fg, true); DockPanel.SetDock(lt, Dock.Top); DockPanel.SetDock(otw, Dock.Bottom); lewa.Children.Add(lt); lewa.Children.Add(otw); lewa.Children.Add(lista); dol.Children.Add(Karta(lewa, 0, 2));
            var prawa = new StackPanel(); dol.Children.Add(Karta(prawa, 1, 2));
            var gdzie = Wiersz("", 14); prawa.Children.Add(Txt(Tr("Gdzie jest kosz"), 18, Fg, true));
            prawa.Children.Add(new Border { Background = Field, CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 8, 0, 8), Child = gdzie });
            var zm = Duzy(Tr("📂 Zmień miejsce…"), () =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = Tr("Wybierz dysk albo folder na kosz – powstanie w nim folder „Velivo Kosz”, a obecna zawartość zostanie przeniesiona.") })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK && Kosz.ZmienMiejsce(d.SelectedPath) is string zle) Pytanie(Tr("Nie zmieniłem miejsca kosza"), zle, null);
                koszOdswiez();
            }, null, Tr("Kosz razem z zawartością przeniesie się na wybrany dysk")); zm.HorizontalAlignment = HorizontalAlignment.Left; prawa.Children.Add(zm);
            prawa.Children.Add(new Border { Height = 14 }); prawa.Children.Add(Txt(Tr("Największa wielkość"), 18, Fg, true));
            var chipyL = new WrapPanel { Margin = new Thickness(0, 9, 0, 3) }; prawa.Children.Add(chipyL); var limity = new List<(int gb, Button b)>();
            string Lim(int gb) => gb == 0 ? Tr("Bez limitu") : gb + " GB";
            foreach (var gb in new[] { 5, 20, 50, 100, 0 })
            {
                var ile = gb; var b = Duzy(Lim(gb), () =>
                {
                    if (ile == Kosz.LimitGB) return; long nad = Kosz.Rozmiar - ile * (1L << 30);
                    if (ile > 0 && nad > 0 && !Pytanie(Tr("Zmniejszyć kosz do ") + Lim(ile) + "?", Tr("Najstarsze pliki znikną na stałe – około ") + Foldery.Wielkosc(nad) + Tr(".\nWspólne foldery i inne komputery zostają bez zmian."), Tr("Zmniejsz kosz"))) return;
                    Kosz.LimitGB = ile; Kosz.Przelicz(); koszOdswiez();
                }); b.Padding = new Thickness(12, 9, 12, 9); chipyL.Children.Add(b); limity.Add((gb, b));
            }
            prawa.Children.Add(Txt(Tr("Gdy kosz się przepełni, najstarsze pliki znikają pierwsze."), 15, Dim));

            Kosz.Obraz pokazany = null;
            koszOdswiez = () =>
            {
                var s = Kosz.Stan; var pr = Kosz.Praca; int max = Kosz.LimitGB; long r = Kosz.Rozmiar; bool za = max > 0 && r > max * (1L << 30);
                kIle.a.Text = s == null ? Tr("liczę…") : Foldery.Wielkosc(r); kIle.a.Foreground = za ? Warn : Fg;
                kIle.b.Text = pr ?? (s == null ? "" : s.Pliki == 0 ? Tr("kosz jest pusty") : Kosz.Pliki(s.Pliki) + (s.Najstarszy is DateTime n ? Tr(" · najstarszy z ") + n.ToString("dd.MM.yyyy") : ""));
                kMax.a.Text = Lim(max); kMax.b.Text = max == 0 ? Tr("ustalasz ją niżej") : za ? Tr("przekroczona") : Tr("zajęte ") + r * 100 / (max * (1L << 30)) + " %"; kMax.b.Foreground = za ? Warn : Dim;
                try { var d = new DriveInfo(Path.GetPathRoot(Kosz.Dir)); kWol.t.Text = Tr("Wolne na dysku ") + d.Name.TrimEnd('\\'); kWol.a.Text = Foldery.Wielkosc(d.AvailableFreeSpace); kWol.a.Foreground = Ok; kWol.b.Text = Tr("z ") + Foldery.Wielkosc(d.TotalSize); } catch (Exception) { kWol.a.Text = "–"; }
                gdzie.Text = Kosz.Dir; gdzie.ToolTip = Kosz.Dir; opr.IsEnabled = pr == null && s != null && s.Pliki > 0; zm.IsEnabled = pr == null && s != null;
                foreach (var (gb, b) in limity) b.Background = gb == max ? Accent : Hover;
                if (s == null || s == pokazany) return; pokazany = s; lista.Children.Clear();
                void Poz(string t, string o, long b) { var w = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; var c = Txt(Foldery.Wielkosc(b), 16); c.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(c, Dock.Right); w.Children.Add(c); w.Children.Add(new StackPanel { ToolTip = t, Children = { Wiersz(t, 16), Wiersz(o, 13.5, Dim) } }); lista.Children.Add(w); }
                foreach (var p in s.Najwieksze) Poz(p.Nazwa, p.Folder + " · " + Tr("wersji: ") + p.Wersje, p.Rozmiar);
                int rn = s.Pliki - s.Najwieksze.Sum(x => x.Wersje); if (rn > 0) Poz(Tr("Pozostałe pliki"), Kosz.Pliki(rn), Math.Max(0, s.Rozmiar - s.Najwieksze.Sum(x => x.Rozmiar)));
                if (s.Pliki == 0) lista.Children.Add(Txt(Tr("Nic – kosz jest pusty."), 16, Dim));
            };
            var wa = SystemParameters.WorkArea;
            koszW = new Window { Title = Tr("Velivo Schowek – Kosz"), Width = Math.Min(1120, wa.Width), Height = Math.Min(630, wa.Height), MinWidth = 720, MinHeight = 405, WindowStartupLocation = WindowStartupLocation.CenterScreen, Owner = win, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"),
                Content = new Viewbox { Child = g, Margin = new Thickness(20, 14, 20, 16) } };   // mały ekran - całe okno mniejsze, nic nie ucieka i nie trzeba przewijać
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; tm.Tick += (a, e) => koszOdswiez(); tm.Start();
            koszW.Closed += (a, e) => { tm.Stop(); koszW = null; Odswiez(); };
            koszOdswiez(); koszW.Show();
        }

        // pytanie w kolorach Velivo; tak == null - sama wiadomość; Esc i zamknięcie = zostaw
        bool Pytanie(string tytul, string tresc, string tak)
        {
            bool wynik = false; var w = new Window { Title = Tr("Velivo Schowek"), Width = 640, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = koszW ?? win, ShowInTaskbar = false, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI") };
            var pr = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) }; var sp = new StackPanel { Margin = new Thickness(26, 22, 26, 20), Children = { Txt(tytul, 21, Fg, true), new Border { Height = 8 }, Txt(tresc, 16), pr } };
            void Dodaj(string t, Action a, Brush bg, bool esc) { var b = Btn(t, a, bg); b.FontSize = 16; b.Padding = new Thickness(18, 10, 18, 10); b.IsCancel = esc; pr.Children.Add(b); if (esc) w.Loaded += (s, e) => b.Focus(); }
            if (tak != null) Dodaj(tak, () => { wynik = true; w.Close(); }, B(0xA8, 0x32, 0x4A), false);
            Dodaj(tak == null ? Tr("Rozumiem") : Tr("Zostaw"), () => w.Close(), null, true);
            w.Content = sp; w.ShowDialog(); return wynik;
        }
    }
}
