using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    enum Meldunki { Gotowe, Kosz, Blad, Nowe }

    // 📣 meldunek pokładowy (właściciel 2026-12-27: „brakuje komunikatów, transfer wykonany… wyskakujące animowane powiadomienie w stylu kokpitu”). Wysuwa się z kadłuba u góry: przyrząd zamyka pierścień i rysuje znak, po krawędzi przebiega światło, a świecąca linia skraca się, aż meldunek odjedzie.
    // Zwykłe krótkie wiadomości zostają w dymku; tu trafia to, co się zakończyło albo nie wyszło. Nieudane czeka, aż ktoś je zamknie
    sealed class Meldunek : Grid
    {
        internal const double Szer = 600, Wys = 104; internal readonly string Tytul, Opis; readonly TranslateTransform t = new TranslateTransform(); readonly DispatcherTimer z = new DispatcherTimer(); readonly Action koniec; bool odjezdza; readonly double sekund; internal readonly Button Guzik;
        internal readonly string Klucz; internal readonly Meldunki Rodzaj;
        internal Meldunek(Meldunki r, string tytul, string opis, string guzik, Action a, Action koniec, ImageSource obraz = null, string klucz = null)
        {
            Tytul = tytul; Opis = opis; Klucz = klucz; Rodzaj = r; t.Y = -Wys - 40; this.koniec = koniec; Width = Szer; Height = Wys; RenderTransform = t; bool j = Kolo.Jasny; uint barwa = r == Meldunki.Blad ? 0xFFFF6B81 : r == Meldunki.Kosz ? 0xFFB5A6FF : r == Meldunki.Nowe ? 0xFFFFD36B : 0xFF5FE3C0; bool trwa = klucz == Okno.KluczArch || klucz == Okno.KluczZest; var b = PanelWindows.Barwa(barwa); sekund = trwa ? 0 : r == Meldunki.Blad ? 0 : klucz == Okno.KluczUst ? guzik != null ? 12 : 5 : klucz == Okno.KluczObok ? 25 : 8;
            Color K(byte al, uint c) => Color.FromArgb(al, (byte)(c >> 16), (byte)(c >> 8), (byte)c); var kb = K(255, barwa); var tlo = new LinearGradientBrush(K(250, j ? 0xFFFFFFu : 0x0E1028u), K(250, j ? 0xE6DEFBu : 0x26285Cu), 90); tlo.Freeze();
            // kadłub: górna krawędź prosta, dolna łagodnie wygięta, ze światłem jak burty kokpitu
            const double W = Szer, H = Wys, s = 54, d = H - 5; StreamGeometry Ksz(bool pelny) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(2, 2), pelny, pelny); c.BezierTo(new Point(6, d * 0.62), new Point(s * 0.55, d), new Point(s * 1.7, d), true, true); c.LineTo(new Point(W - s * 1.7, d), true, false); c.BezierTo(new Point(W - s * 0.55, d), new Point(W - 6, d * 0.62), new Point(W - 2, 2), true, true); } g.Freeze(); return g; }
            System.Windows.Shapes.Path P(Geometry g, Brush f, Brush o, double gr, double kr = 1) => new System.Windows.Shapes.Path { Data = g, Fill = f, Stroke = o, StrokeThickness = gr, Opacity = kr, IsHitTestVisible = f != null }; var kraw = new LinearGradientBrush(new GradientStopCollection { new GradientStop(K(255, 0x7C5CFF), 0), new GradientStop(kb, 0.5), new GradientStop(K(255, 0x7C5CFF), 1) }, new Point(0, 0), new Point(1, 0)); kraw.Freeze();
            var pel = P(Ksz(true), tlo, null, 0); pel.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.55 }; Children.Add(pel); Children.Add(P(Ksz(false), null, kraw, 10, 0.2)); Children.Add(P(Ksz(false), null, kraw, 2.6));
            { var bl = new RadialGradientBrush(K(230, 0xFFFFFF), Color.FromArgb(0, kb.R, kb.G, kb.B)); bl.GradientStops.Insert(1, new GradientStop(Color.FromArgb(150, kb.R, kb.G, kb.B), 0.35)); bl.Freeze(); var m = new MatrixTransform(); var sw = new System.Windows.Shapes.Ellipse { Width = 34, Height = 34, Fill = bl, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-17, -17, 0, 0), RenderTransform = m }; Children.Add(sw); var pg = PathGeometry.CreateFromGeometry(Ksz(false)); pg.Freeze(); var an = new MatrixAnimationUsingPath { PathGeometry = pg, Duration = TimeSpan.FromSeconds(1.5), BeginTime = TimeSpan.FromSeconds(0.45), FillBehavior = FillBehavior.Stop }; an.Completed += (q, e) => sw.Visibility = Visibility.Collapsed; m.BeginAnimation(MatrixTransform.MatrixProperty, an); }

            // przyrząd: kula, pierścień i znak
            var zn = new Canvas { Width = 66, Height = 66, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(40, 14, 0, 0) }; System.Windows.Shapes.Shape Kr(double sr, Brush f, Brush o, double g) { var e = new System.Windows.Shapes.Ellipse { Width = sr, Height = sr, Fill = f, Stroke = o, StrokeThickness = g }; Canvas.SetLeft(e, 33 - sr / 2); Canvas.SetTop(e, 33 - sr / 2); zn.Children.Add(e); return e; }
            Kr(66, Kolo.Kula(), Kolo.Linia, 1); Kr(56, null, Kolo.Tor, 3.5); var pi = (System.Windows.Shapes.Ellipse)Kr(56, null, b, 3.5); double ob = Math.PI * 52.5 / 3.5; pi.StrokeDashArray = new DoubleCollection { ob, ob }; pi.RenderTransformOrigin = new Point(0.5, 0.5); pi.RenderTransform = new RotateTransform(-90);
            if (obraz != null) { var ik = new Image { Source = obraz, Width = 34, Height = 34 }; Canvas.SetLeft(ik, 16); Canvas.SetTop(ik, 16); zn.Children.Add(ik); }
            else if (r == Meldunki.Kosz) { var ik = new Image { Source = ObrazDziury.Ikona(true), Width = 44, Height = 44 }; Canvas.SetLeft(ik, 11); Canvas.SetTop(ik, 11); zn.Children.Add(ik); }
            else { var pt = new System.Windows.Shapes.Path { Data = Geometry.Parse(r == Meldunki.Blad ? "M25,25 L41,41 M41,25 L25,41" : r == Meldunki.Nowe ? "M33,23 V43 M23,33 H43" : "M22,34 L30,42 L45,25"), Stroke = b, StrokeThickness = 4.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; zn.Children.Add(pt); pt.StrokeDashArray = new DoubleCollection { 9, 9 }; pt.StrokeDashOffset = 9; pt.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromSeconds(0.95), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }
            pierscien = pi; obwod = ob; if (trwa) pi.StrokeDashOffset = ob; else pi.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(ob, 0, TimeSpan.FromMilliseconds(750)) { BeginTime = TimeSpan.FromSeconds(0.25), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } }); Children.Add(zn);

            var pr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 29, 40, 0) }; if (guzik != null) { Guzik = Okno.Przycisk(guzik, 15, () => { Zamknij(); a?.Invoke(); }, true); Guzik.Height = 34; Guzik.Padding = new Thickness(18, 0, 18, 1); pr.Children.Add(Guzik); } var x = new Kolo(34, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; x.Sama(PanelWindows.Obraz("M7,7 L17,17 M17,7 L7,17", 0xFFB5A6FF), Tr("Zamknij"), 18); x.ToolTip = Listwa.Dymek(Tr("Zamknij")); x.Click += (q, e) => Zamknij(); pr.Children.Add(x); Children.Add(pr);
            var ti = Kolo.T(tytul, 20); ti.TextAlignment = TextAlignment.Left; ti.TextWrapping = TextWrapping.NoWrap; ti.HorizontalAlignment = HorizontalAlignment.Left; pr.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double wolne = Szer - 122 - pr.DesiredSize.Width - 14; var op = Kolo.T(opis, 14.5, FontWeights.Normal, Kolo.Szary); op.TextAlignment = TextAlignment.Left; op.TextWrapping = TextWrapping.NoWrap; op.HorizontalAlignment = HorizontalAlignment.Left; podpis = op; var sp = new StackPanel { Width = wolne, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(122, opis == "" ? 32 : 20, 0, 0) }; sp.Children.Add(new Przewijany(ti, wolne) { HorizontalAlignment = HorizontalAlignment.Left }); if (opis != "") sp.Children.Add(new Przewijany(op, wolne) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 0) }); Children.Add(sp);
            // ile jeszcze będzie widać; pod myszą czeka
            if (sekund > 0 || trwa) { var li = new System.Windows.Shapes.Rectangle { Height = 3, Width = Szer - 2 * s * 1.9, RadiusX = 1.5, RadiusY = 1.5, Fill = b, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 11), Opacity = 0.75, IsHitTestVisible = false }; var sk = new ScaleTransform(1, 1); li.RenderTransformOrigin = new Point(trwa ? 0 : 0.5, 0.5); if (trwa) sk.ScaleX = 0; li.RenderTransform = sk; pasek = sk; Children.Add(li); }
            z.Tick += (q, e) => { if (IsMouseOver) return; Zamknij(); }; Loaded += (q, e) => Dispatcher.BeginInvoke(new Action(Wjedz), DispatcherPriority.Loaded);   // dopiero gdy reszta ekranu jest narysowana, inaczej wjazd przepadłby w jednej długiej klatce
            Unloaded += (q, e) => z.Stop(); System.Windows.Automation.AutomationProperties.SetName(this, tytul + ". " + opis);
        }
        readonly ScaleTransform pasek; readonly System.Windows.Shapes.Ellipse pierscien; readonly double obwod; readonly TextBlock podpis;
        // praca w toku: pierścień i linia pokazują, ile już zrobione
        internal void Postep(double p, string opis) { pasek.ScaleX = p; pierscien.StrokeDashOffset = obwod * (1 - p); podpis.Text = opis; }
        void Wjedz()
        {
            if (sekund > 0) { z.Interval = TimeSpan.FromSeconds(sekund); z.Start(); pasek?.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(sekund))); }
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-Wys - 40, 0, TimeSpan.FromMilliseconds(560)) { EasingFunction = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut } }); BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        }
        internal void Zamknij()
        {
            if (odjezdza) return; odjezdza = true; z.Stop(); IsHitTestVisible = false; var a = new DoubleAnimation(-Wys - 40, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; a.Completed += (q, e) => koniec(); t.BeginAnimation(TranslateTransform.YProperty, a); BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)));
        }
    }

    sealed partial class Okno
    {
        readonly Queue<(Meldunki r, string t, string o, string g, Action a, ImageSource i, string k, bool w)> meldunki = new Queue<(Meldunki, string, string, string, Action, ImageSource, string, bool)>(); Meldunek meldunek; DispatcherTimer meldunekZ;
        // skupienie: obcy program zajmuje cały ekran, więc nic się nie wysuwa i nic nie dzwoni, a meldunki czekają. Wazne (o zdrowiu) przechodzi zawsze
        internal static Func<bool> NaPelnym = Przestrzen.CudzyPelnyEkran; bool Skupiony => U.Skupienie && NaPelnym(); bool Cisza => U.NiePrzeszkadzaj || Skupiony;
        // po kolei, jeden naraz; gdy ani Orbita, ani jego listwy nie widać (gra, zwinięty), czeka
        internal void Melduj(Meldunki r, string tytul, string opis, string guzik = null, Action a = null, ImageSource obraz = null, string klucz = null, bool wazne = false)
        {
            if (klucz != KluczUst) PamietajPotem(); while (meldunki.Count >= 4) meldunki.Dequeue(); meldunki.Enqueue((r, tytul, opis, guzik, a, obraz, klucz, wazne)); dymekZ.Stop(); dymek.Visibility = Visibility.Collapsed; if (klucz == null && meldunek?.Klucz != null || klucz == KluczUst && meldunek?.Rodzaj == Meldunki.Gotowe && meldunek.Guzik == null) meldunek.Zamknij(); PokazMeldunek();   // czekające ostrzeżenie ustępuje temu, co użytkownik właśnie zrobił; zostaje pod dzwonkiem
        }
        void PokazMeldunek()
        {
            if (meldunek != null || meldunki.Count == 0 || zamyka) return; bool skup = Skupiony, w1 = meldunki.Any(q => q.w); if (w1) while (!meldunki.Peek().w) meldunki.Enqueue(meldunki.Dequeue()); bool tu = !skup && WidacKosmos, tam = !tu && !skup && listwa?.IsVisible == true && !NaPelnym();
            bool nad = !tu && !tam && (w1 || U.NadWszystkim && !skup); if (!tu && !tam && !nad) { if (meldunekZ == null) { meldunekZ = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; meldunekZ.Tick += Dziennik.Pewnie(PokazMeldunek); } meldunekZ.Start(); return; }
            meldunekZ?.Stop(); var x = meldunki.Dequeue(); var g = (Grid)Content; Action a = x.a == null ? (Action)null : () => { if (!WidacKosmos) DoKregow(); x.a(); }; if (x.r == Meldunki.Blad) Dzwiek.Graj("menu"); else Dzwiek.Graj("wiecej", 4);
            Meldunek m = null; m = meldunek = new Meldunek(x.r, x.t, x.o, x.g, a, () => { if (tu) g.Children.Remove(m); else if (nad) { nadWsz.IsOpen = false; nadWsz.Child = null; } else listwa?.BezMeldunku(); meldunek = null; PokazMeldunek(); }, x.i, x.k); PostepArchiwum(); PostepZestawu();
            if (tu) { m.HorizontalAlignment = HorizontalAlignment.Center; m.VerticalAlignment = VerticalAlignment.Top; m.Margin = new Thickness(0, 56, 0, 0); Grid.SetRowSpan(m, 3); g.Children.Add(m); } else if (nad) nadWsz = NadWszystko(m); else listwa.Pokaz(m);
            if (x.k != null) UstapNastepnym(m);
        }
        // u góry ekranu, nad wszystkim, także nad filmem na pełnym ekranie; nie zabiera klawiatury (właściciel 2026-12-28: „oglądam film i nie wiem, czy coś przyszło”)
        System.Windows.Controls.Primitives.Popup nadWsz;
        internal static System.Windows.Controls.Primitives.Popup NadWszystko(Meldunek m) { var g = new Grid { Width = Meldunek.Szer + 40, Height = Meldunek.Wys + 30, ClipToBounds = true }; m.VerticalAlignment = VerticalAlignment.Top; m.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(m); return new System.Windows.Controls.Primitives.Popup { AllowsTransparency = true, StaysOpen = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute, HorizontalOffset = (SystemParameters.PrimaryScreenWidth - g.Width) / 2, VerticalOffset = 0, Child = g, IsOpen = true }; }
        // ostrzeżenie bez końca nie zatrzymuje kolejki
        void UstapNastepnym(Meldunek m) => Potem(6000, () => { if (meldunek != m) return; if (meldunki.Count > 0) m.Zamknij(); else UstapNastepnym(m); });
        // po „Obok siebie”: co teraz zrobić (właściciel 2026-12-28: „powinna być informacja, co teraz”). Znika, gdy oba okna staną razem, a niewybranie niczego niczego nie zmienia
        internal const string KluczObok = "obok";
        internal void CoTerazObok(bool pion, string opis, Action rezygnuj) { BezMeldunku(KluczObok); Melduj(Meldunki.Nowe, Tr("Wskaż drugą aplikację"), opis ?? Tr(pion ? "Stanie pod spodem. Kliknij ją w Sterach albo uruchom" : "Staną obok siebie. Kliknij ją w Sterach albo uruchom"), Tr("Rezygnuję"), () => { rezygnuj(); BezMeldunku(KluczObok); OdswiezStery(); }, Kolo.Rysunek(pion ? "obok-pion" : "obok-poziom"), KluczObok); }
        // kłopot minął, zanim ktoś zamknął meldunek albo zanim w ogóle się pokazał
        void BezMeldunku(string klucz) { var l = meldunki.Where(x => x.k != klucz).ToList(); meldunki.Clear(); foreach (var x in l) meldunki.Enqueue(x); if (meldunek?.Klucz == klucz) meldunek.Zamknij(); }
        // wielkość i czas słowami: „8,2 GB · 1 min 12 s”
        static string IleICzas(Kopiowanie k) { var c = k.Czas.Elapsed; return KoszWindows.Rozmiar(k.Zrobione) + " · " + (c.TotalSeconds < 60 ? Math.Max(1, (int)Math.Round(c.TotalSeconds)) + " s" : (int)c.TotalMinutes + " min " + c.Seconds + " s"); }
        void PokazWZarzadcy(string folder, string rzecz) { if (w.T == Typ.Zarzadca) { var s = new[] { zP, zL }.FirstOrDefault(q => string.Equals(q.Folder, folder, StringComparison.OrdinalIgnoreCase)); if (s != null) { s.Zazn.Clear(); s.Zazn.Add(wraca1 = Kopiowanie.Czysta(rzecz)); s.Kursor = -1; Tu(s); Zaznaczono(s); Czytaj(s); return; } } OtworzZarzadce(folder, rzecz); }
    }
}
