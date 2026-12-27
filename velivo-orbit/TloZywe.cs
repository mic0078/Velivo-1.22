using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌌 tło w ruchu (właściciel 2026-12-24): obraz bardzo powoli się obraca albo płynie, w „losowo” co kilka minut na zmianę; przejścia bez skoku. Przesuwa się gotowy obraz na karcie graficznej.
    // Pod programem i w grze stoi razem z resztą Kosmosu; listwa pod programem ma obraz nieruchomy
    sealed partial class Okno
    {
        internal const int TloObraca = 1, TloPlynie = 2, TloLosowo = 3; internal static readonly string[] RuchyTla = { "Bez ruchu", "Powoli się obraca", "Powoli płynie", "Losowo" };
        readonly Canvas tloWarstwa = new Canvas { ClipToBounds = true, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; readonly Image tloObraz = new Image { Stretch = Stretch.Fill }; readonly Border tloMgla = new Border(); readonly MatrixTransform tloT = new MatrixTransform();
        double tloKat, tloObrot, tloPlyn, tloCzas, tloDoZmiany; int tloTeraz; readonly Random tloLos = new Random();

        System.Windows.Shapes.Rectangle mglawica; FilmTla film;   // żywa mgławica i własny film; najwyżej jedno z nich
        bool FilmWTle => U.Tlo == TloKosmosu.Wlasne && FilmTla.ToFilm(U.TloPlik);
        bool TloRusza => tloObraz.Source != null || mglawica != null;
        // co można wybrać, zależy od tła: zwykły obraz się obraca albo płynie, mgławica ma tempo, a film gra albo stoi
        static readonly string[] RuchyMglawicy = { "Bez ruchu", "Bardzo powoli", "Powoli", "Szybciej" }, RuchyFilmu = { "Bez ruchu", "Film gra" }; static readonly double[] _tempoMglawicy = { 0.22, 0.45, 1 };
        string[] RuchTegoTla => U.Tlo == ZywaMglawica.Numer ? RuchyMglawicy : FilmWTle ? RuchyFilmu : RuchyTla;
        int RuchTlaNr => U.RuchTla == 0 ? 0 : U.Tlo == ZywaMglawica.Numer ? U.TempoTla + 1 : FilmWTle ? 1 : U.RuchTla;
        void WybierzRuchTla()
        {
            var rys = U.Tlo == ZywaMglawica.Numer ? new[] { "r-0", "r-2", "r-3", "r-4" } : FilmWTle ? new[] { "r-0", "kino" } : new[] { "r-0", "r-3", "r-2", "o-zamien" };
            Wybierz(Tr("Jak ma się ruszać tło?"), RuchTlaNr, RuchTegoTla.Select((n, i) => (Tr(n), (Action)(() =>
            {
                if (i == 0) U.RuchTla = 0; else if (RuchTegoTla == RuchyTla) U.RuchTla = i; else { if (U.RuchTla == 0) U.RuchTla = TloLosowo; if (U.Tlo == ZywaMglawica.Numer) U.TempoTla = i - 1; }
                Zapisz(); UstawTlo(); Rysuj(null, false); if (i > 0 && !Anim) Powiedz(Tr("Najpierw włącz animacje"));
            }))).ToList(), rys);
        }
        void TloDoOkna(Grid g)
        {
            tloObraz.RenderTransform = tloT; RenderOptions.SetBitmapScalingMode(tloObraz, BitmapScalingMode.Linear); tloWarstwa.Children.Add(tloObraz); tloWarstwa.Children.Add(tloMgla); Panel.SetZIndex(tloMgla, 2); Grid.SetRowSpan(tloWarstwa, 3); g.Children.Insert(0, tloWarstwa); Grid.SetRowSpan(dal, 3); g.Children.Insert(1, dal);
            tloWarstwa.SizeChanged += (s, e) => { tloMgla.Width = e.NewSize.Width; tloMgla.Height = e.NewSize.Height; UlozTlo(); film?.Uloz(); };
        }
        // po zmianie tła, wyglądu albo ustawienia
        void UstawTlo()
        {
            if (mglawica != null) { tloWarstwa.Children.Remove(mglawica); mglawica = null; } film?.Zamknij(); film = null; bool rusza = Anim && U.RuchTla > 0;
            if (rusza && U.Tlo == ZywaMglawica.Numer && ZywaMglawica.Umie)
            {
                tloObraz.Source = null; tloMgla.Background = null; mglawica = new System.Windows.Shapes.Rectangle { Fill = Brushes.Black, Effect = new ZywaMglawica(U.Jasny), IsHitTestVisible = false }; tloWarstwa.Children.Insert(0, mglawica); tloWarstwa.Visibility = Visibility.Visible;
                Background = Brushes.Black; dolny.Background = Kolo.B(U.Jasny ? 0x66FFFFFFu : 0x590B0C1Fu); UlozTlo(); return;
            }
            var o = Anim && U.RuchTla > 0 && U.Tlo > 0 ? TloKosmosu.Zrodlo() : null; tloObraz.Source = o; tloWarstwa.Visibility = o == null ? Visibility.Collapsed : Visibility.Visible; if (o != null) Background = Brushes.Black; else { Z(this, BackgroundProperty, "Tapeta"); Z(dolny, Border.BackgroundProperty, "Tapeta"); return; }
            tloObraz.Width = o.PixelWidth; tloObraz.Height = o.PixelHeight; tloMgla.Background = TloKosmosu.Mgla(); dolny.Background = Kolo.B(U.Jasny ? 0x66FFFFFFu : 0x590B0C1Fu); tloDoZmiany = 0; LosujRuchTla(); UlozTlo();
            if (FilmWTle) film = new FilmTla(tloWarstwa, U.TloPlik, () => { film?.Zamknij(); film = null; Powiedz(Tr("Tego filmu nie da się odtworzyć, więc tło stoi")); });
        }
        void LosujRuchTla() { tloTeraz = U.RuchTla == TloLosowo ? tloLos.Next(1, 4) : U.RuchTla; tloDoZmiany = 150 + 210 * tloLos.NextDouble(); }   // 3 = oba ruchy naraz
        void RuszTlo(double dt)
        {
            if (!TloRusza || TloStoi) return; if (film != null) { film.Krok(); return; } if (mglawica != null) { tloCzas += dt * _tempoMglawicy[U.TempoTla]; UlozTlo(); return; } tloCzas += dt; if (U.RuchTla == TloLosowo && (tloDoZmiany -= dt) <= 0) LosujRuchTla();
            double k = Math.Min(1, dt / 9); tloObrot += (((tloTeraz & 1) != 0 ? 1 : 0) - tloObrot) * k; tloPlyn += (((tloTeraz & 2) != 0 ? 1 : 0) - tloPlyn) * k; tloKat = (tloKat + dt * tloObrot / 900) % 1;
            UlozTlo();
        }
        void UlozTlo()
        {
            double W = tloWarstwa.ActualWidth, H = tloWarstwa.ActualHeight; if (!TloRusza || W < 1 || H < 1) return; if (mglawica != null) { mglawica.Width = W; mglawica.Height = H; ((ZywaMglawica)mglawica.Effect).Ustaw(W, H, tloCzas); return; } tloT.Matrix = FilmWTle ? MacierzTla(W, H, tloObraz.Width, tloObraz.Height, 0, 0, 0) : MacierzTla(W, H, tloObraz.Width, tloObraz.Height, tloKat * 2 * Math.PI, tloPlyn, tloCzas);
        }
        // obraz zawsze zakrywa całe okno: skala rośnie dokładnie tyle, ile wymaga kąt, a płynięcie nie wychodzi poza zapas
        internal static Matrix MacierzTla(double W, double H, double iw, double ih, double a, double plyn, double t)
        {
            double co = Math.Abs(Math.Cos(a)), si = Math.Abs(Math.Sin(a)), pw = W * co + H * si, ph = W * si + H * co, s = Math.Max(pw / iw, ph / ih) * (1 + 0.16 * plyn);
            double zx = Math.Min((iw * s - pw) / 2, W * 0.09), zy = Math.Min((ih * s - ph) / 2, W * 0.09), x = zx * 0.95 * plyn * Math.Sin(2 * Math.PI * t / 230), y = zy * 0.95 * plyn * Math.Sin(2 * Math.PI * t / 310 + 1);
            var m = Matrix.Identity; m.Translate(-iw / 2, -ih / 2); m.Scale(s, s); m.Translate(x, y); m.Rotate(a * 180 / Math.PI); m.Translate(W / 2, H / 2); return m;
        }

        void UstawWybraneTlo(int i) { U.Tlo = TloKosmosu.Wybrane = i; Odnow(); }
        void WybierzTlo() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Jakie tło?"), Zdjecia = true, Filmy = true, Wybor = r =>
        {
            void Wez(bool ok)
            {
                if (!ok || !TloKosmosu.Wczytaj(r.Otworz)) { Powiedz(Tr(FilmTla.ToFilm(r.Otworz) ? "Windows nie umie odtworzyć tego filmu. Najpewniejszy jest MP4" : "Nie udało się otworzyć tego obrazu")); if (film == null && FilmWTle) UstawTlo(); return; }
                U.TloPlik = r.Otworz; if (FilmTla.ToFilm(r.Otworz) && U.RuchTla == 0) U.RuchTla = TloLosowo; while (droga.Count > 0 && w.Wybor != null) w = droga.Pop(); UstawWybraneTlo(TloKosmosu.Wlasne); Powiedz(Tr("Tło: ") + r.Nazwa);
            }
            if (!FilmTla.ToFilm(r.Otworz)) { Wez(true); return; } film?.Zamknij(); film = null; Powiedz(Tr("Sprawdzam film…")); FilmTla.Sprawdz(r.Otworz, Wez);
        } }, null);
    }
}
