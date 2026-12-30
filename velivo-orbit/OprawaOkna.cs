using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📌 to, co robią przyciski w oprawie: przesuwanie okna, pinezka i zdjęcie okna (właściciel 2026-12-27)
    sealed partial class Okno
    {
        internal bool Przeciaga { get; private set; } Brush bezRuchu;
        internal void Przeciagaj(IntPtr h, bool jedzie)
        {
            if (EkranOkna(h) is DrugiEkran de) { if (!jedzie) { de.Opraw(); ZapamietajMiejsce(h, de.P); } return; }
            if (przestrzen == null) return; Przeciaga = jedzie && !Przypiety(h); if (jedzie) { if (Przeciaga) { bezRuchu = Background; Background = TapetaRamy(ActualWidth, ActualHeight); przestrzen.KosmosPod(h); listwa?.Opraw(); } return; }   // sama oprawa jedzie z oknem, a dookoła widać tło Orbita
            if (bezRuchu != null) { Background = bezRuchu; bezRuchu = null; } listwa?.Opraw(); if (ZapamietajMiejsce(h, przestrzen)) ZapamietajTunel(h);
        }
        bool ZapamietajMiejsce(IntPtr h, Przestrzen p) { var s = p.Stoi(h); var prog = Win.Program(h).ToLowerInvariant(); if (s == null || prog == "") return false; U.MiejscaOkien[prog] = s; Zapisz(); Dzwiek.Graj("odlozenie"); return true; }

        internal void OprawOkno(IntPtr h) { if (Przypiety(h)) UstawPrzypiete(); else if (EkranOkna(h) is DrugiEkran e) e.Opraw(); else listwa?.Opraw(); }

        // ---------- zwykłe okno Windows ----------
        // bezpiecznik (właściciel 2026-12-27: „żeby przełączyć okno na standardowe windows”): program, który nie dogaduje się z naszą oprawą, dostaje swoje okno i tak już się otwiera. Wraca przyciskiem z meldunku albo z menu programu
        internal void ZwykleOkno(IntPtr h, bool zwykle, bool raz = false)
        {
            if (przestrzen == null) return; var prog = Win.KluczOkna(h).ToLowerInvariant(); if (prog == "") { Melduj(Meldunki.Blad, Tr("Nie udało się zmienić okna"), Tr("Windows nie pozwala sprawdzić, jaki to program")); return; } if (Przypiety(h)) OdepnijOkno(h); if (!zwykle || !raz) ZapamietajZwykle(prog, zwykle); przestrzen.Raz(h, zwykle && raz); Dzwiek.Graj("odlozenie");
            if (!zwykle) { PokazProgram(h); return; } var nazwa = Win.Tytul(h); PrzO(h).Oddaj(h); Win.Pokaz(h); Potem(1000, () => Melduj(Meldunki.Gotowe, Tr(raz ? "Zwykłe okno: tylko raz" : "Zwykłe okno: zawsze"), nazwa, Tr("W oprawie Orbit"), () => ZwykleOkno(h, false)));   // dopiero gdy wiadomo, czy pod oknem są Stery, czy Kosmos
        }

        void WyborZwyklego(Action raz, Action zawsze) => Krag(Srodek(), Tr("Zwykłe okno Windows"), new List<(string, Action)> { (Tr("Tylko raz"), raz), (Tr("Do odwołania"), zawsze) }, true, "o-okno", "przypiete");

        // ---------- pinezka ----------
        readonly Dictionary<IntPtr, Oprawa> przypiete = new Dictionary<IntPtr, Oprawa>(); internal bool Przypiety(IntPtr h) => przypiete.ContainsKey(h);
        internal void Przypnij(IntPtr h)
        {
            if (przestrzen == null) return; if (Przypiety(h)) { OdepnijOkno(h); Dzwiek.Graj("odlozenie"); Win.Pokaz(h); przestrzen.Pokaz(h); return; }
            if (!przestrzen.Przypnij(h)) { Powiedz(Tr("Tego okna nie da się przypiąć")); return; } przypiete[h] = new Oprawa(this, 28); DoKregow(); przestrzen.NaWierzch(h); UstawPrzypiete(); Dzwiek.Graj("odlozenie"); Powiedz(Tr("Okno zostaje na wierzchu. Otwórz teraz drugi program"));
        }
        void OdepnijOkno(IntPtr h) { if (!przypiete.TryGetValue(h, out var x)) return; przypiete.Remove(h); x.Close(); przestrzen?.Odepnij(h); }
        // co 0,4 s i przy każdej zmianie programu; rysowane tylko, gdy coś się zmieniło
        void UstawPrzypiete()
        {
            if (przypiete.Count == 0 || przestrzen == null || Przestrzen.NakladkaTeraz) return; foreach (var h in przypiete.Keys.ToList())
            {
                var x = przypiete[h]; if (!przestrzen.Jest(h)) { przypiete.Remove(h); x.Close(); continue; } if (!Win.Widoczne(h) || !Pulpit.Tutaj(h)) { x.Schowaj(); continue; }
                przestrzen.Dopasuj(h); if (!przestrzen.Wlasna(h)) { OdepnijOkno(h); Win.Pokaz(h); przestrzen.Pokaz(h); continue; }   // program sam przeszedł na cały ekran
                double s = przestrzen.Skala; int P(double v) => (int)Math.Round(v * s); var r = przestrzen.Pole(h); var prog = Win.Program(h);
                x.Pokaz(new Przestrzen.Prostokat { L = r.L - P(8), T = r.T - P(46), R = r.R + P(8), B = r.B + P(8) }, new List<Oprawa.Otwor> { new Oprawa.Otwor { H = h, P = r, Tytul = Win.Tytul(h), Teraz = true, Wlasne = true, Przypiete = true, Stala = przestrzen.Stala(h), Rog = U.Rog(prog).R } }, s, false, IkonaProgramu(prog, i => UstawPrzypiete()));
            }
        }
        // oprawa programu pod spodem zajmuje cały ekran, więc po jej wyjściu na wierzch przypięte okna wracają nad nią
        internal void PrzypieteNadOprawa(Oprawa o) { foreach (var x in przypiete) if (o.Widac && x.Value.Widac && Przestrzen.Nad(o.Uchwyt, x.Key)) przestrzen.NaWierzch(x.Key); if (przypiete.Count > 0) UstawPrzypiete(); }

        // ---------- ulubione ----------
        // to, co leży w „Moich skrótach” i nie zostało zdjęte z okienka. Najwyżej dwa rzędy, od ostatnio używanych albo alfabetycznie (właściciel 2026-12-29); reszta pod „Pokaż”
        const int UlubionychNaj = 18; static readonly string[] SortyOkienka = { "Ostatnio użyte", "Nazwa A–Z", "Moja kolejność" };
        internal List<WpisSterow> Ulubione()
        {
            var l = Wszystko.Where(r => U.WSkrotach(r) && !U.Usuniete.Contains(r.Id) && !U.BezOkienka.Contains(r.Id)).OrderBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (U.SortOkienka == 0) l = l.OrderByDescending(Uzywane.Kiedy).ToList(); else if (U.SortOkienka == 2) { var kolej = Pasek.Ulozone(l.Select(r => r.Id).Distinct().ToList(), U.KolejUlubionych); l = l.OrderBy(r => kolej.IndexOf(r.Id)).ToList(); } return l.Select(r => new WpisSterow { K = r.Id, R = r, Prog = r.Cel }).ToList();
        }
        // własna kolejność jest do wyboru dopiero, gdy ktoś coś przestawił
        void ZmienSortOkienka() { U.SortOkienka = (U.SortOkienka + 1) % (U.KolejUlubionych.Count > 0 ? 3 : 2); Dzwiek.Graj("wiecej", U.SortOkienka); Zapisz(); }
        // ---------- narzędzia ----------
        // jedna ikona w oprawie zamiast gwiazdki: u góry podstawowe narzędzia, pod nimi ulubione (właściciel 2026-12-27, makieta zatwierdzona)
        internal static readonly string[] NarzedziaNaStart = { "kalk", "notatnik", "wycinanie", "paint", "lupa", "minutnik", "dziala", "zarzadca" }; const int NarzedziNaj = 18; const string DoNarzedzi = "narzedzia";
        List<string> ListaNarzedzi => U.Narzedzia ?? (U.Narzedzia = NarzedziaNaStart.ToList());
        (string nazwa, string rys, Action a) Narzedzie(string id)
        {
            void Kosmos1(Action a) { if (!WidacKosmos) DoKregow(); a(); } switch (id)
            {
                case "kalk": return (Tr("Kalkulator"), "n-kalk", () => Puszczaj("calc.exe", Tr("Kalkulator"), false));
                case "notatnik": return (Tr("Notatnik"), "n-notatnik", () => Puszczaj("notepad.exe", Tr("Notatnik"), false));
                case "wycinanie": return (Tr("Wycinanie"), "n-wycinanie", () => Puszczaj("ms-screenclip:", Tr("Wycinanie"), false));
                case "paint": return ("Paint", "n-paint", () => Puszczaj("mspaint.exe", "Paint", false));
                case "lupa": return (Tr("Lupa"), "o-lupa", () => Puszczaj("magnify.exe", Tr("Lupa"), false));
                case "minutnik": return (Tr("Minutnik"), "z-minutnik", () => Kosmos1(() => Zegar(ZMinutnik)));
                case "dziala": return (Tr("Co działa"), "n-dziala", () => Puszczaj("taskmgr.exe", Tr("Co działa"), false));
                case "zarzadca": return (Tr("Pliki"), "zarzadca", () => Kosmos1(() => OtworzZarzadce()));
            }
            return (null, null, null);
        }
        // program odinstalowany albo plik usunięty: nie pokazuje się, ale wraca razem z nimi
        internal List<WpisSterow> Narzedzia()
        {
            var l = new List<WpisSterow>(); foreach (var id in ListaNarzedzi) { var (n, rys, a) = Narzedzie(id); if (n != null) l.Add(new WpisSterow { K = id, Nazwa = n, Obraz = Kolo.Rysunek(rys), A = a }); else if (id.StartsWith("r:", StringComparison.Ordinal) && Wszystko.FirstOrDefault(r => r.Id == id.Substring(2)) is Rzecz z) l.Add(new WpisSterow { K = id, R = z, Prog = z.Cel }); } return l;
        }
        void DoNarzedziowni(string id)
        {
            if (ListaNarzedzi.Contains(id)) return; if (ListaNarzedzi.Count >= NarzedziNaj) { Powiedz(Tr("Narzędzi jest już dużo. Najpierw wyjmij któreś")); return; } ListaNarzedzi.Add(id); Dzwiek.Graj("odlozenie"); Zapisz(); Zrobione(Tr("Dodane do narzędzi: ") + NazwaWpisu(Narzedzia().Last()));
        }
        void DodajNarzedzie()
        {
            var brak = NarzedziaNaStart.Where(id => !ListaNarzedzi.Contains(id)).ToList(); var m = brak.Select(id => (Narzedzie(id).nazwa, (Action)(() => DoNarzedziowni(id)))).ToList(); m.Add((Tr("Program"), () => DodajDo(DoNarzedzi))); m.Add((Tr("Plik albo folder"), () => ZDysku(DoNarzedzi)));
            Krag(Srodek(), Tr("Co dodać?"), m, true, brak.Select(id => Narzedzie(id).rys).Concat(new[] { "programy", "pliki" }).ToArray());
        }

        // ---------- okienko ----------
        // „Organizuj” (właściciel 2026-12-27: „brakuje też organizuj i będzie miało oczywiście wpływ na ustawienia”): przeciągnięcie albo dwa kliknięcia zamieniają miejsca, krzyżyk wyjmuje. Kolejność zapisuje się od razu i wchodzi do własnych ustawień
        static int KolumnyOkienka(int narz, int ulub, double miejsce) => Math.Min(Math.Max(1, (int)((miejsce - NazwaW - 60) / WpisW)), Math.Max(6, Math.Max(Math.Min(8, narz), Kolumny(Math.Max(1, Math.Min(UlubionychNaj, ulub)), miejsce))));
        internal double SzerokoscOkienka(double miejsce) => NazwaW + KolumnyOkienka(Narzedzia().Count, Ulubione().Count, miejsce) * WpisW + 44 + 24;
        internal void RysujNarzedzia(Canvas pl, double miejsce, Point skad, Action zamknij, Action<bool> uklada, string teraz = null)
        {
            var narz = Narzedzia(); var ulub = Ulubione(); int kol = KolumnyOkienka(narz.Count, ulub.Count, miejsce); bool sort = ulub.Count > 1; ulub = ulub.Take(2 * kol).ToList(); Size Sz(int ile) => new Size(NazwaW + kol * WpisW + 44, Math.Max(1, Math.Ceiling(ile / (double)kol)) * WpisH + 18); Size s1 = Sz(narz.Count), s2 = Sz(ulub.Count); if (sort) s2.Height = Math.Max(s2.Height, 146);
            pl.Children.Clear(); pl.Width = s1.Width + 24; pl.Height = s1.Height + s2.Height + 20; var kap = Kapsula(new Size(s1.Width, s1.Height + s2.Height)); Canvas.SetLeft(kap, 12); Canvas.SetTop(kap, 6); pl.Children.Add(kap);
            var kreska = new System.Windows.Shapes.Rectangle { Width = s1.Width - 80, Height = 1, Fill = Kolo.Linia, IsHitTestVisible = false }; Canvas.SetLeft(kreska, 52); Canvas.SetTop(kreska, 6 + s1.Height); pl.Children.Add(kreska);
            void Kosmos1(Action a) { zamknij(); if (!WidacKosmos) DoKregow(); a(); } void Tryb(string t) { uklada(t != null); RysujNarzedzia(pl, miejsce, skad, zamknij, uklada, t); }
            void Sekcja(string id, string tytul, double y, Size s, List<WpisSterow> l, Action<List<string>> kolej, Action<WpisSterow> wyjmij, string krzyzyk, Action dodaj, params (string, Action)[] zwykle)
            {
                bool org = teraz == id; Kolo wziete1 = null; var kola = new List<Kolo>(); void Zamien(int a, int b) { var k = l.Select(x => x.K).ToList(); (k[a], k[b]) = (k[b], k[a]); kolej(k); Zapisz(); Dzwiek.Graj("odlozenie"); Tryb(id); }
                Action<Kolo, WpisSterow> klik = !org ? (Action<Kolo, WpisSterow>)null : (k, x) =>
                {
                    if (wziete1 == null) { wziete1 = k; k.Opacity = 0.55; Powiedz(Tr("Teraz kliknij to, z czym zamienić miejsce")); return; } if (wziete1 == k) { k.Opacity = 1; wziete1 = null; return; } Zamien(kola.IndexOf(wziete1), kola.IndexOf(k));
                };
                int byly = pl.Children.OfType<Kolo>().Count(); RysujGrupe(pl, 12, y, s, miejsce, skad, id, l, zamknij, Kosmos1, (tytul, org ? new (string, Action)[] { (Tr("Gotowe"), () => Tryb(null)), (Tr("Dodaj"), () => Kosmos1(dodaj)) } : zwykle.Concat(new (string, Action)[] { (Tr("Organizuj"), () => Tryb(id)) }).ToArray()), klik, kol);
                if (org) { kola.AddRange(pl.Children.OfType<Kolo>().Skip(byly)); for (int i = 0; i < kola.Count; i++) { int nr = i; Uklada(pl, kola, nr, krzyzyk + ": " + NazwaWpisu(l[nr]), () => { wyjmij(l[nr]); Tryb(id); }, Zamien); } }
            }
            Sekcja(DoNarzedzi, Tr("Narzędzia pokładowe"), 6, s1, narz, k => { var reszta = ListaNarzedzi.Where(x => !k.Contains(x)).ToList(); U.Narzedzia = k.Concat(reszta).ToList(); }, x => { ListaNarzedzi.Remove(x.K); Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione(Tr("Wyjęte z narzędzi: ") + NazwaWpisu(x)); }, Tr("Wyjmij z narzędzi"), DodajNarzedzie);
            Sekcja("ulubione", Tr("Ulubione"), 6 + s1.Height, s2, ulub, k => { Pasek.Zapamietaj(U.KolejUlubionych, k); U.SortOkienka = 2; }, x => ZOkienka(x.R), Tr("Zdejmij z okienka"), DodajUlubione, new (string, Action)[] { (Tr("Pokaż"), () => Kosmos1(() => OtworzMiejsce("skroty"))), (Tr(SortyOkienka[U.SortOkienka]), () => { ZmienSortOkienka(); Tryb(null); }) }.Take(sort ? 2 : 1).ToArray());
            if (ulub.Count > 0) return; var pusto = Kolo.T(Tr("Nie masz jeszcze ulubionych. Prawy przycisk na pliku albo folderze i „Dodaj do ulubionych”"), 14, FontWeights.Normal, Kolo.Szary); pusto.Width = Math.Min(460, s2.Width - NazwaW - 70); Canvas.SetLeft(pusto, 12 + 20 + NazwaW + 20); Canvas.SetTop(pusto, 6 + s1.Height + 38); pl.Children.Add(pusto);
        }
        // krzyżyk i przeciąganie jednego kółka
        void Uklada(Canvas pl, List<Kolo> kola, int nr, string opis, Action wyjmij, Action<int, int> zamien)
        {
            var k = kola[nr]; var x = new Kolo(24, Kolo.TloMenu, Kolo.Linia) { ToolTip = Listwa.Dymek(opis) }; System.Windows.Automation.AutomationProperties.SetName(x, opis);
            x.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), Stroke = Kolo.B(0xFFFF8F6B), StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Panel.SetZIndex(x, 6); x.Postaw(pl, new Point(k.Srodek.X + k.D * 0.4, k.Srodek.Y - k.D * 0.36)); x.Click += (q, e) => wyjmij();
            Point od = new Point(); bool trzyma = false, jedzie = false; k.PreviewMouseLeftButtonDown += (q, e) => { od = e.GetPosition(pl); trzyma = true; jedzie = false; };
            k.PreviewMouseMove += (q, e) => { if (!trzyma || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return; var d = e.GetPosition(pl) - od; if (!jedzie && d.Length < 9) return; if (!jedzie) { jedzie = true; Panel.SetZIndex(k, 10); k.CaptureMouse(); } k.Przesun(d.X, d.Y); e.Handled = true; };
            k.LostMouseCapture += (q, e) => { if (jedzie) { jedzie = trzyma = false; Panel.SetZIndex(k, 0); k.Przesun(0, 0); } };
            k.PreviewMouseLeftButtonUp += (q, e) =>
            {
                trzyma = false; if (!jedzie) return; jedzie = false; e.Handled = true; k.ReleaseMouseCapture(); var c = k.Srodek + (e.GetPosition(pl) - od); int b = Enumerable.Range(0, kola.Count).OrderBy(n => (kola[n].Srodek - c).Length).First(); if (b != nr && (kola[b].Srodek - c).Length < WpisW) zamien(nr, b); else { Panel.SetZIndex(k, 0); k.Przesun(0, 0); }
            };
        }
        void ZUlubionych(Rzecz r)
        {
            U.ZUlubionych(r); if (U.WSkrotach(r) && U.Wlasne.ContainsKey(r.Otworz)) { UsunSkrot(r); return; } Zapisz(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" nie jest już w ulubionych"));
        }
        // krzyżyk w okienku zdejmuje tylko stąd: wcześniej wyjmował rzecz ze wszystkich księżyców (właściciel 2026-12-29). Wraca przez „Dodaj”
        void ZOkienka(Rzecz r) { if (!U.BezOkienka.Contains(r.Id)) U.BezOkienka.Add(r.Id); Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione(Krotka(r.Nazwa), Tr(": zdjęte z okienka. Na księżycu leży dalej")); }
        void DoOkienka(List<Rzecz> l) { foreach (var r in l) U.BezOkienka.Remove(r.Id); Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione(l.Count == 1 ? Krotka(l[0].Nazwa) : Tr("Wszystkie"), Tr(": znowu w okienku")); }
        void DodajUlubione()
        {
            var m = new List<(string, Action)>(); var rys = new List<string>(); var bez = Enumerable.Reverse(U.BezOkienka).Select(id => Wszystko.FirstOrDefault(r => r.Id == id)).Where(r => r != null && U.WSkrotach(r) && !U.Usuniete.Contains(r.Id)).ToList();
            if (bez.Count > 0) { m.Add((Tr("Zdjęte z okienka"), () => Wieniec(Tr("Co ma wrócić do okienka?"), bez.Take(12).Select(r => new Punkt { R = r, A = p => DoOkienka(new List<Rzecz> { r }) }).ToList(), null))); rys.Add("u-ostatnio"); } if (bez.Count > 1) { m.Add((Tr("Przywróć wszystkie"), () => DoOkienka(bez))); rys.Add("u-odnowa"); }
            m.Add((Tr("Program do Moich skrótów"), () => DodajDo("skroty"))); rys.Add("programy"); m.Add((Tr("Plik albo folder z dysku"), () => ZDysku("skroty"))); rys.Add("pliki"); Krag(Srodek(), Tr("Co dodać?"), m, true, rys.ToArray());
        }

        // ---------- zdjęcie okna ----------
        // sam program, bez ramki i reszty ekranu; do schowka i do folderu Obrazy
        internal void ZdjecieOkna(IntPtr h, Przestrzen.Prostokat pole)
        {
            ZamknijPodgladKadru(); pole = PrzO(h)?.Pole(h) ?? pole; ZrobZdjecie(() => Zlap(h, pole), Path.GetFileNameWithoutExtension(Win.Program(h)), Tr("Ten program nie pozwala zrobić zdjęcia swojego okna"));
        }
        void ZrobZdjecie(Func<BitmapSource> zlap, string nazwa, string brak)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                BitmapSource b = null; string plik = null, blad = null; try { b = zlap(); } catch (Exception ex) { Dziennik.Blad(ex, "zdjęcie okna"); } if (b != null) try { plik = ZapiszZdjecie(b, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), nazwa, DateTime.Now); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "zdjęcie okna"); blad = ex.Message; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (b == null) { Melduj(Meldunki.Blad, Tr("Zdjęcie nieudane"), brak); return; }
                    ObrazDoSchowka(b, 0, ok => { if (plik != null) PokazPodglad(plik, b, Tr(ok ? "Zapisane w Obrazach i skopiowane" : "Zapisane w Obrazach")); else Melduj(ok ? Meldunki.Nowe : Meldunki.Blad, Tr(ok ? "Zdjęcie tylko w schowku" : "Zdjęcie nieudane"), Tr("Nie udało się zapisać pliku: ") + blad); });
                }));
            });
        }
        // null = Windows nie dał obrazu (chroniony film, zawieszony program)
        static BitmapSource Zlap(IntPtr h, Przestrzen.Prostokat pole)
        {
            if (!GetWindowRect(h, out var o)) return null; return Rogi.Zdjecie(h, (dc, bity, w, wys) =>
            {
                int l = Math.Max(0, pole.L - o.L), t = Math.Max(0, pole.T - o.T), sz = Math.Min(w - l, pole.W), wy = Math.Min(wys - t, pole.H); if (sz < 1 || wy < 1) return (BitmapSource)null; var p = new int[sz * wy]; for (int y = 0; y < wy; y++) Marshal.Copy(IntPtr.Add(bity, (int)(((long)(t + y) * w + l) * 4)), p, y * sz, sz);
                if (p.All(x => (x & 0xFFFFFF) == 0)) return null; var b = BitmapSource.Create(sz, wy, 96, 96, PixelFormats.Bgr32, null, p, sz * 4); b.Freeze(); return b;
            });
        }
        internal static string ZapiszZdjecie(BitmapSource b, string folder, string nazwa, DateTime kiedy)
        {
            Directory.CreateDirectory(folder); string rdzen = Path.Combine(folder, nazwa + " " + kiedy.ToString("yyyy-MM-dd HH.mm.ss")), f = rdzen + ".png"; for (int i = 2; File.Exists(f); i++) f = rdzen + " (" + i + ").png";
            var k = new PngBitmapEncoder(); k.Frames.Add(BitmapFrame.Create(b)); using (var s = new FileStream(f, FileMode.CreateNew)) k.Save(s); return f;
        }
        // schowek bywa zajęty przez inny program - kilka prób
        internal static Action<BitmapSource, string> WlozObraz = (b, plik) => { var d = new DataObject(); d.SetImage(b); if (plik != null) d.SetFileDropList(new System.Collections.Specialized.StringCollection { plik }); Clipboard.SetDataObject(d, true); };   // w próbach podstawiane
        void ObrazDoSchowka(BitmapSource b, int proba, Action<bool> koniec, string plik = null)
        {
            try { WlozObraz(b, plik); koniec(true); } catch (ExternalException ex)
            {
                if (proba > 8) { Dziennik.Blad(ex, "schowek"); koniec(false); return; } var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); ObrazDoSchowka(b, proba + 1, koniec, plik); }); z.Start();
            }
        }
    }
}
