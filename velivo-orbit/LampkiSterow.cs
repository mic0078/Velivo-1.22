using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚥 mały kokpit w Sterach (właściciel 2026-12-25, wybór „Planety i lampki”): procesor, dyski z literkami i sieć - widać je także pod programem. Dziesięć kroków na sekundę i tylko mały kawałek ekranu
    sealed class LampkiSterow : FrameworkElement
    {
        const double H = 44, DyskW = 23, CpuW = 42, SiecW = 36; internal const int NajwiecejDyskow = 6;
        readonly List<string> dyski; readonly bool cpu, siec; readonly DrawingVisual ruch = new DrawingVisual(), napis = new DrawingVisual(); double v, a, b; int liczba = -2; string slad; bool zna; readonly System.Windows.Controls.ToolTip dymek = Listwa.Dymek(""); int dymekOd, klik;
        internal LampkiSterow(List<string> co)
        {
            cpu = co.Contains("cpu"); siec = co.Contains("siec"); dyski = co.Where(x => x.StartsWith("d:", StringComparison.Ordinal)).Select(x => x.Substring(2)).Take(NajwiecejDyskow).ToList(); Width = 14 + (cpu ? CpuW : 0) + dyski.Count * DyskW + (siec ? SiecW : 0); Height = H; VerticalAlignment = VerticalAlignment.Center; Margin = new Thickness(0, 0, 8, 0); Cursor = System.Windows.Input.Cursors.Hand; AddVisualChild(ruch); AddVisualChild(napis);
            System.Windows.Automation.AutomationProperties.SetName(this, Tr("Lampki kokpitu")); dymek.PlacementTarget = this; ToolTip = dymek; dymek.Opened += (s, e) => Dopisz(); MouseLeave += (s, e) => { klik = 0; dymek.IsOpen = false; };
        }
        // liczby słowami tuż nad lampkami, na bieżąco (właściciel 2026-12-24, film: napis był u góry ekranu, zasłaniał planety i stał w miejscu)
        void Dopisz() { dymekOd = Environment.TickCount; ((System.Windows.Controls.TextBlock)dymek.Content).Text = Slowami(); }
        internal void PokazIle() { klik = Environment.TickCount | 1; dymek.IsOpen = true; }
        internal int Co => (cpu ? Pomiary.Procesor : 0) | (siec ? Pomiary.Siec : 0) | (dyski.Count > 0 ? Pomiary.Dyski : 0);
        protected override int VisualChildrenCount => 2; protected override Visual GetVisualChild(int i) => i == 0 ? ruch : napis;
        protected override Size MeasureOverride(Size s) => new Size(Width, Height);
        double Dx => 7 + (cpu ? CpuW : 0);
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(Kolo.TloPola, new Pen(Kolo.Linia, 1), new Rect(0.5, 0.5, Width - 1, H - 1), 21, 21); if (cpu) d.DrawGeometry(null, Wskaznik.Kreska(Kolo.Tor, 3), Wskaznik.Luk(new Point(7 + CpuW / 2 - 1, 22), 15.5, 1));
            for (int i = 0; i < dyski.Count; i++) Wskaznik.Napis(d, dyski[i], 13, Kolo.Napis, Dx + (i + 0.5) * DyskW, 14.5);
        }
        internal void Krok(double t, double dt)
        {
            double Do(double jest, double ma, double s) => dt <= 0 || !zna ? ma : jest + (ma - jest) * Math.Min(1, dt * s); if (Pomiary.Cpu >= 0) v = Do(v, Pomiary.Cpu, 5); a = Do(a, Pomiary.Pobiera, 6); b = Do(b, Pomiary.Wysyla, 6); zna = true; int teraz = Environment.TickCount; if (dymek.IsOpen) { if (klik != 0 && unchecked(teraz - klik) > 6000) { klik = 0; dymek.IsOpen = false; } else if (unchecked(teraz - dymekOd) > 450) Dopisz(); }
            double M(int kiedy) { double ms = unchecked(teraz - kiedy); return ms < 0 || ms > 60000 ? 0 : dt <= 0 ? (ms < 1200 ? 1 : 0) : Math.Exp(-Math.Max(0, ms - 90) / 120); } var sw = dyski.Select(l => { var x = Pomiary.Lista.FirstOrDefault(y => y.L == l); double r = x == null ? 0 : M(x.Odczyt), w = x == null ? 0 : M(x.Zapis); return (moc: Math.Round(Math.Max(r, w) * 16) / 16, zapis: w > r); }).ToList();
            double Moc(double mb) => mb < 0.002 ? 0.16 : Math.Min(1, 0.4 + Math.Sqrt(mb) * 0.25) * (dt <= 0 ? 1 : 0.72 + 0.28 * Math.Sin(t * 13)); double ma = Math.Round(Moc(a) * 16) / 16, mb1 = Math.Round(Moc(b) * 16) / 16;
            var n = (int)Math.Round(v) + "|" + string.Join(",", sw) + "|" + ma + "|" + mb1; if (n == slad) return; slad = n; Brush z = PanelWindows.Barwa(0xFF5FE3C0), p = PanelWindows.Barwa(0xFFFF8F6B);
            using (var d = ruch.RenderOpen())
            {
                if (cpu) { var c = new Point(7 + CpuW / 2 - 1, 22); d.DrawGeometry(null, Wskaznik.Kreska(v > 85 ? PanelWindows.Barwa(0xFFFF6B81) : z, 3), Wskaznik.Luk(c, 15.5, v / 100)); }
                for (int i = 0; i < sw.Count; i++) { var c = new Point(Dx + (i + 0.5) * DyskW, 31.5); var k = sw[i].zapis ? p : z; if (sw[i].moc > 0) Wskaznik.Swiatlo(d, k, c, 10, sw[i].moc); d.DrawEllipse(sw[i].moc > 0.08 ? Wskaznik.Przy(k, 0.35 + 0.65 * sw[i].moc) : Kolo.Tor, null, c, 4.3, 4.3); }
                if (siec) { double x = Dx + dyski.Count * DyskW + SiecW / 2 - 1; d.DrawGeometry(null, Wskaznik.Kreska(Wskaznik.Przy(z, ma), 2.4), Geometry.Parse(FormattableString.Invariant($"M{x - 7},13 V30 M{x - 11.5},25.5 L{x - 7},30 L{x - 2.5},25.5"))); d.DrawGeometry(null, Wskaznik.Kreska(Wskaznik.Przy(p, mb1), 2.4), Geometry.Parse(FormattableString.Invariant($"M{x + 7},31 V14 M{x + 2.5},18.5 L{x + 7},14 L{x + 11.5},18.5"))); }
            }
            int l1 = Pomiary.Cpu < 0 ? -1 : (int)Math.Round(v); if (!cpu || l1 == liczba) return; liczba = l1; using (var d = napis.RenderOpen()) Wskaznik.Napis(d, l1 < 0 ? "–" : l1.ToString(), 12.5, Kolo.Napis, 7 + CpuW / 2 - 1, 21.5, 22);
        }
        // to samo słowami
        internal string Slowami()
        {
            var l = new List<string>(); if (cpu && Pomiary.Cpu >= 0) l.Add(Tr("Procesor") + " " + Math.Round(Pomiary.Cpu) + "%"); if (siec) l.Add(Tr("Sieć: pobiera ") + Predkosc(Pomiary.Pobiera) + Tr(", wysyła ") + Predkosc(Pomiary.Wysyla)); int t = Environment.TickCount; var d = dyski.Where(x => Pomiary.Lista.Any(y => y.L == x && (unchecked(t - y.Odczyt) < 2000 || unchecked(t - y.Zapis) < 2000))).ToList(); if (dyski.Count > 0) l.Add(d.Count == 0 ? Tr("Dyski odpoczywają") : Tr("Pracuje dysk ") + string.Join(", ", d.Select(x => x + ":"))); return string.Join("\n", l);
        }
        static string Predkosc(double mb) => mb < 1 ? Math.Round(Math.Max(0, mb) * 1024) + " kB/s" : Wskaznik.Ile(mb) + " MB/s";
    }

    sealed partial class Okno
    {
        System.Windows.Threading.DispatcherTimer lampkiZ; double lampkiPoprz;
        internal bool LampkiWlaczone => U.Lampki ?? U.Kokpit > 0;
        // te same wskaźniki, które widać w wybranym kokpicie
        internal List<string> LampkiCo() => !LampkiWlaczone ? new List<string>() : WszystkieWskazniki().Where(x => (x == "cpu" || x == "siec" || x.StartsWith("d:", StringComparison.Ordinal)) && (U.Kokpit == 0 || WidacWskaznik(x))).ToList();
        IEnumerable<LampkiSterow> WidoczneLampki() { if (zamyka || naPulpicieW) yield break; if (dolny.Lampki is LampkiSterow d && d.IsVisible && WidacKosmos) yield return d; if (listwa?.Lampki is LampkiSterow l && l.IsVisible) yield return l; }
        internal void PokazLampki() { dolny.Odswiez(); listwa?.OdswiezPasek(); RuszKokpit(); }
        internal void RuszLampki(bool jest)
        {
            if (!jest) { lampkiZ?.Stop(); return; } if (lampkiZ == null) { lampkiZ = new System.Windows.Threading.DispatcherTimer(); lampkiZ.Tick += Dziennik.Pewnie(() => { var l = WidoczneLampki().ToList(); if (l.Count == 0) { RuszKokpit(); return; } double t = kokpitCzas.Elapsed.TotalSeconds, dt = KokpitStoi ? 0 : Math.Min(0.3, t - lampkiPoprz); lampkiPoprz = t; foreach (var x in l) x.Krok(t, dt); }); }
            var co = TimeSpan.FromMilliseconds(KokpitStoi ? 1000 : 100); if (lampkiZ.Interval != co) lampkiZ.Interval = co; if (!lampkiZ.IsEnabled) lampkiZ.Start();
        }
    }
}
