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
        double tloKat, tloObrot, tloPlyn, tloCzas, tloDoZmiany, tloZaleglo; int tloTeraz; readonly Random tloLos = new Random();

        bool TloRusza => tloObraz.Source != null;
        void TloDoOkna(Grid g)
        {
            tloObraz.RenderTransform = tloT; RenderOptions.SetBitmapScalingMode(tloObraz, BitmapScalingMode.Linear); tloWarstwa.Children.Add(tloObraz); tloWarstwa.Children.Add(tloMgla); Grid.SetRowSpan(tloWarstwa, 3); g.Children.Insert(0, tloWarstwa); Grid.SetRowSpan(dal, 3); g.Children.Insert(1, dal);
            tloWarstwa.SizeChanged += (s, e) => { tloMgla.Width = e.NewSize.Width; tloMgla.Height = e.NewSize.Height; UlozTlo(); };
        }
        // po zmianie tła, wyglądu albo ustawienia
        void UstawTlo()
        {
            var o = Anim && U.RuchTla > 0 && U.Tlo > 0 ? TloKosmosu.Zrodlo() : null; tloObraz.Source = o; tloWarstwa.Visibility = o == null ? Visibility.Collapsed : Visibility.Visible; if (o == null) { Z(dolny, Border.BackgroundProperty, "Tapeta"); return; }
            tloObraz.Width = o.PixelWidth; tloObraz.Height = o.PixelHeight; tloMgla.Background = TloKosmosu.Mgla(); dolny.Background = Kolo.B(U.Jasny ? 0x66FFFFFFu : 0x590B0C1Fu); tloDoZmiany = 0; LosujRuchTla(); UlozTlo();
        }
        void LosujRuchTla() { tloTeraz = U.RuchTla == TloLosowo ? tloLos.Next(1, 4) : U.RuchTla; tloDoZmiany = 150 + 210 * tloLos.NextDouble(); }   // 3 = oba ruchy naraz
        void RuszTlo(double dt)
        {
            if (!TloRusza) return; tloCzas += dt; if (U.RuchTla == TloLosowo && (tloDoZmiany -= dt) <= 0) LosujRuchTla();
            double k = Math.Min(1, dt / 9); tloObrot += (((tloTeraz & 1) != 0 ? 1 : 0) - tloObrot) * k; tloPlyn += (((tloTeraz & 2) != 0 ? 1 : 0) - tloPlyn) * k; tloKat = (tloKat + dt * tloObrot / 900) % 1;
            if ((tloZaleglo += dt) < 0.06) return; tloZaleglo = 0; UlozTlo();   // tło idzie tak wolno, że co druga klatka wystarcza
        }
        void UlozTlo()
        {
            double W = tloWarstwa.ActualWidth, H = tloWarstwa.ActualHeight; if (!TloRusza || W < 1 || H < 1) return; tloT.Matrix = MacierzTla(W, H, tloObraz.Width, tloObraz.Height, tloKat * 2 * Math.PI, tloPlyn, tloCzas);
        }
        // obraz zawsze zakrywa całe okno: skala rośnie dokładnie tyle, ile wymaga kąt, a płynięcie nie wychodzi poza zapas
        internal static Matrix MacierzTla(double W, double H, double iw, double ih, double a, double plyn, double t)
        {
            double co = Math.Abs(Math.Cos(a)), si = Math.Abs(Math.Sin(a)), pw = W * co + H * si, ph = W * si + H * co, s = Math.Max(pw / iw, ph / ih) * (1 + 0.16 * plyn);
            double zx = Math.Min((iw * s - pw) / 2, W * 0.09), zy = Math.Min((ih * s - ph) / 2, W * 0.09), x = zx * 0.95 * plyn * Math.Sin(2 * Math.PI * t / 230), y = zy * 0.95 * plyn * Math.Sin(2 * Math.PI * t / 310 + 1);
            var m = Matrix.Identity; m.Translate(-iw / 2, -ih / 2); m.Scale(s, s); m.Translate(x, y); m.Rotate(a * 180 / Math.PI); m.Translate(W / 2, H / 2); return m;
        }

        void UstawWybraneTlo(int i) { U.Tlo = TloKosmosu.Wybrane = i; Odnow(); }
        void WybierzTlo() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Jakie tło?"), Zdjecia = true, Wybor = r =>
        {
            if (!TloKosmosu.Wczytaj(r.Otworz)) { Powiedz(Tr("Nie udało się otworzyć tego obrazu")); return; }
            U.TloPlik = r.Otworz; while (droga.Count > 0 && w.Wybor != null) w = droga.Pop(); UstawWybraneTlo(TloKosmosu.Wlasne); Powiedz(Tr("Tło: ") + r.Nazwa);
        } }, null);
    }
}
