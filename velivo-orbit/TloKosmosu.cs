using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // 🌌 tło do wyboru (właściciel 2026-12-23: „tapety Drogi Mlecznej i tym podobne”). Obrazy własne, wyliczone od zera (dokumentacja/tla-orbit.py).
    // W pamięci jest tylko wybrane, półtora raza szersze niż ekran, bo tło w ruchu jest powiększane (właściciel 2026-12-27: „podczas gdy mają animacje tracą na jakości”). Jasny wygląd ma własne, jasne wersje obrazów (właściciel 2026-12-24: „tła są praktycznie niewidoczne w trybie jasnym”); mgła leży już tylko na obrazie użytkownika
    static class TloKosmosu
    {
        internal const int Czas = 6, Wlasne = 7, Czarne = 19; internal static readonly string[] Nazwy = { "Barwy Velivo", "Droga Mleczna", "Mgławica", "Spokojne gwiazdy", "Galaktyka", "Zorza nad planetą", "Czasoprzestrzeń", "Moje widoki kosmosu", "Gromada gwiazd", "Mgławica Oriona", "Planeta z pierścieniami", "Zaćmienie", "Kometa", "Błękitna planeta", "Zaćmienie nad pierścieniami", "Złota eksplozja", "Obcy świat", "Prawdziwy kosmos", "Żywa mgławica", "Czarne" };
        internal static readonly int[] Kolej = { 0, 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, Czarne, Wlasne };   // numery są zapisane w ustawieniach, więc 7 zostaje własnym tłem; na ekranie jest ono ostatnie
        internal static int Wybrane, Pamieta = 1; static string plik = "";
        // gotowe obrazy: przy jednym pulpicie jeden, przy kilku dwa ostatnie, więc przejście między dwoma pulpitami niczego nie wczytuje. Obraz null = pliku nie da się otworzyć (odłączony dysk): barwy Velivo
        sealed class Wpis { internal int Nr; internal string Plik; internal bool Jasny; internal BitmapSource Obraz; internal Brush Pedzel; } static readonly List<Wpis> pamiec = new List<Wpis>();
        static bool Ten(Wpis w, int i, string p) => w.Nr == i && (i == Wlasne ? WlasnePliki.TenSam(w.Plik, p) : w.Jasny == Kolo.Jasny);
        static Wpis Dodaj(int i, string p, BitmapSource o) { pamiec.RemoveAll(w => Ten(w, i, p) || w.Nr != Wlasne && w.Jasny != Kolo.Jasny); var n = new Wpis { Nr = i, Plik = p, Jasny = Kolo.Jasny, Obraz = o }; pamiec.Insert(0, n); if (pamiec.Count > Pamieta) pamiec.RemoveRange(Pamieta, pamiec.Count - Pamieta); return n; }
        static Wpis Wez(int i, string p)
        {
            if (i == 0 || i == Wlasne && string.IsNullOrEmpty(p)) return null; int k = pamiec.FindIndex(w => Ten(w, i, p)); if (k >= 0) { var w = pamiec[k]; if (k > 0) { pamiec.RemoveAt(k); pamiec.Insert(0, w); } return w; }
            return Dodaj(i, p, i == Wlasne ? ZPliku(p) : Obraz(i, (int)Math.Min(2880, SystemParameters.PrimaryScreenWidth * 1.5), Kolo.Jasny));
        }
        // to tło jest inne niż to, które teraz widać
        internal static bool Inne(int i, string p) => i != Wybrane || i == Wlasne && !WlasnePliki.TenSam(p, plik);
        // czarne to po prostu kolor, bez gwiazd i ruchu (właściciel 2026-12-28); w jasnym wyglądzie gładkie jasne, bo ciemnych napisów nie byłoby widać
        static BitmapSource Kolor(uint k) { var p = new uint[64 * 36]; for (int i = 0; i < p.Length; i++) p[i] = k; var b = BitmapSource.Create(64, 36, 96, 96, PixelFormats.Bgr32, null, p, 256); b.Freeze(); return b; }
        static BitmapSource Obraz(int i, int szer, bool jasny) { if (i == Czarne) return Kolor(jasny ? 0xFFEFEDF8 : 0xFF000000); var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/VelivoOrbit;component/tla/" + i + (jasny ? "j.jpg" : ".jpg")); b.DecodePixelWidth = szer; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        // obraz użytkownika albo klatka jego filmu; null = nie da się go otworzyć
        static BitmapSource ZPliku(string p)
        {
            try { if (FilmTla.ToFilm(p)) { if (!System.IO.File.Exists(p)) return null; p = FilmTla.Klatka(p); } var o = (BitmapSource)Okno.Zdjecie(p, (int)Math.Min(3840, SystemParameters.PrimaryScreenWidth * 1.5)); return o.PixelWidth < 16 || o.PixelHeight < 16 ? null : o; }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException || ex is System.Runtime.InteropServices.COMException || ex is OverflowException) { Dziennik.Blad(ex, "własne tło"); return null; }
        }
        // false = nie da się go otworzyć i zostaje to, co było
        internal static bool Wczytaj(string p) { var o = ZPliku(p); if (o == null) return false; Dodaj(Wlasne, p, o); plik = p; _male[Wlasne] = null; return true; }
        internal static void ZapomnijWlasne() { pamiec.RemoveAll(w => w.Nr == Wlasne); _male[Wlasne] = null; }
        // przy starcie i przejściu na inny pulpit: brak pliku (odłączony dysk) = barwy Velivo; ustawienie zostaje i obraz wraca przy następnym uruchomieniu
        internal static void Start(int i, string p) { Wybrane = i; plik = p ?? ""; _male[Wlasne] = null; }
        // null = barwy Velivo
        internal static BitmapSource Zrodlo() => Wez(Wybrane, plik)?.Obraz;
        // nasze obrazy mają obie wersje; obraz użytkownika jest lekko rozjaśniony albo przyciemniony, żeby napisy były czytelne
        internal static Brush Mgla() => Mgla(Wybrane);
        static Brush Mgla(int i)
        {
            if (i != Wlasne) return null; if (!Kolo.Jasny) return Kolo.B(0x730B0C1F); var b = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x80, 0xDD, 0xEA, 0xFB), 0), new GradientStop(Color.FromArgb(0x80, 0xEC, 0xE2, 0xFA), 0.6), new GradientStop(Color.FromArgb(0x80, 0xDC, 0xF3, 0xE8), 1) }, new Point(0, 0), new Point(1, 1)); b.Freeze(); return b;
        }
        // nieruchome; wyrównane do dołu: pasek pod programem pokazuje ten sam fragment co dół Orbita
        internal static Brush Pedzel() => Pedzel(Wybrane, plik);
        internal static Brush Pedzel(int i, string zPliku)
        {
            var w = Wez(i, zPliku); var o = w?.Obraz; if (o == null) return null; if (w.Pedzel != null && w.Jasny == Kolo.Jasny) return w.Pedzel; var mg = Mgla(i); TileBrush p;
            if (mg == null) p = new ImageBrush(o); else { var r = new Rect(0, 0, o.PixelWidth, o.PixelHeight); var g = new DrawingGroup(); g.Children.Add(new ImageDrawing(o, r)); g.Children.Add(new GeometryDrawing(mg, null, new RectangleGeometry(r))); p = new DrawingBrush(g); }
            p.Stretch = Stretch.UniformToFill; p.AlignmentY = AlignmentY.Bottom; p.Freeze(); w.Jasny = Kolo.Jasny; return w.Pedzel = p;
        }
        // do podglądu przy wyborze, z dowolnego wątku; null = nie ma jeszcze własnego obrazu
        internal static ImageSource Podglad(int i, int szer, bool jasny, string plik) => i != Wlasne ? Obraz(i, szer, jasny && i != Czarne) : string.IsNullOrEmpty(plik) || !System.IO.File.Exists(plik) ? null : Okno.Zdjecie(FilmTla.ToFilm(plik) ? FilmTla.Klatka(plik) : plik, szer);
        static readonly ImageSource[] _male = new ImageSource[Nazwy.Length]; static bool maleJasne;
        internal static ImageSource Miniatura(int i)
        {
            if (maleJasne != Kolo.Jasny) { Array.Clear(_male, 0, _male.Length); maleJasne = Kolo.Jasny; } if (_male[i] != null) return _male[i]; Brush p; var moj = i == Wlasne ? pamiec.Find(w => Ten(w, i, plik))?.Obraz : null; if (i == 0 || i == Wlasne && moj == null) { if (i == Wlasne) return Kolo.Rysunek("folder:0:foto"); p = Kolo.BarwyVelivo(); } else if (i == Wlasne) p = new ImageBrush(moj) { Stretch = Stretch.UniformToFill }; else { p = new ImageBrush(Obraz(i, 420, Kolo.Jasny && i != Czarne)) { Stretch = Stretch.UniformToFill }; p.Freeze(); }
            var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 200, 200)))); var pen = new Pen(Kolo.B(0xFFB5A6FF), 6); pen.Freeze(); g.Children.Add(new GeometryDrawing(p, pen, new EllipseGeometry(new Point(100, 100), 88, 88))); var d = new DrawingImage(g); d.Freeze(); return _male[i] = d;
        }
    }
}
