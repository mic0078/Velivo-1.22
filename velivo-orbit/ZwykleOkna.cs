using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;
using Path = System.IO.Path;

namespace VelivoOrbit
{
    // 🪟 zwykłe okna: programy, które otwierają się bez oprawy Orbita (makieta właściciela 2026-12-28: „nie ma wyraźnego zaznaczenia”, „brakuje ikony i prostej obsługi”, „wyboru układu też nie ma”). Pięć układów, wybrany z obwódką i ptaszkiem, jeden podpisany przycisk
    sealed partial class Okno
    {
        // jedno miejsce, które zmienia spis; ślad w dzienniku bez ścieżki, żeby było widać, co się działo
        void ZapamietajZwykle(string klucz, bool zwykle) { U.Wolne.Remove(klucz); if (zwykle) U.Wolne.Add(klucz); Zapisz(); Dziennik.Uwaga("zwykłe okna: " + (zwykle ? "+ " : "- ") + Path.GetFileName(klucz) + ", razem " + U.Wolne.Count); }
        Rzecz RzeczKlucza(string k) => k.StartsWith("app:", StringComparison.Ordinal) ? Wszystko.FirstOrDefault(r => k.Substring(4).Equals(r.Aumid, StringComparison.OrdinalIgnoreCase)) : RzeczProgramu(k);
        string NazwaKlucza(string k)
        {
            if (RzeczKlucza(k) is Rzecz r) return r.Nazwa.Split('\n')[0]; if (k.StartsWith("app:", StringComparison.Ordinal)) return k.Substring(4).Split('_')[0]; try { var o = System.Diagnostics.FileVersionInfo.GetVersionInfo(k).FileDescription; if (!string.IsNullOrWhiteSpace(o)) return o.Trim(); } catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { } return Path.GetFileNameWithoutExtension(k);
        }
        // klucz programu, zanim się uruchomi; "" = nie da się go rozpoznać z góry
        string KluczPrzed(Rzecz r) => r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && PrzezAktualizator(r) == null ? r.Cel.ToLowerInvariant() : r.Aumid?.Contains("!") == true ? "app:" + r.Aumid.ToLowerInvariant() : "";

        sealed class OknoZwykle { internal string K, Nazwa, Stan; internal Rzecz R; internal IntPtr H; internal bool Zawsze, Czeka; }
        const double OkW = 1200, OkH = 840; double OkWys => Ekran.ActualHeight > 900 ? 0.88 : 1; string wybraneO; int obrotO; double miejsceO; string szukaO = ""; bool oknaWidac;
        List<OknoZwykle> SpisZwyklych()
        {
            var l = U.Wolne.Select(k => new OknoZwykle { K = k, Zawsze = true, Stan = Tr("zawsze") }).ToList(); foreach (var h in Przestrzen.TylkoRaz()) { var k = Win.KluczOkna(h).ToLowerInvariant(); if (k != "" && l.All(x => x.K != k)) l.Add(new OknoZwykle { K = k, H = h, Stan = Tr("tylko raz, do zamknięcia") }); }
            foreach (var k in Przestrzen.CzekajaRaz().Select(x => x.ToLowerInvariant())) if (l.All(x => x.K != k)) l.Add(new OknoZwykle { K = k, Czeka = true, Stan = Tr("tylko raz, przy następnym otwarciu") }); foreach (var x in l) { x.R = RzeczKlucza(x.K); x.Nazwa = NazwaKlucza(x.K); } return l.OrderBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal void OtworzZwykleOkna() { Dzwiek.Graj("menu"); Nakladka(); oknaWidac = true; wybraneO = null; obrotO = 0; miejsceO = 0; poZamknieciu = () => { oknaWidac = false; PoPowrocie(() => Rysuj(null, false)); }; RysujZwykleOkna(); PierwszyRaz("zwykleokna", true); }
        void RysujZwykleOkna()
        {
            var l = SpisZwyklych(); if (l.All(x => x.K != wybraneO)) wybraneO = null; int u = U.UkladOkien; OknoElipsy we = null; Action<FrameworkElement, double, double, bool> Na; const string Opis = "Te programy otwierają się w oknie Windows, bez oprawy Orbita."; if (WElipsie) { we = new OknoElipsy(this); we.Tytul(Tr("Zwykłe okna"), Tr(Opis), Kolo.Rysunek("u-okna")); Na = we.Plaskie(OkW, 134, 616, -0.57, 0.69); } else PanelSieci(OkW, OkH, Tr("Zwykłe okna"), Tr(Opis), Kolo.Rysunek("u-okna"), ZamknijNakladke, out Na, OkWys);
            // układy od razu na wierzchu: jedno kliknięcie i widać różnicę
            double ux = 112; foreach (var i in new[] { RozkladGrupy.Lista, RozkladGrupy.Rzedy, RozkladGrupy.Galaktyka, RozkladGrupy.Karuzela, RozkladGrupy.Orbity }) { var (n, rys) = RozkladGrupy.Uklady[i]; var k = new Kolo(46, Kolo.TloProgram, i == u ? Kolo.Mieta : Kolo.Linia); k.Tag = i == u ? 3.0 : 1.2; k.Sama(Kolo.Rysunek(rys), Tr("Układ") + ": " + Tr(n), 30); k.ToolTip = Listwa.Dymek(Tr("Układ") + ": " + Tr(n)); k.Click += (s, e) => { if (U.UkladOkien == i) return; U.UkladOkien = i; Zapisz(); miejsceO = 0; Dzwiek.Graj("menu"); RysujZwykleOkna(); }; if (we != null) { double dk = Math.Max(36, 46 * we.S); k.Width = k.Height = dk; we.Poloz(k, dk, we.E.P(2.5 * (dk + 8) - (ux - 112) / 56 * (dk + 8), -0.665)); } else Na(k, ux, 28, true); ux += 56; } if (we != null) we.Napis(Tr("Układ"), -0.665, -2.5 * (Math.Max(36, 46 * we.S) + 8) + 14, 1, 16, false, Kolo.Szary); else Na(Lad(Tr("Układ"), 17, false, Kolo.Szary), ux + 4, 39, true);
            var dol = new Canvas(); if (we != null) we.C.Children.Add(dol); else Na(dol, 48, OkH - 82, false); var kule = new List<(OknoZwykle x, Action odn)>(); TextBlock srodek = null;
            void Dol()
            {
                dol.Children.Clear(); double px = 0; var w1 = l.FirstOrDefault(x => x.K == wybraneO); if (we != null) { var p = new List<(string, string, bool, double, Action)>(); if (w1 != null && u != RozkladGrupy.Lista) p.Add((Tr("Przywróć do Orbita: ") + w1.Nazwa, "u-przestrzen", true, 0, () => PrzywrocDoOrbita(w1))); p.Add((Tr("Dodaj program"), "o-dodaj", l.Count == 0, 0, () => { szukaO = ""; RysujDodawanieOkna(); })); p.Add((Tr("Wróć"), null, true, 0, ZamknijNakladke)); var bylo = we.C; we.C = dol; we.Rzad(0.8, -we.Cala(p.ToArray()) / 2, p.ToArray()); we.C = bylo; if (srodek != null) srodek.Text = Tr(w1 == null ? "Kliknij program, żeby go wybrać" : "Teraz użyj przycisku na dole"); return; }
                if (w1 != null && u != RozkladGrupy.Lista) { var p = LadB(Tr("Przywróć do Orbita: ") + w1.Nazwa, "u-przestrzen", () => PrzywrocDoOrbita(w1), true, 52, 18); p.BorderThickness = new Thickness(2); dol.Children.Add(p); px = Szer(p) + 14; } var d = LadB(Tr("Dodaj program"), "o-dodaj", () => { szukaO = ""; RysujDodawanieOkna(); }, l.Count == 0, 52, 18); Canvas.SetLeft(d, px); dol.Children.Add(d);
                if (srodek != null) srodek.Text = Tr(w1 == null ? "Kliknij program, żeby go wybrać" : "Teraz użyj przycisku na dole");
            }
            void Wybierz1(OknoZwykle x) { wybraneO = wybraneO == x.K ? null : x.K; Dzwiek.Graj("wiecej", 4); foreach (var q in kule) q.odn(); Dol(); }
            // kula z ikoną, pod nią nazwa i na jak długo; wybrana ma obwódkę i ptaszek
            Canvas Kula(OknoZwykle x, double d, double szer, bool podpis)
            {
                var c = new Canvas { Width = szer, Height = d + 54 }; var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(x.Nazwa + "\n" + x.Stan), WSieci = x.R?.Siec == true }; k.Sama(x.R?.Ikona, x.Nazwa, d * 0.56); if (x.R != null) { if (x.R.Ikona == null) DajIkone(x.R, i => k.Obraz(i)); } else if (!x.K.StartsWith("app:", StringComparison.Ordinal) && IkonaProgramu(x.K, i => k.Obraz(i)) is ImageSource ik) k.Obraz(ik); k.Click += (s, e) => Wybierz1(x); Canvas.SetLeft(k, (szer - d) / 2); c.Children.Add(k);
                var pt = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Kolo.Mieta, IsHitTestVisible = false, Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,6 L5,11 L14,0"), Stroke = Kolo.Ciemny, StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; Canvas.SetLeft(pt, (szer + d) / 2 - 28); Canvas.SetTop(pt, -4); c.Children.Add(pt);
                if (podpis) { void N(string t, double pt1, bool gruby, double y) { var n = new Przewijany(Lad(t, pt1, gruby, gruby ? null : Kolo.Szary), szer) { IsHitTestVisible = false }; n.Measure(new Size(szer, 40)); Canvas.SetLeft(n, (szer - n.DesiredSize.Width) / 2); Canvas.SetTop(n, y); c.Children.Add(n); } N(x.Nazwa, 17, true, d + 6); N(x.Stan, 14, false, d + 30); }
                void Odn() { bool tu = wybraneO == x.K; k.BorderBrush = tu ? Kolo.Mieta : Kolo.Linia; k.Tag = tu ? 4.0 : 1.2; pt.Visibility = tu ? Visibility.Visible : Visibility.Collapsed; AutomationProperties.SetName(k, x.Nazwa + ", " + x.Stan + (tu ? ", " + Tr("wybrany") : "")); } Odn(); kule.Add((x, Odn)); return c;
            }
            void Poloz(OknoZwykle x, double cx, double cy, double d, double szer, bool podpis = true) => Na(Kula(x, d, szer, podpis), cx - szer / 2, cy - d / 2, false);
            void Elipsa(double rx, double ry, double cy) { Na(new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = Kolo.Linia, StrokeThickness = 1.2, IsHitTestVisible = false }, OkW / 2 - rx, cy - ry, false); }

            if (l.Count == 0) { Na(NapisOkna(Tr("Teraz każdy program jest w oprawie Orbita."), 24, true, Kolo.Napis, OkW - 104), 52, 200, false); Na(NapisOkna(Tr("Gdy któryś źle w niej działa, dodaj go tutaj. Możesz też kliknąć „Zwykłe okno Windows” u góry otwartego programu."), 19, false, Kolo.Szary, OkW - 104), 52, 246, false); Dol(); return; }
            if (u == RozkladGrupy.Orbity && l.Count <= 18)
            {
                const double cy = 420; int n1 = l.Count <= 8 ? l.Count : 7, n2 = l.Count - n1; void Tor(IEnumerable<OknoZwykle> co, int ile, double rx, double ry, double d, double od) { Elipsa(rx, ry, cy); int i = 0; foreach (var x in co) { double a = od + 2 * Math.PI * i++ / ile; Poloz(x, OkW / 2 + rx * Math.Cos(a), cy + ry * Math.Sin(a), d, ile > 8 ? 128 : 160); } }
                if (n2 == 0) Tor(l, n1, n1 <= 6 ? 390 : 440, 195, n1 <= 6 ? 112 : 92, n1 == 2 ? Math.PI : -Math.PI / 2); else { Tor(l.Take(n1), n1, 262, 128, 62, -Math.PI / 2); Tor(l.Skip(n1), n2, 480, 236, 62, -Math.PI / 2 + Math.PI / n2); }
                double sd = n2 == 0 ? 176 : 112; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = sd - 22 }; sp.Children.Add(Kolo.T(Ile(l.Count, "program", "programy", "programów"), n2 == 0 ? 19 : 15)); srodek = Kolo.T("", n2 == 0 ? 14 : 11, FontWeights.Normal, Kolo.Szary); srodek.TextAlignment = TextAlignment.Center; ((TextBlock)sp.Children[0]).TextAlignment = TextAlignment.Center; sp.Children.Add(srodek); Na(new Kolo(sd, Kolo.TloMiejsce, Kolo.Linia) { Content = sp, IsHitTestVisible = false, Focusable = false }, OkW / 2 - sd / 2, cy - sd / 2 + (n2 == 0 ? 10 : 0), false);
            }
            else if (u == RozkladGrupy.Karuzela)
            {
                const double cy = 380; double[] kd = { 210, 150, 112, 84 }, kx = { 0, 220, 382, 500 }; int n = l.Count, widac = Math.Min(n, 7); obrotO = (obrotO % n + n) % n; for (int i = widac - 1; i >= 0; i--) { int k = i <= widac / 2 ? i : i - widac, a = Math.Abs(k); Poloz(l[((obrotO + k) % n + n) % n], OkW / 2 + Math.Sign(k) * kx[a], cy, kd[a], a == 0 ? 240 : a == 1 ? 168 : a == 2 ? 138 : 104); }
                if (n > 1) foreach (var lewo in new[] { true, false }) { var st = LadB(Tr(lewo ? "Poprzedni" : "Następny"), null, () => { obrotO += lewo ? -1 : 1; Dzwiek.Graj("wiecej", 4); RysujZwykleOkna(); }, false, 46, 16); Na(st, lewo ? OkW / 2 - 8 - Szer(st) : OkW / 2 + 8, 600, false); }
            }
            else if (u == RozkladGrupy.Galaktyka && l.Count <= 18)
            {
                var pp = new List<Rect>(); var dd = new List<double>(); double t = 0; bool male = l.Count > 9; for (int i = 0; i < l.Count; i++) { double d = i == 0 ? male ? 104 : 140 : male ? 66 : i < 5 ? 104 : 88, sw = Math.Max(male ? 128 : 160, d), h = d + 56; for (; ; t += 0.06) { var q = new Rect(9 * t * Math.Cos(t) * 1.7 - sw / 2, 9 * t * Math.Sin(t) * 0.82 - h / 2, sw, h); if (pp.Any(z => z.IntersectsWith(q))) continue; pp.Add(q); dd.Add(d); break; } }
                double lw = pp.Min(r => r.Left), g = pp.Min(r => r.Top), sz = pp.Max(r => r.Right) - lw, wy = pp.Max(r => r.Bottom) - g, s1 = Math.Min(1.35, Math.Min((OkW - 96) / sz, 610 / wy)); var c = new Canvas { Width = sz, Height = wy }; for (int i = 0; i < l.Count; i++) { var e = Kula(l[i], dd[i], pp[i].Width, true); Canvas.SetLeft(e, pp[i].Left - lw); Canvas.SetTop(e, pp[i].Top - g); c.Children.Add(e); } c.LayoutTransform = new ScaleTransform(s1, s1); Na(c, (OkW - sz * s1) / 2, 134 + Math.Max(0, (610 - wy * s1) / 2), false);
            }
            else if (u == RozkladGrupy.Lista)
            {
                if (we != null) { var li = new ListaElipsy(we, U.RuchStoi, -0.56, 0.66, 1, -0.7, 0.7, 56, 9) { Ile = l.Count, Od = (int)Math.Round(miejsceO), Wiersz = WierszOkna(we, Tr("Przywróć do Orbita"), "u-przestrzen", i => (l[i].K, l[i].R, l[i].Nazwa, l[i].Stan), i => PrzywrocDoOrbita(l[i])) }; li.Mozna = (a, b) => miejsceO = li.Od; li.Rysuj(); Dol(); return; }
                const double Rz = 72; var sp = new Spis(l.Count, Rz, OkW - 96, Math.Min(8 * Rz, l.Count * Rz), miejsceO, i => { var x = l[i]; var b = LadB(Tr("Przywróć do Orbita"), "u-przestrzen", () => PrzywrocDoOrbita(x), true, 46, 16.5); AutomationProperties.SetName(b, Tr("Przywróć do Orbita") + ": " + x.Nazwa); return PasekOkna(x.K, x.R, x.Nazwa, x.Stan, b); }, 2.9); sp.ScrollChanged += (s, e) => miejsceO = sp.Teraz; Na(sp, 48, 146, false);
            }
            else   // w rzędach, a przy wielu programach także zamiast orbit i galaktyki, bo da się przewijać
            {
                int kol = Math.Min(6, Math.Max(3, l.Count <= 4 ? 4 : l.Count <= 10 ? 5 : 6)), rz = (l.Count + kol - 1) / kol; double kw = (OkW - 96) / kol, d = kol == 6 ? 104 : 118, Rz = d + 84; var sp = new Spis(rz, Rz, OkW - 96, Math.Min(596, rz * Rz), miejsceO, i => { var c = new Canvas(); for (int j = 0; j < kol && i * kol + j < l.Count; j++) { int wtym = Math.Min(kol, l.Count - i * kol); var e = Kula(l[i * kol + j], d, kw - 14, true); Canvas.SetLeft(e, (kol - wtym) * kw / 2 + j * kw + 7); Canvas.SetTop(e, 12); c.Children.Add(e); } return c; }, 1); sp.ScrollChanged += (s, e) => miejsceO = sp.Teraz; Na(sp, 48, 140, false);
            }
            Dol();
        }
        FrameworkElement PasekOkna(string k, Rzecz r, string nazwa, string stan, Button guzik)
        {
            var g = new Grid(); void T(double bok, double gora, double dol, string p, double kr) { var b = new Border { CornerRadius = new CornerRadius(31), Margin = new Thickness(bok, gora, bok, dol), Opacity = kr }; b.SetResourceReference(Border.BackgroundProperty, p); g.Children.Add(b); } T(2, 5, 0, "PigulkaCien", 0.3); T(0, 0, 5, "TloDymka", 1); g.Children.Add(new Border { CornerRadius = new CornerRadius(31), Margin = new Thickness(0, 0, 0, 5), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), IsHitTestVisible = false });
            var c = new Canvas { Margin = new Thickness(0, 0, 0, 5) }; g.Children.Add(c); void N(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); } Canvas.SetRight(guzik, 9); Canvas.SetTop(guzik, 9); c.Children.Add(guzik); var im = new Image { Width = 40, Height = 40, Source = r?.Ikona ?? Kolo.Rysunek("programy") }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
            if (r != null) { if (r.Ikona == null) DajIkone(r, i => im.Source = i); } else if (!k.StartsWith("app:", StringComparison.Ordinal)) im.Source = IkonaProgramu(k, i => im.Source = i) ?? im.Source; N(Kolo.ZSiecia(im, r?.Siec ?? Rozpoznanie.WSieci(k)), 20, 12); N(new Przewijany(Lad(nazwa, 18.5, true), 390), 78, 19); N(new Przewijany(Lad(stan, 16, false, Kolo.Szary), 300), 490, 21); return g;
        }
        void PrzywrocDoOrbita(OknoZwykle x)
        {
            void Zmien(bool zwykle) { if (x.Zawsze) ZapamietajZwykle(x.K, zwykle); else if (x.Czeka) przestrzen?.RazNastepne(x.K, zwykle); else przestrzen?.Raz(x.H, zwykle); Dzwiek.Graj("odlozenie"); if (oknaWidac) RysujZwykleOkna(); }
            Zmien(false); MeldujZmiane(Meldunki.Gotowe, x.Nazwa, Tr("Znowu otwiera się w oknie Orbita"), Tr("Cofnij"), () => { Zmien(true); Zrobione(x.Nazwa, Tr("Znowu w zwykłym oknie")); });
        }
        List<(string k, bool otw, Rzecz r, string n)> DoDodania() => dziala.SelectMany(q => q.Value.Select(h => (k: Win.KluczOkna(h).ToLowerInvariant(), otw: true))).Concat(Wszystko.Where(r => r.Program && !U.Usuniete.Contains(r.Id)).Select(r => (k: KluczPrzed(r), otw: false))).Where(q => q.k != "" && !U.Wolne.Contains(q.k)).GroupBy(q => q.k).Select(q => (k: q.Key, otw: q.Any(z => z.otw), r: RzeczKlucza(q.Key), n: NazwaKlucza(q.Key))).OrderByDescending(q => q.otw).ThenBy(q => q.n, StringComparer.CurrentCultureIgnoreCase).ToList();
        // dodawanie bez uruchamiania programu; otwarte teraz stoją pierwsze
        void RysujDodawanieOkna()
        {
            const double Rz = 72; const string Pyta = "Który program ma mieć zwykłe okno?", Opis = "Kliknij „Dodaj” przy programie. Otwarte teraz są na górze."; SprawdzDziala(); var wsz = DoDodania(); if (WElipsie)
            {
                var w = new OknoElipsy(this); w.Tytul(Tr(Pyta), Tr(Opis)); var l = wsz; var li = new ListaElipsy(w, U.RuchStoi, -0.68, 0.6, 1, -0.7, 0.7, 56, 10) { Pusto = Tr("Nie ma takiego programu"), Wiersz = WierszOkna(w, Tr("Dodaj"), "o-dodaj", i => (l[i].k, l[i].r, l[i].n, l[i].otw ? Tr("działa teraz") : ""), i => DodajZwykle(l[i].k, l[i].n)) }; void Lista1() { l = wsz.Where(q => szukaO == "" || Ma(q.n, szukaO)).ToList(); li.Ile = l.Count; li.Rysuj(); }
                double sp = w.X(400), dl = sp + w.Cala((Tr("Wyżej"), null, false, 0, null), (Tr("Niżej"), null, false, 0, null), (Tr("Wróć"), null, true, 0, null)) + w.Odstep, x0 = -dl / 2; var pole = w.Szukaj(x0 + sp / 2, sp, szukaO, t => { szukaO = t; li.Od = 0; Lista1(); }, "Szukaj po nazwie", 0.725); var rz = w.Rzad(0.725, x0 + sp + w.Odstep, (Tr("Wyżej"), null, false, 0, () => li.Przesun(1 - li.Naraz)), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1)), (Tr("Wróć"), null, true, 0, RysujZwykleOkna)); li.Mozna = (a, b) => { rz[0].Czynny(a); rz[1].Czynny(b); }; Lista1(); pole.Loaded += (s, e) => { pole.Focus(); pole.CaretIndex = pole.Text.Length; }; return;
            }
            PanelSieci(OkW, OkH, Tr(Pyta), Tr(Opis), Kolo.Rysunek("u-okna"), RysujZwykleOkna, out var Na, OkWys); var (linia, x) = PoleSzukania("Szukaj po nazwie"); linia.Width = 400; linia.Height = 52; linia.CornerRadius = new CornerRadius(26); x.Text = szukaO; Na(linia, 48, OkH - 82, false); var pole1 = new Canvas(); Na(pole1, 48, 146, false);
            void Lista()
            {
                pole1.Children.Clear(); var l = wsz.Where(q => szukaO == "" || Ma(q.n, szukaO)).ToList(); if (l.Count == 0) { pole1.Children.Add(NapisOkna(Tr("Nie ma takiego programu"), 20, false, Kolo.Szary, 0)); return; }
                pole1.Children.Add(new Spis(l.Count, Rz, OkW - 96, Math.Min(8 * Rz, l.Count * Rz), 0, i => { var q = l[i]; var b = LadB(Tr("Dodaj"), "o-dodaj", () => DodajZwykle(q.k, q.n), true, 46, 16.5); AutomationProperties.SetName(b, Tr("Dodaj") + ": " + q.n); return PasekOkna(q.k, q.r, q.n, q.otw ? Tr("działa teraz") : "", b); }, 2.9));
            }
            x.TextChanged += (s, e) => { szukaO = x.Text.Trim(); Lista(); }; Lista(); x.Focus(); x.CaretIndex = x.Text.Length;
        }
        void DodajZwykle(string k, string n)
        {
            ZapamietajZwykle(k, true); foreach (var h in dziala.SelectMany(q => q.Value).Where(h => Win.KluczOkna(h).Equals(k, StringComparison.OrdinalIgnoreCase)).ToList()) { if (Przypiety(h)) OdepnijOkno(h); PrzO(h)?.Oddaj(h); } Dzwiek.Graj("odlozenie"); wybraneO = k; miejsceO = 0; RysujZwykleOkna(); Zrobione(n, Tr("Zawsze w zwykłym oknie"));
        }
    }
}
