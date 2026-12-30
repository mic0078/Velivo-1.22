using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;
using Path = System.IO.Path;

namespace VelivoOrbit
{
    // 🕳 kosz jako czarna dziura na orbicie i mała w Sterach (właściciel 2026-12-27, film zatwierdzony). Światło wokół niej ugięte jest naprawdę: tory policzone raz w dokumentacja/dziura-orbit.py, karta graficzna tylko obraca gaz (dziura/dziura.ps).
    // Im więcej w koszu, tym dysk szerszy, jaśniejszy i szybszy
    sealed class ObrazDziury : ShaderEffect
    {
        internal const double Widac = 0.78;   // tyle obrazu zajmuje dysk; reszta to zanikająca poświata
        static readonly DependencyProperty[] obrazy = new DependencyProperty[4], liczby = new DependencyProperty[3]; static readonly string[] pliki = { "mapa.png", "stale.png", "wzor.jpg", "barwy.png" }; static readonly ImageBrush[] pedzle = new ImageBrush[4]; static PixelShader program;
        static ObrazDziury()
        {
            for (int i = 0; i < 4; i++) obrazy[i] = RegisterPixelShaderSamplerProperty("Obraz" + i, typeof(ObrazDziury), i, SamplingMode.Bilinear);
            for (int i = 0; i < 3; i++) liczby[i] = DependencyProperty.Register("L" + i, typeof(Point4D), typeof(ObrazDziury), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i)));
        }
        static Uri Adres(string n) => new Uri("pack://application:,,,/VelivoOrbit;component/dziura/" + n);
        static ImageBrush Pedzel(string n) { var p = new ImageBrush(Obraz(n)); p.Freeze(); return p; }
        internal static ImageSource Ikona(bool pelna) => Obraz(pelna ? "kosz1.png" : "kosz0.png");
        static ImageSource Obraz(string n) { var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.UriSource = Adres(n); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        ObrazDziury()
        {
            if (program == null) { var p = new PixelShader { UriSource = Adres("dziura.ps") }; p.Freeze(); program = p; } PixelShader = program;
            for (int i = 0; i < 4; i++) { SetValue(obrazy[i], pedzle[i] ?? (pedzle[i] = Pedzel(pliki[i]))); UpdateShaderValue(obrazy[i]); } foreach (var l in liczby) UpdateShaderValue(l);
        }
        // kula do kliknięcia: d - średnica tego, co widać
        internal static (Kolo, ObrazDziury) Kula(double d, string nazwa)
        {
            var o = new ObrazDziury(); double s = d / Widac; var k = new Kolo(d, Kolo.Pusty, Kolo.Pusty) { Klucz = "dziura", ZawszeZywe = true }; k.Content = new Rectangle { Width = s, Height = s, Margin = new Thickness((d - s) / 2), Fill = pedzle[0], Effect = o, IsHitTestVisible = false }; System.Windows.Automation.AutomationProperties.SetName(k, nazwa); return (k, o);
        }
        internal void Ustaw(double obrot, double pelny, double blysk)
        {
            void L(int i, double x, double y, double z, double w) => SetValue(liczby[i], new Point4D(x, y, z, w)); double a = -obrot, b = -obrot * 0.61, zew = 4.9 + 1.1 * pelny;
            L(0, Math.Cos(a), Math.Sin(a), Math.Cos(b), Math.Sin(b)); L(1, (0.70 + 0.46 * pelny + blysk * 0.6) * 0.305, 0.75 + 0.5 * pelny, zew, 1 / (zew * 0.36)); L(2, 0.35 + 0.5 * pelny + blysk, (0.55 + 0.45 * pelny + blysk) * 0.8, 0, 0);
        }
    }

    sealed partial class Okno
    {
        internal const string DoDziury = "dziura"; static readonly string[] Dziury = { "nie", "na orbicie i w Sterach", "tylko na orbicie", "tylko w Sterach" };
        Kolo dziura; ObrazDziury dziuraO; double dziuraKat, dziuraPelna, dziuraBlysk; long koszIle; bool dziuraRusza; Point dziuraOd, dziuraZwykla;
        internal bool DziuraWSterach => U.Dziura == 1 || U.Dziura == 3; bool DziuraNaOrbicie => (U.Dziura == 1 || U.Dziura == 2) && polowa < 0;
        // przy dwóch pulpitach obok siebie kosz i wyłączanie to jedna czarna dziura w Sterach: „zgadnij gdzie, do czarnej dziury, czyli gdzie jest przycisk zamykania” (właściciel 2026-12-29). Kliknięcie tylko otwiera wybór, niczego nie wyłącza
        internal bool DziuraZWylaczaniem => ObaTeraz && U.Dziura != 0; internal long WKoszu => koszIle;
        static double Pelnosc(long ile) => ile <= 0 ? 0 : Math.Min(1, 0.4 + 0.3 * Math.Log10(ile));   // jedna rzecz już widać, sto - cały blask

        void KrokDziury(double dt)
        {
            if (dziura == null && dolny.Dziura == null) return; bool nad = ciagniete != null && ruch && nadDziura; double p = Pelnosc(koszIle), k = Math.Min(1, dt * 2.5); dziuraPelna += (p - dziuraPelna) * k; dziuraBlysk += ((nad ? 0.35 : 0) - dziuraBlysk) * k;
            dziuraKat += dt * (0.75 + 0.9 * dziuraPelna + 1.6 * dziuraBlysk); dziuraO?.Ustaw(dziuraKat, dziuraPelna, dziuraBlysk); dolny.Dziura?.Ustaw(dziuraKat, dziuraPelna, dziuraBlysk);
        }
        // połknięcie widać zawsze, także gdy czarna dziura poza tym stoi
        Takt blyskD; void BlyskDziury()
        {
            dziuraBlysk = 0.7; if (Rusza("kosz") && ruchZ?.IsEnabled == true) return; blyskD?.Stop(); var od = System.Diagnostics.Stopwatch.StartNew(); double byl = 0; Takt t = null; blyskD = t = new Takt(Klatka, () => { double s = od.Elapsed.TotalSeconds; KrokDziury(Math.Min(0.1, s - byl)); byl = s; if (s < 1.8) return; t.Stop(); blyskD = null; }); t.Start();
        }
        // bez ruchu: od razu gotowy obraz
        internal void DziuraStoi() { dziuraPelna = Pelnosc(koszIle); dziuraBlysk = 0; dziuraO?.Ustaw(dziuraKat, dziuraPelna, 0); dolny?.Dziura?.Ustaw(dziuraKat, dziuraPelna, 0); }

        // na orbicie, w najluźniejszym miejscu między planetami; gdzie za ciasno, tam jej nie ma - zostaje ta w Sterach
        void PolozDziure(List<Kolo> kola, Tarcza t, Point c, double bok)
        {
            dziura = null; dziuraO = null; if (!DziuraNaOrbicie) return; double W = pole.ActualWidth, H = pole.ActualHeight, naj = Math.Min(W, H) * 0.215, d = 0; var gdzieD = new Point();
            var zajete = kola.Where(k => !k.Srodkowe).Select(k => (k.Srodek, r: k.D / 2 + 4)).ToList(); if (U.RuchDuzych == PowolnaOrbita && t.Rx > 0 && kola.Count > 0) for (int i = 0; i < 72; i++) { double a = i * Math.PI / 36; zajete.Add((new Point(c.X + t.Rx * Math.Cos(a), c.Y + t.Ry * Math.Sin(a)), kola[0].D / 2 + 4)); }
            zajete.AddRange(ZajeteKsiezycami()); zajete.Add((c, t.Srednica / 2 * (U.KulaTu == Gwiazda.Numer ? 1.12 : 1.02) + 4)); double Luz(Point p) => Math.Min(Math.Min(Math.Min(p.X - bok, W - bok - p.X), Math.Min(p.Y, H - p.Y)) - 4, zajete.Min(z => (p - z.Item1).Length - z.Item2));
            double ocena = double.MinValue; for (double x = bok + 40; x < W - bok - 40; x += 14) for (double y = 40; y < H - 40; y += 14)
            {
                var p = new Point(x, y); double r = Math.Min(naj / 2, Luz(p)); if (r < 36) continue; double o = r * 4 - Math.Abs(x - (W / 2 + W * 0.2)) * 0.12 - (H - y) * 0.12; if (o > ocena) { ocena = o; gdzieD = p; d = 2 * r; }   // tak jak na filmie: u dołu, na prawo od środka
            }
            if (U.DziuraX is double ux && U.DziuraY is double uy) { dziuraZwykla = d > 0 ? gdzieD : new Point(-999, -999); d = Math.Max(84, d); gdzieD = WPolu(new Point(ux * W, uy * H), d); } else if (d == 0) return; else dziuraZwykla = gdzieD;
            var (k1, o1) = ObrazDziury.Kula(d, Tr("Kosz")); dziura = k1; dziuraO = o1; Panel.SetZIndex(k1, 4); k1.Postaw(pole, gdzieD); PodlaczDziure(k1, () => OtworzKosz(k1.Srodek)); DziuraStoi();
            var n = Kolo.T(Tr("Kosz"), Math.Max(12, d * 0.09)); n.IsHitTestVisible = false; n.Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Opacity = 1, Color = Kolo.Jasny ? Colors.White : Colors.Black }; n.Measure(new Size(999, 999)); Canvas.SetLeft(n, gdzieD.X - n.DesiredSize.Width / 2); Canvas.SetTop(n, gdzieD.Y + d * 0.37); Panel.SetZIndex(n, 5); pole.Children.Add(n); dziuraNapis = n;
            k1.PreviewMouseLeftButtonDown += (s, e) => { dziuraOd = e.GetPosition(pole); dziuraRusza = false; };
            k1.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || dziura != k1) return; var p = e.GetPosition(pole); if (!dziuraRusza) { if ((p - dziuraOd).Length < 9) return; dziuraRusza = true; k1.CaptureMouse(); }
                var q = WPolu(gdzieD + (p - dziuraOd), d); if ((q - dziuraZwykla).Length < 26) q = dziuraZwykla; k1.Przesun(q.X - gdzieD.X, q.Y - gdzieD.Y); n.RenderTransform = new TranslateTransform(q.X - gdzieD.X, q.Y - gdzieD.Y); dziuraCel = q; e.Handled = true;
            };
            k1.PreviewMouseLeftButtonUp += (s, e) => { if (!dziuraRusza) return; e.Handled = true; dziuraRusza = false; k1.ReleaseMouseCapture(); bool wraca = (dziuraCel - dziuraZwykla).Length < 1; U.DziuraX = wraca ? (double?)null : dziuraCel.X / W; U.DziuraY = wraca ? (double?)null : dziuraCel.Y / H; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); };
        }
        TextBlock dziuraNapis; Point dziuraCel; bool nadDziura;
        Point WPolu(Point p, double d) => new Point(Math.Max(d / 2 + 4, Math.Min(pole.ActualWidth - d / 2 - 4, p.X)), Math.Max(d / 2 + 4, Math.Min(pole.ActualHeight - d / 2 - 4, p.Y)));
        internal void PodlaczDziure(Kolo k, Action klik)
        {
            ToolTipService.SetInitialShowDelay(k, 700); var o = Tr("Kosz: przeciągnij tu plik, a wpadnie do środka") + "\n" + Tr("Kliknij, żeby zobaczyć, co w nim jest"); if (U.Ciekawostki) DymekSwiata.Podepnij(this, k, "Czarna dziura", o); else k.ToolTip = Listwa.Dymek(o); k.Click += (s, e) => klik(); k.MouseRightButtonUp += (s, e) => { e.Handled = true; if (WidacKosmos) MenuDziury(e.GetPosition(Ekran), k != dziura); else { DoKregow(); MenuDziury(Srodek(), true); } };
        }
        // schowana znika tylko stamtąd, gdzie ją kliknięto (właściciel 2026-12-27: „schowałem czarną dziurę z orbity, to zniknęła mi też ze Sterów”)
        void MenuDziury(Point p, bool wSterach)
        {
            var l = new List<(string, Action)> { (Tr("Otwórz"), () => OtworzKosz(null)) }; if (koszIle > 0) l.Add((Tr("Opróżnij kosz"), OproznijKosz)); if (U.DziuraX != null) l.Add((Tr("Domyślne miejsce"), () => { U.DziuraX = U.DziuraY = null; Zapisz(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); })); l.Add((Tr(wSterach ? "Schowaj ze Sterów" : "Schowaj z orbity"), () => { U.Dziura = U.Dziura != 1 ? 0 : wSterach ? 2 : 3; UstawDziure(); Powiedz(Tr(U.Dziura == 0 ? "Czarna dziura schowana. Wróci z Ustawień, z grupy Ikony, foldery i kursor" : U.Dziura == 3 ? "Czarna dziura została w Sterach" : "Czarna dziura została na orbicie")); }));
            Krag(p, Tr("Kosz") + "\n" + (koszIle > 0 ? Tr("Rzeczy: ") + koszIle : Tr("pusty")), l);
        }
        void UstawDziure() { Zapisz(); dolny.Buduj(); Rysuj(null, false); }

        // ---------- wrzucanie ----------
        bool NadDziura(Point p) { bool W(Kolo k, double r) { if (k == null || !k.IsVisible) return false; var c = k.TranslatePoint(new Point(k.D / 2, k.D / 2), pole); return (p - c).Length <= r; } return W(dziura, (dziura?.D ?? 0) / 2) || W(dolny.DziuraK, 34); }
        Point SrodekDziury(Point p) { Point C(Kolo k) => k.TranslatePoint(new Point(k.D / 2, k.D / 2), Ekran); var l = new[] { dziura, dolny.DziuraK }.Where(k => k != null && k.IsVisible).Select(C).ToList(); var q = pole.TranslatePoint(p, Ekran); return l.Count == 0 ? q : l.OrderBy(c => (c - q).Length).First(); }
        string CoZDziura(Kolo k) => k.H != IntPtr.Zero || k.Miejsce != null || !DoWyrzucenia(k.R) && !ZListy(k.R) ? Tr("Tego czarna dziura nie wciąga") : ZListy(k.R) ? Tr("Puść, a zapytam, czy zdjąć to z listy. Nic nie zniknie z komputera") : Tr("Puść, a wpadnie do kosza");
        bool ZListy(Rzecz r) => r != null && w.T != Typ.Folder && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && (r.Program || U.Wlasne.ContainsKey(r.Otworz));   // program zostaje w komputerze, znika tylko z Orbita
        bool DoWyrzucenia(Rzecz r) => r != null && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && !ZListy(r) && NaDysku(r.Otworz);
        void WDziure(Kolo k)
        {
            if (k.H != IntPtr.Zero) { Powiedz(Tr("Okna programów zamykasz krzyżykiem. Czarna dziura wciąga pliki i foldery")); return; } if (k.Miejsce != null) { Powiedz(Tr("Planet czarna dziura nie wciąga. Żeby schować planetę: prawy przycisk i „Ukryj”")); return; }
            var r = k.R; if (ZListy(r))
            {
                bool wl = U.Wlasne.ContainsKey(r.Otworz); Pytanie(Tr("Zdjąć z listy Orbita: ") + Krotka(r.Nazwa).Split('\n')[0] + "? " + Tr(r.Program ? "Program zostanie w komputerze." : "Plik zostanie na dysku."), Tr("Zdejmij"), () => { if (wl) { BazaProgramow.Zapomnij(r.Id); U.Wlasne.Remove(r.Otworz); U.Miejsca.Remove(r.Id); U.Przypiete.Remove(r.Id); foreach (var q in U.Kolka.Values) q.Remove(r.Id); Wszystko.Remove(r); } else U.Usuniete.Add(r.Id); Zapisz(); Rysuj(null, false); Zrobione(Tr(wl ? "Skrót usunięty. Oryginał został na dysku." : "Usunięte z listy. Program został w komputerze. Wróci z Ustawień.")); }); return;
            }
            if (!DoWyrzucenia(r)) { Powiedz(Tr("To należy do komputera i zostaje na miejscu")); return; } Wciagnij(new List<string> { r.Otworz }, r.Ikona, gdzie.TryGetValue(k.Klucz, out var p) ? p : k.Srodek, k);
        }
        // dysk bez kosza (pendrive, sieć) kasuje od razu na zawsze, więc tam zostaje pytanie
        internal void Wciagnij(List<string> l, ImageSource obraz, Point skad, Kolo k = null) => ThreadPool.QueueUserWorkItem(_ =>
        {
            bool kosz = MaKosz(l[0]); Dispatcher.BeginInvoke(new Action(() => { if (!kosz) { WyrzucPliki(l); return; } if (k != null) k.Opacity = 0; Spirala(obraz, skad, () => { BlyskDziury(); Wyrzuc(l, true); }); }));
        });
        void Spirala(ImageSource obraz, Point skad, Action potem)
        {
            Dzwiek.Graj("zamkniecie"); if (obraz == null) { potem(); return; } var c = SrodekDziury(skad); var od = pole.TranslatePoint(skad, Ekran) - c; if (od.Length < 40) od = new Vector(-62, -46); double r0 = od.Length, fi0 = Math.Atan2(od.Y, od.X), b = 56; var sk = new ScaleTransform(1, 1); var ob = new RotateTransform(); var pr = new TranslateTransform();
            var i = new Image { Source = obraz, Width = b, Height = b, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { sk, ob, pr } } }; var pl = new Canvas { IsHitTestVisible = false }; Grid.SetRowSpan(pl, 3); pl.Children.Add(i); ((Grid)Content).Children.Add(pl);
            var zeg = System.Diagnostics.Stopwatch.StartNew(); Takt t = null; t = new Takt(16, () =>
            {
                double q = Math.Min(1, zeg.Elapsed.TotalSeconds / 1.1), r = r0 * (1 - Math.Pow(q, 1.5)) + 6 * q, fi = fi0 + 2.4 * q + 5.2 * Math.Pow(q, 2.6); double x = c.X + r * Math.Cos(fi), y = c.Y + r * Math.Sin(fi) * (0.62 + 0.38 * (1 - q)); sk.ScaleX = 1 + 0.65 * Math.Pow(q, 1.5) - 0.9 * q * q * q; sk.ScaleY = 1 - 0.9 * Math.Pow(q, 1.1); ob.Angle = (Math.Atan2(y - c.Y, x - c.X) + 0.9 * q) * 180 / Math.PI * Math.Min(1, q * 3); pr.X = x - b / 2; pr.Y = y - b / 2; i.Opacity = q < 0.62 ? 1 : Math.Max(0, 1 - (q - 0.62) / 0.24);
                if (q < 1) return; t.Stop(); ((Grid)Content).Children.Remove(pl); potem();
            }); t.Start();
        }
        // „Cofnij” pod wiadomością: ostatnio wyrzucone wraca na swoje miejsca
        void CofnijKosz(List<string> l) => NaKoszu(() =>
        {
            var w = KoszWindows.Czytaj(MiejscaKosza()); var t = l.Select(p => w.Where(x => x.Skad.Equals(p, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Kiedy).FirstOrDefault()).Where(x => x != null).ToList(); if (t.Count == 0) return Tr("Tego nie ma już w koszu"); foreach (var x in t) KoszWindows.Przywroc(x);
            Dispatcher.BeginInvoke(new Action(() => { Wczytaj(); if (this.w.T == Typ.Folder) CzytajFolder(this.w); PoPlikach(); })); return Tr("Wróciło na miejsce: ") + CoTo(l);
        });
    }
}
