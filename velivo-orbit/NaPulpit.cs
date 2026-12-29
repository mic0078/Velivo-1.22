using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖥 który program jest na którym pulpicie i wysyłanie jednego programu na drugi albo pierwszy (makieta zatwierdzona przez właściciela 2026-12-29): dwie duże kule w „Otwartych programach”, numer przy każdym programie i „Wyślij na Pulpit 2” po najechaniu.
    // Przechodzi tylko ten program, reszta stoi, jak stała; gdy drugiego pulpitu nie ma, powstaje sam
    sealed partial class Okno
    {
        string NapisWyslania(int i) { var n = Pulpit.Nazwa(i); return n.StartsWith(Tr("Pulpit "), StringComparison.CurrentCulture) ? Tr("Wyślij na ") + n : Tr("Wyślij na pulpit: ") + n; }
        internal (string nazwa, string opis, Action a)[] Wysylki(IntPtr h) => Pulpit.Ile < 2 ? new[] { (Tr("Wyślij na drugi pulpit"), Tr("Powstanie Pulpit 2 z tym programem"), (Action)(() => WyslijNa(h, KolejnyPulpit()))) } : Enumerable.Range(0, Pulpit.Ile).Where(i => i != Pulpit.Gdzie(h)).Select(i => (NapisWyslania(i), Tr("Przejdzie tylko ten program"), (Action)(() => WyslijNa(h, i)))).ToArray();
        internal bool MoznaWyslac(IntPtr h) => PulpityNaWierzchu && EkranOkna(h) == null;
        internal void WyslijNa(IntPtr h, int i)
        {
            przestrzen?.WyjdzZPary(h); if (ObaTeraz || przestrzen != null && przestrzen.Biezacy == h) { OknoNaPulpit(h, i); listwa?.OdswiezPasek(); return; }
            Pulpit.Przenies(h, i); Dzwiek.Graj("odlozenie"); PoZmianiePulpitu(); listwa?.OdswiezPasek(); Zrobione(Win.Tytul(h), Tr(" jest teraz tutaj: ") + Pulpit.Nazwa(i));
        }
        // elipsa z tego samego szkła co przyciski (właściciel 2026-12-29: „powinny być w elipsie”): nazwa, gdzie jest, przejdź, wyślij
        internal FrameworkElement PanelWyslania(IntPtr h, Action zamknij)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var r1 = new Grid { Margin = new Thickness(8) }; var tlo = new Canvas(); r1.Children.Add(tlo); r1.Children.Add(sp);
            // elipsa jest tak wysoka, żeby rogi przycisków mieściły się w niej także na górze i na dole
            void Dopasuj() { sp.Measure(new Size(400, 2000)); r1.Width = 404; r1.Height = Math.Max(190, sp.DesiredSize.Height * 1.66); tlo.Children.Clear(); RamaElipsy(tlo, new KsztaltElipsy(r1.Width / 2, r1.Height / 2, r1.Width / 2 - 5, r1.Height / 2 - 5), 5); }
            var ty = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 2) }; ty.Children.Add(new Przewijany(Kolo.T(Win.Tytul(h), 16, FontWeights.Bold), Pulpit.Ile > 1 ? 130 : 210)); if (Pulpit.Ile > 1) ty.Children.Add(new Przewijany(Kolo.T(" · " + Pulpit.Nazwa(Pulpit.Gdzie(h)), 16, FontWeights.Normal, Kolo.Mieta), 90)); sp.Children.Add(ty);
            void W1(string znak, string nazwa, string opis, bool mieta, Action a, bool zamknie = true)
            {
                var g = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(new Image { Source = PanelWindows.Obraz(znak, 0xFF5FE3C0), Width = 24, Height = 24, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center });
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; void Lewo(TextBlock x) { x.TextAlignment = TextAlignment.Left; t.Children.Add(new Przewijany(x, 212) { HorizontalAlignment = HorizontalAlignment.Left }); } Lewo(Kolo.T(nazwa, 15, FontWeights.Bold)); if (opis != null) Lewo(Kolo.T(opis, 12.5, FontWeights.Normal, Kolo.Szary)); g.Children.Add(t);
                var b = Przycisk("", 15, () => { if (zamknie) zamknij(); a(); }, mieta); b.Content = g; b.Width = 284; b.Height = opis != null ? 58 : 44; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(18, 0, 14, 1); b.Margin = new Thickness(0, 7, 0, 0); System.Windows.Automation.AutomationProperties.SetName(b, nazwa); sp.Children.Add(b);
            }
            W1("M4,12 H19 M13,6 L19,12 L13,18", Tr("Przejdź do niego"), null, false, () => IdzDo(h)); foreach (var x in Wysylki(h)) W1(ZnakWyslij, x.nazwa, x.opis, true, () => Zapytaj(x.nazwa, x.opis, x.a), false);
            // to samo okienko pyta, zanim cokolwiek się przeniesie
            void Zapytaj(string co, string opis, Action a) { sp.Children.RemoveRange(1, sp.Children.Count - 1); var t = Kolo.T(co + "?", 15.5, FontWeights.Bold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(t); W1(ZnakWyslij, Tr("Tak, wyślij"), opis, true, a); W1("M6,6 L18,18 M18,6 L6,18", Tr("Zostaw tutaj"), null, false, () => { }); Dopasuj(); }
            Dopasuj(); return r1;
        }
        internal const string ZnakWyslij = "M3,6 H11 V18 H3 Z M14,12 H21 M18,9 L21,12 L18,15";
        PodgladListwy przyOtwartych; void PanelPrzyOknie(Kolo k, IntPtr h, double odstep = 18, bool zLewej = false) => (przyOtwartych ?? (przyOtwartych = new PodgladListwy(this))).Podlacz(k, h, null, odstep, zLewej);

        // ---------- dwie kule w „Otwartych programach” ----------
        bool DwieKule => w.T == Typ.Otwarte && Pulpit.Ile == 2 && !ObaTeraz && pole.ActualWidth >= 1000 && pole.ActualWidth > pole.ActualHeight * 1.35;
        List<(IntPtr h, string prog)> WOtwartych() => DwieKule ? OtwarteWszedzie() : OtwarteStrony(StronaKosmosu);
        double RysujDwieKule(double W, double H, Point c, Func<string, double, Brush, Kolo> dodaj)
        {
            double sr = Math.Min(H * 0.5, W * 0.23), D = Math.Min(H * 0.9, (W - sr) / 2 - 36); Tlo(0, 0, c, sr); var l = Pasujace();
            for (int i = 0; i < 2; i++)
            {
                int nr = i; bool tu = i == Pulpit.Teraz; var s = new Point(i == 0 ? (W - sr) / 4 : W - (W - sr) / 4, c.Y + 8); var k = dodaj("m:p:" + i, D, Kolo.TloMiejsce); k.Miejsce = "p:" + i; k.Content = null; System.Windows.Automation.AutomationProperties.SetName(k, Pulpit.Nazwa(i)); k.Postaw(pole, s);
                void Klik() { if (nr == Pulpit.Teraz) MenuPulpitu(nr, s); else { Pulpit.Przejdz(nr); Dzwiek.Graj("miejsce", nr); Rysuj(null, false); dolny.Odswiez(); } } Podlacz(k, Klik);
                var moje = l.Where(x => Pulpit.Gdzie(x.H) == nr).ToList(); if (moje.Count == 0) { var pu = Kolo.T(Tr("Nic tu nie jest otwarte"), 17, FontWeights.Normal, Kolo.Szary); pu.IsHitTestVisible = false; pu.Measure(new Size(D, D)); Canvas.SetLeft(pu, s.X - pu.DesiredSize.Width / 2); Canvas.SetTop(pu, s.Y - pu.DesiredSize.Height / 2); Panel.SetZIndex(pu, 2); pole.Children.Add(pu); }
                var (b, gdzieS) = WKole(moje.Count, D * 0.88); for (int j = 0; j < moje.Count; j++) { var x = moje[j]; var o = dodaj("o:" + x.H, b, Kolo.TloMiejsce); TrescOkna(o, x, b); o.Postaw(pole, new Point(s.X + gdzieS[j].X, s.Y + D * 0.02 + gdzieS[j].Y)); Panel.SetZIndex(o, 3); Podlacz(o, () => x.A(o.Srodek)); }
                // nazwa pulpitu na górnym brzegu kuli
                var n = new StackPanel { Orientation = Orientation.Horizontal }; n.Children.Add(Pasek.ZnakNumeru(i + 1)); var nt = new Przewijany(Kolo.T(Pulpit.Nazwa(i), 18, FontWeights.Bold), D * 0.35) { Margin = new Thickness(10, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center }; n.Children.Add(nt); if (tu) { var t = Kolo.T(Tr("tutaj jesteś"), 14, FontWeights.Normal, Kolo.Mieta); t.Margin = new Thickness(11, 1, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; n.Children.Add(t); }
                var p = Przycisk("", 18, Klik, tu); p.Content = n; p.Height = 48; p.Padding = new Thickness(18, 0, 20, 0); p.ToolTip = Listwa.Dymek(Tr(tu ? "Jesteś tutaj. Kliknij, żeby zmienić nazwę albo usunąć" : "Kliknij, żeby tu przejść")); System.Windows.Automation.AutomationProperties.SetName(p, Pulpit.Nazwa(i)); p.Measure(new Size(D, 48)); Canvas.SetLeft(p, s.X - p.DesiredSize.Width / 2); Canvas.SetTop(p, Math.Max(2, s.Y - D / 2 - 22)); Panel.SetZIndex(p, 4); pole.Children.Add(p);
            }
            return sr;
        }
        // miejsca n kul w kole o średnicy d: jedna na środku, do siedmiu w kręgu, więcej w plastrze miodu
        static (double b, List<Point> l) WKole(int n, double d)
        {
            var l = new List<Point>(); if (n <= 1) { l.Add(new Point(0, 0)); return (d * 0.44, l); }
            if (n <= 7) { double s = Math.Sin(Math.PI / n), b = Math.Min(d * 0.42, d * s / (1 + s) * 0.95), r = n == 2 ? b * 0.58 : (d - b) / 2; for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n - (n == 2 ? Math.PI : Math.PI / 2); l.Add(new Point(r * Math.Cos(a), r * Math.Sin(a))); } return (b, l); }
            int kr = 1; while (1 + 3 * kr * (kr + 1) < n) kr++; double krok = d / (2 * kr + 1); for (int q = -kr; q <= kr; q++) for (int r = Math.Max(-kr, -q - kr); r <= Math.Min(kr, -q + kr); r++) l.Add(new Point(krok * (q + r / 2.0), krok * r * Math.Sqrt(3) / 2)); return (krok * 0.95, l.OrderBy(p => Math.Round(p.X * p.X + p.Y * p.Y)).Take(n).ToList());
        }
    }
}
