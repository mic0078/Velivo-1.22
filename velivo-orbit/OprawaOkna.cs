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
        internal List<WpisSterow> Ulubione() => Wszystko.Where(r => U.WSkrotach(r) && !U.Usuniete.Contains(r.Id)).OrderBy(r => r.Folder ? 0 : r.Program ? 2 : 1).ThenBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase).Take(UlubionychNaj).Select(r => new WpisSterow { K = r.Id, R = r, Prog = r.Cel }).ToList();
        internal void RysujUlubione(Canvas pl, Size s, double miejsce, Point skad, List<WpisSterow> l, Action zamknij) => RysujGrupe(pl, 12, 6, s, miejsce, skad, "skroty", l, zamknij, a => { if (!WidacKosmos) DoKregow(); a(); }, (Tr("Ulubione"), Tr("Pokaż"), () => OtworzMiejsce("skroty")));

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
