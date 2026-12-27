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
            if (przestrzen == null) return; Przeciaga = jedzie && !Przypiety(h); if (jedzie) { if (Przeciaga) { bezRuchu = Background; Background = Kolo.Tapeta(); przestrzen.KosmosPod(h); listwa?.Opraw(); } return; }   // sama oprawa jedzie z oknem, a dookoła widać tło Orbita
            if (bezRuchu != null) { Background = bezRuchu; bezRuchu = null; } listwa?.Opraw(); var s = przestrzen.Stoi(h); if (s == null) return; U.MiejscaOkien[Win.Program(h).ToLowerInvariant()] = s; Zapisz(); Dzwiek.Graj("odlozenie");
        }

        internal void OprawOkno(IntPtr h) { if (Przypiety(h)) UstawPrzypiete(); else listwa?.Opraw(); }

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
        internal void PrzypieteNadOprawa(Oprawa o) { foreach (var x in przypiete) if (o.IsVisible && x.Value.IsVisible && Przestrzen.Nad(o.Uchwyt, x.Key)) przestrzen.NaWierzch(x.Key); if (przypiete.Count > 0) UstawPrzypiete(); }

        // ---------- ulubione ----------
        // to, co leży w „Moich skrótach”: najpierw foldery i pliki, potem programy; reszta pod „Pokaż”
        const int UlubionychNaj = 18;
        internal List<WpisSterow> Ulubione()
        {
            var l = Wszystko.Where(r => U.WSkrotach(r) && !U.Usuniete.Contains(r.Id)).OrderBy(r => r.Folder ? 0 : r.Program ? 2 : 1).ThenBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList(); var kolej = Pasek.Ulozone(l.Select(r => r.Id).Distinct().ToList(), U.KolejUlubionych);
            return l.OrderBy(r => kolej.IndexOf(r.Id)).Take(UlubionychNaj).Select(r => new WpisSterow { K = r.Id, R = r, Prog = r.Cel }).ToList();
        }
        // „Organizuj” (właściciel 2026-12-27: „brakuje też organizuj i będzie miało oczywiście wpływ na ustawienia”): przeciągnięcie albo dwa kliknięcia zamieniają miejsca, krzyżyk wyjmuje z ulubionych. Kolejność zapisuje się od razu i wchodzi do własnych ustawień
        internal void RysujUlubione(Canvas pl, double miejsce, Point skad, Action zamknij, Action<bool> uklada, bool teraz = false)
        {
            var l = Ulubione(); if (l.Count == 0) { zamknij(); return; } var s = RozmiarGrupy(l.Count, miejsce); pl.Children.Clear(); pl.Width = s.Width + 24; pl.Height = s.Height + 20; void Kosmos1(Action a) { zamknij(); if (!WidacKosmos) DoKregow(); a(); } void Jeszcze(bool t) { uklada(t); RysujUlubione(pl, miejsce, skad, zamknij, uklada, t); }
            void Zamien(int a, int b) { var id = l.Select(x => x.K).ToList(); (id[a], id[b]) = (id[b], id[a]); Pasek.Zapamietaj(U.KolejUlubionych, id); Zapisz(); Dzwiek.Graj("odlozenie"); Jeszcze(true); }
            Kolo wziete1 = null; var kola = new List<Kolo>(); Action<Kolo, WpisSterow> klik = !teraz ? (Action<Kolo, WpisSterow>)null : (k, x) =>
            {
                if (wziete1 == null) { wziete1 = k; k.Opacity = 0.55; Powiedz(Tr("Teraz kliknij to, z czym zamienić miejsce")); return; } if (wziete1 == k) { k.Opacity = 1; wziete1 = null; return; } Zamien(kola.IndexOf(wziete1), kola.IndexOf(k));
            };
            RysujGrupe(pl, 12, 6, s, miejsce, skad, "skroty", l, zamknij, a => Kosmos1(a), (Tr("Ulubione"), teraz ? new (string, Action)[] { (Tr("Gotowe"), () => Jeszcze(false)), (Tr("Dodaj"), () => Kosmos1(DodajUlubione)) } : new (string, Action)[] { (Tr("Pokaż"), () => Kosmos1(() => OtworzMiejsce("skroty"))), (Tr("Organizuj"), () => Jeszcze(true)) }), klik);
            if (!teraz) return; kola.AddRange(pl.Children.OfType<Kolo>()); for (int i = 0; i < kola.Count; i++)
            {
                var k = kola[i]; var r = l[i].R; int nr = i; var x = new Kolo(24, Kolo.TloMenu, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Wyjmij z ulubionych")) }; System.Windows.Automation.AutomationProperties.SetName(x, Tr("Wyjmij z ulubionych") + ": " + r.Nazwa);
                x.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), Stroke = Kolo.B(0xFFFF8F6B), StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Panel.SetZIndex(x, 6); x.Postaw(pl, new Point(k.Srodek.X + k.D * 0.4, k.Srodek.Y - k.D * 0.36));
                x.Click += (q, e) => { ZUlubionych(r); Jeszcze(true); };
                Point od = new Point(); bool trzyma = false, jedzie = false; k.PreviewMouseLeftButtonDown += (q, e) => { od = e.GetPosition(pl); trzyma = true; jedzie = false; };
                k.PreviewMouseMove += (q, e) => { if (!trzyma || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return; var d = e.GetPosition(pl) - od; if (!jedzie && d.Length < 9) return; if (!jedzie) { jedzie = true; Panel.SetZIndex(k, 10); k.CaptureMouse(); } k.Przesun(d.X, d.Y); e.Handled = true; };
                k.LostMouseCapture += (q, e) => { if (jedzie) { jedzie = trzyma = false; Panel.SetZIndex(k, 0); k.Przesun(0, 0); } };
                k.PreviewMouseLeftButtonUp += (q, e) =>
                {
                    trzyma = false; if (!jedzie) return; jedzie = false; e.Handled = true; k.ReleaseMouseCapture(); var c = k.Srodek + (e.GetPosition(pl) - od); int b = Enumerable.Range(0, kola.Count).OrderBy(n => (kola[n].Srodek - c).Length).First(); if (b != nr && (kola[b].Srodek - c).Length < WpisW) Zamien(nr, b); else { Panel.SetZIndex(k, 0); k.Przesun(0, 0); }
                };
            }
        }
        void ZUlubionych(Rzecz r)
        {
            U.ZUlubionych(r); if (U.WSkrotach(r) && U.Wlasne.ContainsKey(r.Otworz)) { UsunSkrot(r); return; } Zapisz(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); Powiedz(Krotka(r.Nazwa) + Tr(" nie jest już w ulubionych"));
        }
        void DodajUlubione() => Krag(Srodek(), Tr("Co dodać?"), new List<(string, Action)> { (Tr("Program do Moich skrótów"), () => DodajDo("skroty")), (Tr("Plik albo folder z dysku"), () => ZDysku("skroty")) });

        // ---------- zdjęcie okna ----------
        // sam program, bez ramki i reszty ekranu; do schowka i do folderu Obrazy
        internal void ZdjecieOkna(IntPtr h, Przestrzen.Prostokat pole)
        {
            pole = przestrzen?.Pole(h) ?? pole; var prog = Win.Program(h); ThreadPool.QueueUserWorkItem(_ =>
            {
                BitmapSource b = null; string plik = null, blad = null; try { b = Zlap(h, pole); } catch (Exception ex) { Dziennik.Blad(ex, "zdjęcie okna"); } if (b != null) try { plik = ZapiszZdjecie(b, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Path.GetFileNameWithoutExtension(prog), DateTime.Now); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { Dziennik.Blad(ex, "zdjęcie okna"); blad = ex.Message; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (b == null) { Melduj(Meldunki.Blad, Tr("Zdjęcie nieudane"), Tr("Ten program nie pozwala zrobić zdjęcia swojego okna")); return; }
                    ObrazDoSchowka(b, 0, ok => { if (plik != null) Melduj(Meldunki.Gotowe, Tr("Zdjęcie gotowe"), Path.GetFileName(plik) + (ok ? " · " + Tr("jest też w schowku") : ""), Tr("Pokaż"), () => PokazWZarzadcy(Path.GetDirectoryName(plik), plik)); else Melduj(ok ? Meldunki.Nowe : Meldunki.Blad, Tr(ok ? "Zdjęcie tylko w schowku" : "Zdjęcie nieudane"), Tr("Nie udało się zapisać pliku: ") + blad); });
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
        void ObrazDoSchowka(BitmapSource b, int proba, Action<bool> koniec)
        {
            try { var d = new DataObject(); d.SetImage(b); Clipboard.SetDataObject(d, true); koniec(true); } catch (ExternalException ex)
            {
                if (proba > 8) { Dziennik.Blad(ex, "schowek"); koniec(false); return; } var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); ObrazDoSchowka(b, proba + 1, koniec); }); z.Start();
            }
        }
    }
}
