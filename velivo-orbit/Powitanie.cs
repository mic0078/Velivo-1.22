using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🪐 powitanie, trzy do wyboru (właściciel 2026-12-23): planety wlatujące na orbity, wschód światła wokół planety, krąg z widma dźwięku startu (także własnego).
    // Zgrane z dźwiękiem „start”. W tym czasie program czyta pulpit, więc nikt na nie nie czeka; kliknięcie albo klawisz pomija
    sealed class ObrazPowitania : FrameworkElement
    {
        readonly int ktore; readonly System.Diagnostics.Stopwatch czas = System.Diagnostics.Stopwatch.StartNew(); readonly double[][] widmo; readonly Brush kula = Kolo.Kula(); readonly Pen brzeg = new Pen(Kolo.Linia, 1.5); internal double T = -1;   // T >= 0 - ustalona chwila (podgląd)
        static readonly uint[] Barwy = { 0xFF8FB4FF, 0xFFFF8F6B, 0xFF5FE3C0, 0xFFFFD36B, 0xFFB5A6FF, 0xFFFF8098, 0xFF5FE3C0, 0xFF8FB4FF };
        internal ObrazPowitania(int ktore) { this.ktore = ktore; if (ktore == 2) widmo = Dzwiek.Widmo("start", 48, 80); IsHitTestVisible = false; Loaded += (s, e) => CompositionTarget.Rendering += Klatka; Unloaded += (s, e) => CompositionTarget.Rendering -= Klatka; }
        readonly System.Collections.Generic.Dictionary<uint, Brush> planety = new System.Collections.Generic.Dictionary<uint, Brush>();
        void Klatka(object s, EventArgs e) => InvalidateVisual();

        static double Cz(double t, double od, double ile) => Math.Max(0, Math.Min(1, (t - od) / ile));
        static double Mk(double v) => 1 - Math.Pow(1 - v, 3); static double Mk4(double v) => 1 - Math.Pow(1 - v, 4); static double Odbicie(double v) { double u = v - 1; return 1 + 2.4 * u * u * u + 1.4 * u * u; }

        protected override void OnRender(DrawingContext d)
        {
            double t = T >= 0 ? T : czas.Elapsed.TotalSeconds, W = ActualWidth, H = ActualHeight, M = Math.Min(W, H); var c = new Point(W / 2, H / 2);
            void Kropka(uint b, double x, double y, double r, double a) { if (r <= 0 || a <= 0) return; d.PushOpacity(a); if (!planety.TryGetValue(b, out var p)) planety[b] = p = Kolo.Planeta(PanelWindows.Barwa(b)); d.DrawEllipse(Kolo.KulaCien, null, new Point(x, y + r * 0.22), r * 1.35, r * 1.35); d.DrawEllipse(p, null, new Point(x, y), r, r); d.Pop(); }
            void Kula(double r, double a) { if (r < 1) return; d.PushOpacity(a); d.DrawEllipse(Kolo.KulaCien, null, new Point(c.X, c.Y + r * 0.08), r * 1.2, r * 1.2); d.DrawEllipse(kula, brzeg, c, r, r); d.Pop(); }
            void Nazwa(double a, double p) { if (a <= 0) return; var f = new FormattedText("Velivo Orbit", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), p, Kolo.Napis, VisualTreeHelper.GetDpi(this).PixelsPerDip); d.PushOpacity(a); d.DrawText(f, new Point(c.X - f.Width / 2, c.Y - f.Height / 2)); d.Pop(); }
            Pen Kreska(uint b, double g) => new Pen(PanelWindows.Barwa(b), g) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            if (ktore == 0)
            {
                var ra = new[] { 0.27, 0.39 }; for (int i = 0; i < 2; i++) { double r = M * ra[i] * (0.35 + 0.65 * Mk(Cz(t, 0.25 + i * 0.2, 1.1))); d.PushOpacity(Cz(t, 0.25 + i * 0.2, 0.7)); d.DrawEllipse(null, new Pen(Kolo.Orbita1, 2), c, r, r); d.Pop(); }
                for (int i = 0; i < 8; i++) { double od = 0.3 + i * 0.095, r = M * ra[i % 2] * Mk(Cz(t, od, 1)), a = (i * 45 - 230 + 244 * Mk4(Cz(t, od, 2.3 - i * 0.06))) * Math.PI / 180; Kropka(Barwy[i], c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a), M * (0.034 + 0.011 * (i * 5 % 4)) / 2, Cz(t, od, 0.26)); }
                Kula(M * 0.18 * (0.12 + 0.88 * Odbicie(Cz(t, 0.06, 1.05))), Cz(t, 0.06, 0.4)); Nazwa(Cz(t, 0.85, 0.5), M * 0.05);
            }
            else if (ktore == 1)
            {
                double R = M * 0.27 * (1.25 - 0.25 * Mk(Cz(t, 0, 1.6))), s = R + M * 0.017, e = Mk(Cz(t, 0.25, 1.35)); Kula(R, Cz(t, 0, 0.7)); Point Na(double u) { double a = Math.PI * (0.5 + u); return new Point(c.X + s * Math.Cos(a), c.Y + s * Math.Sin(a)); }
                const int N = 70; for (int z = -1; z <= 1; z += 2) for (int i = 0; i < N && (i + 1) / (double)N <= e + 0.001; i++) { double u = i / (double)N; d.PushOpacity(0.25 + 0.75 * u); d.DrawLine(Kreska(new[] { Barwy[1], Barwy[3], Barwy[2], Barwy[0] }[Math.Min(3, (int)(u * 4))], M * (0.004 + 0.0125 * Math.Sin(Math.PI * u))), Na(z * u), Na(z * (i + 1) / (double)N)); d.Pop(); }
                double b = Cz(t, 1.45, 0.9); if (b > 0 && b < 1)
                {
                    double r = M * 0.21 * Math.Sin(Math.PI * Math.Sqrt(b)); var g = new RadialGradientBrush(); g.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, Kolo.Jasny ? (byte)255 : (byte)244, Kolo.Jasny ? (byte)255 : (byte)220), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(Kolo.Jasny ? (byte)140 : (byte)102, 255, 195, 120), 0.3)); g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 190, 120), 1)); d.DrawEllipse(g, null, new Point(c.X, c.Y - s), r, r);
                }
                for (int i = 0; i < 8; i++) { double q = Mk(Cz(t, 1.5 + i * 0.05, 0.8)), a = Math.PI * (-0.5 + (i - 3.5) / 4), r = s + M * 0.086 * q; Kropka(Barwy[i], c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a), M * 0.018 * q, q); }
                Nazwa(Cz(t, 0.95, 0.55), M * 0.061);
            }
            else
            {
                var f = widmo[Math.Min(widmo.Length - 1, (int)Math.Round(t * 30))]; double r = M * 0.235, cich = Cz(t, 2.05, 0.45), s = 1 - cich, w = Mk(Cz(t, 0.05, 0.6)), sr = 0; foreach (var v in f) sr += v / f.Length; const int N = 96;
                for (int i = 0; i < N; i++) { int j = i < N / 2 ? i : N - 1 - i; double v = f[j] * s, a = 2 * Math.PI * (i + 0.5) / N - Math.PI / 2, h = M * (0.0055 + 0.2 * Math.Pow(v, 1.5)); d.PushOpacity(w * (0.45 + 0.55 * Math.Min(1, v * 2 + cich))); d.DrawLine(Kreska(new[] { Barwy[4], Barwy[0], Barwy[2], Barwy[3] }[j * 4 / (N / 2)], M * 0.0097), new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)), new Point(c.X + (r + h) * Math.Cos(a), c.Y + (r + h) * Math.Sin(a))); d.Pop(); }
                Kula((r - M * 0.0195) * (0.5 + 0.5 * Mk(Cz(t, 0.05, 0.8))) * (1 + 0.1 * (sr - 0.3) * s), w); Nazwa(Cz(t, 0.8, 0.5), M * 0.058);
            }
        }
    }

    sealed partial class Okno
    {
        Grid powitanie; Action pominPowitanie; internal static readonly string[] Powitania = { "planety", "wschód", "dźwięk", "bez" };
        void Powitanie()
        {
            if (!Anim || U.Powitanie > 2 || powitanie != null) return; var g = (Grid)pole.Parent; var c = powitanie = new Grid(); Z(c, Panel.BackgroundProperty, "Tapeta"); c.Children.Add(new ObrazPowitania(U.Powitanie)); Grid.SetRowSpan(c, 3); g.Children.Add(c);
            var ko = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) }; void Koniec()
            {
                if (powitanie == null) return; powitanie = null; ko.Stop(); c.IsHitTestVisible = false; gdzie.Clear(); Rysuj(null, true); var z = new DoubleAnimation(0, TimeSpan.FromMilliseconds(480)); z.Completed += (s, e) => g.Children.Remove(c); c.BeginAnimation(OpacityProperty, z);
            }
            ko.Tick += (s, e) => Koniec(); c.MouseDown += (s, e) => { e.Handled = true; Koniec(); }; pominPowitanie = Koniec; ko.Start();
        }
        // nauka dopiero wtedy, gdy powitanie zejdzie z ekranu
        void PoPowitaniu(Action a) { if (powitanie == null) { a(); return; } var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; t.Tick += (s, e) => { if (powitanie != null) return; t.Stop(); a(); }; t.Start(); }
    }
}
