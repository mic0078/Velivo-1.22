using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚥 mały kokpit w Sterach (właściciel 2026-12-25, wybór „Planety i lampki”): procesor, dyski z literkami i sieć, a na życzenie także pamięć i grafika - widać je także pod programem. Dziesięć kroków na sekundę i tylko mały kawałek ekranu
    sealed class LampkiSterow : FrameworkElement
    {
        const double H = 44, DyskW = 23, CpuW = 42, SiecW = 36; internal const int NajwiecejDyskow = 6;
        readonly List<string> dyski, luki; readonly bool siec; readonly DrawingVisual ruch = new DrawingVisual(), napis = new DrawingVisual(); double a, b; readonly double[] v; readonly int[] liczba; string slad; bool zna; readonly System.Windows.Controls.ToolTip dymek = Listwa.Dymek(""); int dymekOd, klik;
        internal LampkiSterow(List<string> co)
        {
            luki = co.Where(Luk).ToList(); v = new double[luki.Count]; liczba = luki.Select(x => -2).ToArray(); siec = co.Contains("siec"); dyski = co.Where(x => x.StartsWith("d:", StringComparison.Ordinal)).Select(x => x.Substring(2)).Take(NajwiecejDyskow).ToList(); Width = 14 + luki.Count * CpuW + dyski.Count * DyskW + (siec ? SiecW : 0); Height = H; VerticalAlignment = VerticalAlignment.Center; Margin = new Thickness(0, 0, 8, 0); Cursor = System.Windows.Input.Cursors.Hand; AddVisualChild(ruch); AddVisualChild(napis);
            System.Windows.Automation.AutomationProperties.SetName(this, Tr("Lampki kokpitu")); dymek.PlacementTarget = this; ToolTip = dymek; dymek.Opened += (s, e) => Dopisz(); MouseLeave += (s, e) => { klik = 0; dymek.IsOpen = false; };
        }
        // liczby słowami tuż nad lampkami, na bieżąco (właściciel 2026-12-24, film: napis był u góry ekranu, zasłaniał planety i stał w miejscu)
        void Dopisz() { dymekOd = Environment.TickCount; ((System.Windows.Controls.TextBlock)dymek.Content).Text = Slowami(); }
        internal void PokazIle() { klik = Environment.TickCount | 1; dymek.IsOpen = true; }
        internal string DyskPod(double x) { int i = (int)Math.Floor((x - Dx) / DyskW); return i >= 0 && i < dyski.Count ? dyski[i] : null; }   // litera albo jej lampka
        internal static bool Luk(string id) => id == "cpu" || id == "ram" || id == "gpu";
        internal int Co => (luki.Contains("cpu") ? Pomiary.Procesor : 0) | (luki.Contains("ram") ? Pomiary.Pamiec : 0) | (luki.Contains("gpu") ? Pomiary.Grafika : 0) | (siec ? Pomiary.Siec : 0) | (dyski.Count > 0 ? Pomiary.Dyski : 0);
        protected override int VisualChildrenCount => 2; protected override Visual GetVisualChild(int i) => i == 0 ? ruch : napis;
        protected override Size MeasureOverride(Size s) => new Size(Width, Height);
        double Dx => 7 + luki.Count * CpuW; static Point Srodek(int i) => new Point(7 + (i + 0.5) * CpuW - 1, 22);
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(Kolo.TloPola, new Pen(Kolo.Linia, 1), new Rect(0.5, 0.5, Width - 1, H - 1), 21, 21); for (int i = 0; i < luki.Count; i++) { d.DrawGeometry(null, Wskaznik.Kreska(Kolo.Tor, 3), Wskaznik.Luk(Srodek(i), 15.5, 1)); if (luki.Count > 1 || luki[0] != "cpu") Wskaznik.Napis(d, luki[i].ToUpperInvariant(), 8, Kolo.Szary, Srodek(i).X, 36.5); }
            for (int i = 0; i < dyski.Count; i++) Wskaznik.Napis(d, dyski[i], 13, Kolo.Napis, Dx + (i + 0.5) * DyskW, 14.5);
        }
        internal void Krok(double t, double dt)
        {
            double Do(double jest, double ma, double s) => dt <= 0 || !zna ? ma : jest + (ma - jest) * Math.Min(1, dt * s); for (int i = 0; i < v.Length; i++) if (Wskaznik.Wartosc(luki[i]) >= 0) v[i] = Do(v[i], Wskaznik.Wartosc(luki[i]), 5); a = Do(a, Pomiary.Pobiera, 6); b = Do(b, Pomiary.Wysyla, 6); zna = true; int teraz = Environment.TickCount; if (dymek.IsOpen) { if (klik != 0 && unchecked(teraz - klik) > 6000) { klik = 0; dymek.IsOpen = false; } else if (unchecked(teraz - dymekOd) > 450) Dopisz(); }
            double M(int kiedy) { double ms = unchecked(teraz - kiedy); return ms < 0 || ms > 60000 ? 0 : dt <= 0 ? (ms < 1200 ? 1 : 0) : Math.Exp(-Math.Max(0, ms - 90) / 120); } var sw = dyski.Select(l => { var x = Pomiary.Lista.FirstOrDefault(y => y.L == l); double r = x == null ? 0 : M(x.Odczyt), w = x == null ? 0 : M(x.Zapis); return (moc: Math.Round(Math.Max(r, w) * 16) / 16, zapis: w > r); }).ToList();
            double Moc(double mb) => mb < 0.002 ? 0.16 : Math.Min(1, 0.4 + Math.Sqrt(mb) * 0.25) * (dt <= 0 ? 1 : 0.72 + 0.28 * Math.Sin(t * 13)); double ma = Math.Round(Moc(a) * 16) / 16, mb1 = Math.Round(Moc(b) * 16) / 16;
            var n = string.Join(",", v.Select(x => (int)Math.Round(x))) + "|" + string.Join(",", sw) + "|" + ma + "|" + mb1; if (n == slad) return; slad = n; Brush z = PanelWindows.Barwa(0xFF5FE3C0), p = PanelWindows.Barwa(0xFFFF8F6B);
            using (var d = ruch.RenderOpen())
            {
                for (int i = 0; i < v.Length; i++) d.DrawGeometry(null, Wskaznik.Kreska(PanelWindows.Barwa(v[i] > 85 ? 0xFFFF6B81 : Wskaznik.Barwa(luki[i])), 3), Wskaznik.Luk(Srodek(i), 15.5, v[i] / 100));
                for (int i = 0; i < sw.Count; i++) { var c = new Point(Dx + (i + 0.5) * DyskW, 31.5); var k = sw[i].zapis ? p : z; if (sw[i].moc > 0) Wskaznik.Swiatlo(d, k, c, 10, sw[i].moc); d.DrawEllipse(sw[i].moc > 0.08 ? Wskaznik.Przy(k, 0.35 + 0.65 * sw[i].moc) : Kolo.Tor, null, c, 4.3, 4.3); }
                if (siec) { double x = Dx + dyski.Count * DyskW + SiecW / 2 - 1; d.DrawGeometry(null, Wskaznik.Kreska(Wskaznik.Przy(z, ma), 2.4), Geometry.Parse(FormattableString.Invariant($"M{x - 7},13 V30 M{x - 11.5},25.5 L{x - 7},30 L{x - 2.5},25.5"))); d.DrawGeometry(null, Wskaznik.Kreska(Wskaznik.Przy(p, mb1), 2.4), Geometry.Parse(FormattableString.Invariant($"M{x + 7},31 V14 M{x + 2.5},18.5 L{x + 7},14 L{x + 11.5},18.5"))); }
            }
            var l1 = luki.Select((x, k) => Wskaznik.Wartosc(x) < 0 ? -1 : (int)Math.Round(v[k])).ToArray(); if (l1.SequenceEqual(liczba)) return; l1.CopyTo(liczba, 0); using (var d = napis.RenderOpen()) for (int i = 0; i < l1.Length; i++) Wskaznik.Napis(d, l1[i] < 0 ? "–" : l1[i].ToString(), 12.5, Kolo.Napis, Srodek(i).X, 21.5, 24);
        }
        // to samo słowami
        internal string Slowami()
        {
            var l = new List<string>(); foreach (var x in luki) if (Wskaznik.Wartosc(x) >= 0) l.Add(Wskaznik.Nazwa(x) + " " + Math.Round(Wskaznik.Wartosc(x)) + "%"); if (siec) l.Add(Tr("Sieć: pobiera ") + Predkosc(Pomiary.Pobiera) + Tr(", wysyła ") + Predkosc(Pomiary.Wysyla)); int t = Environment.TickCount; var d = dyski.Where(x => Pomiary.Lista.Any(y => y.L == x && (unchecked(t - y.Odczyt) < 2000 || unchecked(t - y.Zapis) < 2000))).ToList(); if (dyski.Count > 0) l.Add(d.Count == 0 ? Tr("Dyski odpoczywają") : Tr("Pracuje dysk ") + string.Join(", ", d.Select(x => x + ":"))); if (dyski.Count > 0) l.Add(Tr("Kliknij literę: otwórz dysk")); l.Add(Tr("Prawy przycisk: wybierz lampki")); return string.Join("\n", l);
        }
        static string Predkosc(double mb) => mb < 1 ? Math.Round(Math.Max(0, mb) * 1024) + " kB/s" : Wskaznik.Ile(mb) + " MB/s";
    }

    sealed partial class Okno
    {
        System.Windows.Threading.DispatcherTimer lampkiZ; double lampkiPoprz;
        internal bool LampkiWlaczone => U.Lampki ?? U.Kokpit > 0;
        // każdą lampkę włącza się osobno, bez względu na to, czy ten sam wskaźnik jest w kokpicie (właściciel 2026-12-25)
        List<string> WszystkieLampki() => WszystkieWskazniki().Where(x => LampkiSterow.Luk(x) || x == "siec" || x.StartsWith("d:", StringComparison.Ordinal)).OrderBy(x => x == "cpu" ? 0 : 1).ToList();
        List<string> UkryteL => U.LampkiUkryte ?? (U.LampkiUkryte = Uklad.LampkiNaStart.ToList());
        internal List<string> LampkiCo() => !LampkiWlaczone ? new List<string>() : WszystkieLampki().Where(x => !UkryteL.Contains(x)).ToList();
        void JakNaPoczatku() { UkryteL.Clear(); UkryteL.AddRange(Uklad.LampkiNaStart); }
        void WlaczLampki(bool tak) { U.Lampki = tak; if (tak && WszystkieLampki().All(UkryteL.Contains)) JakNaPoczatku(); Zapisz(); PokazLampki(); }
        void PrzelaczLampke(string id)
        {
            bool jest = LampkiCo().Contains(id); if (jest) { UkryteL.Add(id); if (LampkiCo().Count == 0) { JakNaPoczatku(); U.Lampki = false; } }
            else { if (id.StartsWith("d:", StringComparison.Ordinal) && LampkiCo().Count(x => x.StartsWith("d:", StringComparison.Ordinal)) >= LampkiSterow.NajwiecejDyskow) { Powiedz(Tr("Na pasku mieści się sześć dysków. Najpierw schowaj któryś z nich")); return; } if (!LampkiWlaczone) { UkryteL.Clear(); UkryteL.AddRange(WszystkieLampki()); U.Lampki = true; } UkryteL.RemoveAll(x => x == id); }
            Zapisz(); PokazLampki();
        }
        internal void MenuLampek()
        {
            var l = WszystkieLampki(); var sa = LampkiCo(); var p = new List<(string, ImageSource, Action)> { (Tr(sa.Count > 0 ? "Schowaj wszystkie" : "Pokaż lampki"), Kolo.Rysunek(sa.Count > 0 ? "ruch-stoj" : "ruch-graj"), () => { WlaczLampki(sa.Count == 0); MenuLampek(); }) };
            p.AddRange(l.Select(id => (Wskaznik.Nazwa(id).TrimEnd(':') + ": " + Tr(sa.Contains(id) ? "tak" : "nie"), Wskaznik.Obrazek(id), (Action)(() => { PrzelaczLampke(id); MenuLampek(); })))); KragK(Tr("Lampki na pasku"), p);
            int i = -1; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { if (++i == 0 || i > l.Count) continue; bool jest = sa.Contains(l[i - 1]); k.BorderBrush = jest ? Kolo.Mieta : Kolo.Linia; k.Tag = jest ? 3.0 : 1.0; k.BorderThickness = new Thickness(jest ? 3 : 1); if (k.Content is UIElement u) u.Opacity = jest ? 1 : 0.5; }
        }
        IEnumerable<LampkiSterow> WidoczneLampki() { if (zamyka || naPulpicieW) yield break; if (dolny.Lampki is LampkiSterow d && d.IsVisible && WidacKosmos) yield return d; if (listwa?.Lampki is LampkiSterow l && l.IsVisible) yield return l; }
        internal void PokazLampki() { dolny.Odswiez(); listwa?.OdswiezPasek(); RuszKokpit(); }
        internal void RuszLampki(bool jest)
        {
            if (!jest) { lampkiZ?.Stop(); return; } if (lampkiZ == null) { lampkiZ = new System.Windows.Threading.DispatcherTimer(); lampkiZ.Tick += Dziennik.Pewnie(() => { if (!WspolnyTakt || KokpitStoi) KrokLampek(); }); }
            var co = TimeSpan.FromMilliseconds(KokpitStoi ? 1000 : 100); if (lampkiZ.Interval != co) lampkiZ.Interval = co; if (!lampkiZ.IsEnabled) lampkiZ.Start();
        }
        void KrokLampek()
        {
            var l = WidoczneLampki().ToList(); if (l.Count == 0) { RuszKokpit(); return; } double t = kokpitCzas.Elapsed.TotalSeconds, dt = KokpitStoi ? 0 : Math.Min(0.5, t - lampkiPoprz); lampkiPoprz = t; foreach (var x in l) x.Krok(t, dt);
        }
    }
}
