using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚀 „Dokąd lecimy?”: kliknięcie w wolną przestrzeń (makieta właściciela 2026-12-28, wersja 1: „trochę nie klei się z resztą”). W środku czynności, dookoła na orbicie same miejsca, każde z tym światem, który ma w Kosmosie.
    // Kontroler i klawiatura chodzą po kulach jak po każdym menu, więc nazwa jest też w samej kuli
    sealed partial class Okno
    {
        void Przejdz(Point p)
        {
            var co = new List<(string t, Action a)>(); if (w.T != Typ.Srodek) co.Add((Tr("Początek"), DoSrodka)); if (w.T == Typ.Srodek) co.Add((Tr("Dodaj"), Dodaj)); else if (w.T == Typ.Miejsce && w.Id != "programy") { var tu = w.Id; co.Add((Tr("Dodaj tutaj"), () => DodajDo(tu))); }
            if (GdzieFolder() is string gf) { if (WSchowku()) co.Add((Tr("Wklej"), () => Wklej(gf))); co.Add((Tr("Nowy folder"), NowyFolder)); } co.Add((Tr("Nowy księżyc"), () => NoweKolko(null))); co.Add((Tr("Zarządca plików"), () => OtworzZarzadce(w.T == Typ.Folder ? w.Sciezka : null)));
            var m = U.Kregi(Wszystko).Where(x => w.T != Typ.Miejsce || x != w.Id).ToList(); var rys = Obrazki(co); Dzwiek.Graj("menu"); Nakladka();
            // te same nazwy z Kosmosu przebijały spod spodu i mieszały się z menu
            pole.BeginAnimation(OpacityProperty, new DoubleAnimation(0.22, TimeSpan.FromMilliseconds(160)));   // jaśnieje w ZamknijNakladke albo przy następnym menu
            double W = Ekran.ActualWidth, H = Ekran.ActualHeight, k = Math.Min(1.35, Math.Min(W / 1280, H / 1060)); var c = new Point(W / 2, H / 2 - 5 * k); double s = 500 * k, ry = 385 * k, rx = Math.Min(W / 2 - 84 * k, Math.Max(545 * k, 46 * k * m.Count));
            var pt = NaElipsie(c, rx, ry, m.Count, out double obwod); double d = Math.Min(122 * k, Math.Max(44, obwod / Math.Max(1, m.Count) - 34 * k));
            Ellipse Kolko(double a, double b, Brush f, Brush l) { var e = new Ellipse { Width = a, Height = b, Fill = f, Stroke = l, StrokeThickness = l == null ? 0 : 1.5, IsHitTestVisible = f != null }; Canvas.SetLeft(e, c.X - a / 2); Canvas.SetTop(e, c.Y - b / 2); nakladka.Children.Add(e); return e; }
            if (m.Count > 1) Kolko(2 * rx, 2 * ry, null, Kolo.Orbita1); Kolko(s * 1.14, s * 1.14, Kolo.KulaCien, null).IsHitTestVisible = false; ZywaKula(nakladka, c, s); Kolko(s, s, Kolo.B(Kolo.Jasny ? 0x8CF9F7FF : 0xA61D2050), Kolo.Linia);
            void Napis(string t, double pt1, bool gruby, Brush b, double y) { var n = Kolo.T(t, Math.Max(11.5, pt1 * k), gruby ? FontWeights.Bold : FontWeights.Normal, b); var g = new Grid { Width = s * 0.72, IsHitTestVisible = false }; g.Children.Add(new Przewijany(n, s * 0.72) { HorizontalAlignment = HorizontalAlignment.Center }); Canvas.SetLeft(g, c.X - s * 0.36); Canvas.SetTop(g, c.Y + y * k); nakladka.Children.Add(g); }
            Napis(Tr("Dokąd lecimy?"), 26, true, Kolo.Napis, -212); Napis(Tr("Kliknij planetę albo zrób coś tutaj"), 16, false, Kolo.Szary, -174);
            // czynności: do trzech w rzędzie, przy czterech po dwie
            int kol = co.Count == 4 ? 2 : 3; double dc = (kol == 2 ? 138 : 128) * k, krok = dc + (kol == 2 ? 18 : 10) * k; int rzedy = (co.Count + kol - 1) / kol;
            for (int i = 0; i < co.Count; i++)
            {
                int rz = i / kol, w0 = Math.Min(kol, co.Count - rz * kol); var x = co[i]; var q = new Kolo(dc, Kolo.TloMenu, Kolo.Linia); if (rys.Length == co.Count) q.Tresc(string.IsNullOrEmpty(rys[i]) ? null : Kolo.Rysunek(rys[i]), x.t, dc * 0.46, Math.Max(11.5, dc * 0.112), dc * 0.8); else q.Sam(x.t, Math.Max(11.5, dc * 0.13));
                q.Click += (o, e) => { ZamknijNakladke(); x.a(); }; q.Postaw(nakladka, new Point(c.X + (i % kol - (w0 - 1) / 2.0) * krok, c.Y + 12 * k + (rz - (rzedy - 1) / 2.0) * krok)); q.Wplyn(c, false, i * 12); if (i == 0) q.Focus();
            }
            var wr = Przycisk(Tr("Wróć"), Math.Max(12, 17 * k), ZamknijNakladke, true); wr.Padding = new Thickness(20 * k, 3 * k, 20 * k, 5 * k); wr.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(wr, c.X - wr.DesiredSize.Width / 2); Canvas.SetTop(wr, c.Y + 206 * k - wr.DesiredSize.Height / 2); nakladka.Children.Add(wr);
            for (int i = 0; i < m.Count; i++)
            {
                var id = m[i]; var j = WygladMiejsca(id); var q = new Kolo(d, Kolo.TloMiejsce, Kolo.Linia) { Miejsce = id }; q.Sama(ObrazMiejsca(id), U.Nazwa(id), d * 0.56); void Lec() { ZamknijNakladke(); OtworzMiejsce(id, q.Srodek); }
                q.Click += (o, e) => Lec(); q.Postaw(nakladka, pt[i]); q.Planeta(WygladPlanet.Pedzel(j, () => { }), j == WygladPlanet.Saturn.ToString(), null); q.Wplyn(c, false, 40 + i * 12);
                var n = Kolo.T(U.Nazwa(id), Math.Max(12, Math.Min(19 * k, d * 0.16)), FontWeights.Bold); double sz = Math.Max(d + 24 * k, 84 * k); var g = new Grid { Width = sz, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand }; g.Children.Add(new Przewijany(n, sz) { HorizontalAlignment = HorizontalAlignment.Center }); g.MouseLeftButtonUp += (o, e) => { e.Handled = true; Lec(); };
                Canvas.SetLeft(g, pt[i].X - sz / 2); Canvas.SetTop(g, pt[i].Y + d / 2 + 4 * k); g.Opacity = 0; nakladka.Children.Add(g); g.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { BeginTime = TimeSpan.FromMilliseconds(260 + i * 12) });   // podpis, gdy planeta już stoi
            }
        }
        // równe odstępy wzdłuż elipsy; pierwszy i ostatni stoją po obu stronach góry
        static List<Point> NaElipsie(Point c, double rx, double ry, int ile, out double obwod)
        {
            const int N = 720; var s = new double[N + 1]; Point P(double a) => new Point(c.X + rx * Math.Sin(a), c.Y - ry * Math.Cos(a)); for (int i = 1; i <= N; i++) s[i] = s[i - 1] + (P(2 * Math.PI * i / N) - P(2 * Math.PI * (i - 1) / N)).Length; obwod = s[N];
            var l = new List<Point>(); int j = 0; for (int i = 0; i < ile; i++) { double ma = obwod * (i + 0.5) / ile; while (s[j + 1] < ma) j++; l.Add(P(2 * Math.PI * (j + (ma - s[j]) / (s[j + 1] - s[j])) / N)); } return l;
        }
    }
}
