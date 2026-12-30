using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🖥 każdy pulpit ma swoje tło i swoją kulę (właściciel 2026-12-30). Wybór zapisuje się dla pulpitu, na którym się jest (Uklad.TloTu, KulaTu), a po przejściu na inny widok się do niego dopasowuje
    sealed partial class Okno
    {
        (int kula, bool siatka) naPolu;   // co jest narysowane w Kosmosie
        string NaTymPulpicie => Pulpit.Ile > 1 ? "  ·  " + Pulpit.Nazwa(Pulpit.Teraz) : "";
        // Kosmos na połowie pokazuje swój pulpit także wtedy, gdy pracuje się w programie na drugiej połowie
        void StronaWygladu() => U.Strona = polowa >= 0 ? pulpitPolowy : Pulpit.Teraz;
        void ZmienionyPulpit() { StronaWygladu(); Dispatcher.BeginInvoke(new Action(() => DopasujWyglad(true)), DispatcherPriority.DataBind); }
        // nic nie robi, gdy oba pulpity wyglądają tak samo
        void DopasujWyglad(bool rysuj)
        {
            if (rysujeDrugi || zamyka) return; StronaWygladu();
            if (TloKosmosu.Inne(U.TloTu, U.TloPlikTu)) { film?.Zamknij(); film = null; TloKosmosu.Start(U.TloTu, U.TloPlikTu); Application.Current.Resources["Tapeta"] = Kolo.Tapeta(); UstawTlo(); if (polowa >= 0) TloPolow(); listwa?.Maluj(); listwa?.Opraw(); }
            if (rysuj && naPolu != (U.KulaTu, U.TloTu == TloKosmosu.Czas)) Rysuj(null, false);
        }
        internal Brush TapetaPulpitu(int p) { var (nr, plik) = U.TloPulpitu(p); return TloKosmosu.Pedzel(nr, plik) ?? Kolo.BarwyVelivo(); }
        internal string OpisTel { get { var a = U.TloPulpitu(ObaTeraz ? obaL : Pulpit.Teraz); var b = U.TloPulpitu(ObaTeraz ? obaP : Pulpit.Teraz); return a.nr + a.plik + "/" + b.nr + b.plik; } }
        internal Brush TapetaRamy(double W, double H) => TapetaRamy(W, H, przestrzen?.Ekran() ?? default);
        // tło tego kawałka ekranu (p); przy dwóch pulpitach obok siebie każda połowa ma swoje
        internal Brush TapetaRamy(double W, double H, Przestrzen.Prostokat p)
        {
            if (!ObaTeraz || W < 1 || H < 1 || U.TloPulpitu(obaL).Equals(U.TloPulpitu(obaP))) return Kolo.Tapeta(); double x = W * Math.Max(0, Math.Min(1, (przestrzen.Granica - p.L) / (double)Math.Max(1, p.W))); if (x < 20 || x > W - 20) return TapetaPulpitu(x < 20 ? obaP : obaL); var calosc = new RectangleGeometry(new Rect(0, 0, W, H)); var g = new DrawingGroup();
            void P(int pulpit, double od, double szer) { var d = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(od, 0, szer, H)) }; d.Children.Add(new GeometryDrawing(TapetaPulpitu(pulpit), null, calosc)); g.Children.Add(d); } P(obaL, 0, x); P(obaP, x, W - x);
            var b = new DrawingBrush(g) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, W, H) }; b.Freeze(); return b;
        }
        // film bez zapisanej klatki (nowy zapis klatek, ustawienia z innego dnia): Orbit robi ją sam, raz na uruchomienie
        string klatkaRobiona = "";
        void OdtworzKlatke(string p)
        {
            if (WlasnePliki.TenSam(klatkaRobiona, p) || File.Exists(FilmTla.Klatka(p)) || !File.Exists(p)) return; klatkaRobiona = p;
            FilmTla.Sprawdz(p, ok => { if (!ok || zamyka) return; TloKosmosu.ZapomnijWlasne(); if (FilmWTle && WlasnePliki.TenSam(p, U.TloPlikTu)) Odnow(); });
        }
    }
}
