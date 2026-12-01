// Własne kontrolki Echo Sync (WPF, rysowane samemu): strzałka kierunku z animacją pracy, pasek postępu z połyskiem, wykresy procesora / dysku / sieci.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MojSync
{
    static class Rys
    {
        internal static FormattedText Napis(Visual v, string t, double size, Brush b, bool bold = false) =>
            new FormattedText(t ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(S.Czcionka, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, VisualTreeHelper.GetDpi(v).PixelsPerDip);
        // okno widoczne i nie zminimalizowane - inaczej animacje i wykresy nic nie liczą ani nie rysują
        internal static bool Widac(FrameworkElement e) { var w = Window.GetWindow(e); return e.IsVisible && w != null && w.IsVisible && w.WindowState != WindowState.Minimized; }
    }

    // ➜ strzałka kierunku (makieta: gradient fiolet → turkus, „Zmień” w środku); w trakcie pracy płynie po niej błysk i biegną kropki w stronę celu
    sealed class Strzalka : FrameworkElement
    {
        int mode; bool praca, hover; double faza; TimeSpan ost;
        public event Action Klik;
        public Strzalka() { Cursor = Cursors.Hand; Height = 46; ToolTip = "Kliknij, aby zmienić kierunek synchronizacji"; }
        public int Mode { get => mode; set { mode = value; InvalidateVisual(); } }
        public bool Praca
        {
            get => praca;
            set { if (praca == value) return; praca = value; faza = 0; ost = TimeSpan.Zero; if (value) CompositionTarget.Rendering += Klatka; else CompositionTarget.Rendering -= Klatka; InvalidateVisual(); }
        }
        void Klatka(object s, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime; if (t == ost) return;
            double dt = ost == TimeSpan.Zero ? 0 : (t - ost).TotalSeconds; ost = t;
            if (!Rys.Widac(this)) return;
            faza = (faza + dt * 0.75) % 1.0; InvalidateVisual();
        }
        protected override void OnMouseEnter(MouseEventArgs e) { hover = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { hover = false; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (IsEnabled || praca) Klik?.Invoke(); }

        protected override void OnRender(DrawingContext g)
        {
            double w = ActualWidth - 4, h = ActualHeight - 4, x0 = 2, y0 = 2;
            if (w < 30 || h < 12) return;
            double head = Math.Min(h * 0.95, w * 0.26), bt = y0 + h * 0.2, bb = y0 + h * 0.8, my = y0 + h / 2, lx = x0, rx = x0 + w;
            bool lh = mode == 1 || mode == 2, rh = mode == 0 || mode == 2;
            var p = new List<Point>();
            if (lh) { p.Add(new Point(lx, my)); p.Add(new Point(lx + head, y0)); p.Add(new Point(lx + head, bt)); } else p.Add(new Point(lx, bt));
            if (rh) { p.Add(new Point(rx - head, bt)); p.Add(new Point(rx - head, y0)); p.Add(new Point(rx, my)); p.Add(new Point(rx - head, y0 + h)); p.Add(new Point(rx - head, bb)); }
            else { p.Add(new Point(rx, bt)); p.Add(new Point(rx, bb)); }
            if (lh) { p.Add(new Point(lx + head, bb)); p.Add(new Point(lx + head, y0 + h)); } else p.Add(new Point(lx, bb));
            var geo = new StreamGeometry();
            using (var c = geo.Open()) { c.BeginFigure(p[0], true, true); c.PolyLineTo(p.Skip(1).ToList(), true, true); }
            geo.Freeze();
            bool zywa = IsEnabled || praca;
            Color c1 = zywa ? (hover ? Color.FromRgb(0x8B, 0x6B, 0xF0) : S.KAkcent) : Color.FromRgb(70, 66, 100), c2 = zywa ? (hover ? Color.FromRgb(0x5E, 0xEA, 0xD4) : S.KTurkus) : Color.FromRgb(70, 90, 100);
            if (mode == 1) { var t = c1; c1 = c2; c2 = t; }   // kolor płynie w stronę celu
            g.DrawGeometry(new LinearGradientBrush(c1, c2, 0), null, geo);
            if (praca)
            {
                g.PushClip(geo);
                double bw = w * 0.35;
                foreach (bool wPrawo in mode == 2 ? new[] { true, false } : new[] { mode == 0 })
                {
                    double bx = wPrawo ? x0 - bw + faza * (w + bw) : x0 + w - faza * (w + bw);
                    var bl = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(130, 255, 255, 255), 0.5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, new Point(0, 0), new Point(1, 0));
                    g.DrawRectangle(bl, null, new Rect(bx, y0, bw, h));
                    // biegnące kropki - jak przesyłane pliki
                    for (int i = 0; i < 4; i++)
                    {
                        double f = (faza + i / 4.0) % 1.0, px = wPrawo ? x0 + 6 + f * (w - 12) : x0 + w - 6 - f * (w - 12);
                        g.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(90 + 140 * Math.Sin(f * Math.PI)), 255, 255, 255)), null, new Point(px, my), 2.6, 2.6);
                    }
                }
                g.Pop();
            }
            var ft = Rys.Napis(this, praca ? "Pracuję…" : "Zmień", 13, Brushes.White, true);
            g.DrawText(ft, new Point(x0 + (w - ft.Width) / 2, my - ft.Height / 2));
        }
    }

    // pasek postępu: gradient fiolet → turkus, w trakcie pracy przesuwa się po nim połysk
    sealed class Postep : FrameworkElement
    {
        int val; bool anim; double faza; TimeSpan ost;
        public Postep() { Height = 10; }
        public int Value { get => val; set { val = Math.Max(0, Math.Min(1000, value)); InvalidateVisual(); } }
        public bool Animate
        {
            get => anim;
            set { if (anim == value) return; anim = value; ost = TimeSpan.Zero; if (value) CompositionTarget.Rendering += Klatka; else CompositionTarget.Rendering -= Klatka; InvalidateVisual(); }
        }
        void Klatka(object s, EventArgs e)
        {
            var t = ((RenderingEventArgs)e).RenderingTime; if (t == ost) return;
            double dt = ost == TimeSpan.Zero ? 0 : (t - ost).TotalSeconds; ost = t;
            if (!Rys.Widac(this)) return;
            faza = (faza + dt * 0.6) % 1.0; InvalidateVisual();
        }
        protected override void OnRender(DrawingContext g)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 4) return;
            var r = h / 2;
            g.DrawRoundedRectangle(S.Przycisk, null, new Rect(0, 0, w, h), r, r);
            double fw = w * val / 1000.0;
            if (fw >= 2)
            {
                var rc = new Rect(0, 0, fw, h);
                g.PushClip(new RectangleGeometry(rc, r, r));
                g.DrawRectangle(new LinearGradientBrush(S.KAkcent, S.KTurkus, 0), null, rc);
                if (anim)
                {
                    double x = -80 + faza * (fw + 80);
                    g.DrawRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(110, 255, 255, 255), 0.5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, new Point(0, 0), new Point(1, 0)), null, new Rect(x, 0, 80, h));
                }
                g.Pop();
            }
        }
    }

    // ---------- małe wykresy pracy komputera (jak w Menedżerze zadań): procesor, dysk (odczyt/zapis), sieć (pobieranie/wysyłanie)
    // Lekkie: liczniki wydajności Windows, odczyt co sekundę; przy oknie schowanym (ikona przy zegarze) nic nie liczą ani nie rysują.
    public enum RodzajWykresu { Procesor, Dysk, Siec }

    sealed class Wykres : FrameworkElement, IDisposable
    {
        readonly RodzajWykresu rodzaj;
        readonly float[] a = new float[60], b = new float[60];   // ostatnie 60 sekund: seria główna i druga (zapis / wysyłanie)
        int pos; string opis = "";
        System.Diagnostics.PerformanceCounter l1, l2;
        readonly List<System.Diagnostics.PerformanceCounter> netIn = new List<System.Diagnostics.PerformanceCounter>(), netOut = new List<System.Diagnostics.PerformanceCounter>();
        DateTime netSpis;
        readonly DispatcherTimer tik = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        static readonly Brush kA = K(0xC4, 0xB5, 0xFD), kDA = K(0x86, 0xEF, 0xAC), kDB = K(0xFC, 0xD3, 0x4D), kSA = K(0x9C, 0xC3, 0xFF), kSB = K(0xF9, 0xA8, 0xD4), Ramka = K(0x2E, 0xFF, 0xFF, 0xFF);
        static Brush K(byte r, byte g, byte bb) { var x = new SolidColorBrush(Color.FromRgb(r, g, bb)); x.Freeze(); return x; }
        static Brush K(byte al, byte r, byte g, byte bb) { var x = new SolidColorBrush(Color.FromArgb(al, r, g, bb)); x.Freeze(); return x; }

        public Wykres(RodzajWykresu r)
        {
            rodzaj = r; Height = 54; Margin = new Thickness(3, 0, 3, 0);
            ToolTip = r == RodzajWykresu.Procesor ? "Użycie procesora – ostatnie 60 sekund"
                : r == RodzajWykresu.Dysk ? "Dyski: odczyt (zielony) i zapis (żółty) – ostatnie 60 sekund"
                : "Sieć: pobieranie (niebieski) i wysyłanie (różowy) – ostatnie 60 sekund";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {   // tworzenie liczników potrafi trwać sekundę - nie w wątku okna
                try
                {
                    if (r == RodzajWykresu.Procesor) l1 = new System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total");
                    else if (r == RodzajWykresu.Dysk) { l1 = new System.Diagnostics.PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total"); l2 = new System.Diagnostics.PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total"); }
                }
                catch (Exception) { }   // brak liczników wydajności - wykres zostanie pusty, program działa dalej
            });
            tik.Tick += delegate { Probka(); };
            tik.Start();
        }

        static float Czytaj(System.Diagnostics.PerformanceCounter c) { try { return c != null ? Math.Max(0, c.NextValue()) : 0; } catch (Exception) { return 0; } }

        void Probka()
        {
            if (!Rys.Widac(this)) return;
            float x = 0, y = 0;
            if (rodzaj == RodzajWykresu.Siec)
            {
                if (DateTime.Now >= netSpis)   // karty sieciowe przychodzą i odchodzą (Wi-Fi, VPN) - spis co 30 s
                {
                    netSpis = DateTime.Now.AddSeconds(30);
                    foreach (var c in netIn.Concat(netOut)) c.Dispose();
                    netIn.Clear(); netOut.Clear();
                    try
                    {
                        foreach (string n in new System.Diagnostics.PerformanceCounterCategory("Network Interface").GetInstanceNames())
                        {
                            if (n.IndexOf("Loopback", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("isatap", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            netIn.Add(new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Received/sec", n));
                            netOut.Add(new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Sent/sec", n));
                        }
                    }
                    catch (Exception) { }
                }
                foreach (var c in netIn) x += Czytaj(c);
                foreach (var c in netOut) y += Czytaj(c);
                x = x * 8 / 1e6f; y = y * 8 / 1e6f;   // Mb/s jak u dostawcy internetu
                opis = "↓ " + Liczba(x) + " · ↑ " + Liczba(y) + " Mb/s";
            }
            else if (rodzaj == RodzajWykresu.Dysk)
            {
                x = Czytaj(l1) / 1048576f; y = Czytaj(l2) / 1048576f;
                opis = "odczyt " + Liczba(x) + " · zapis " + Liczba(y) + " MB/s";
            }
            else { x = Math.Min(100, Czytaj(l1)); opis = x.ToString("0") + " %"; }
            pos = (pos + 1) % a.Length; a[pos] = x; b[pos] = y;
            InvalidateVisual();
        }

        static string Liczba(float v) => v >= 10 ? v.ToString("0") : v.ToString("0.0");

        public void Dispose() { tik.Stop(); l1?.Dispose(); l2?.Dispose(); foreach (var c in netIn.Concat(netOut)) c.Dispose(); }

        protected override void OnRender(DrawingContext g)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 20) return;
            g.DrawRoundedRectangle(S.Pole, new Pen(Ramka, 1), new Rect(0.5, 0.5, w - 1, h - 1), 7, 7);
            var ty = Rys.Napis(this, rodzaj == RodzajWykresu.Procesor ? "Procesor" : rodzaj == RodzajWykresu.Dysk ? "Dysk" : "Sieć", 11, S.Szary);
            g.DrawText(ty, new Point(7, 3));
            var op = Rys.Napis(this, opis, 11, S.Tekst, true); op.MaxTextWidth = Math.Max(10, w - ty.Width - 20); op.MaxLineCount = 1; op.Trimming = TextTrimming.CharacterEllipsis; op.TextAlignment = TextAlignment.Right;
            g.DrawText(op, new Point(w - 7 - op.MaxTextWidth, 3));
            var o = new Rect(5, 20, w - 10, h - 24); if (o.Height < 4) return;
            float skala = rodzaj == RodzajWykresu.Procesor ? 100f : Math.Max(1f, Math.Max(a.Max(), b.Max()) * 1.15f);
            if (rodzaj != RodzajWykresu.Procesor) Linia(g, o, b, skala, rodzaj == RodzajWykresu.Siec ? kSB : kDB);
            Linia(g, o, a, skala, rodzaj == RodzajWykresu.Procesor ? kA : rodzaj == RodzajWykresu.Dysk ? kDA : kSA);
        }

        void Linia(DrawingContext g, Rect o, float[] s, float skala, Brush k)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
                for (int i = 0; i < s.Length; i++)
                {
                    float v = s[(pos + 1 + i) % s.Length];   // od najstarszej do najnowszej
                    var pt = new Point(o.X + o.Width * i / (s.Length - 1), o.Bottom - Math.Min(1f, v / skala) * o.Height);
                    if (i == 0) c.BeginFigure(pt, false, false); else c.LineTo(pt, true, true);
                }
            geo.Freeze();
            g.DrawGeometry(null, new Pen(k, 1.6) { LineJoin = PenLineJoin.Round }, geo);
        }
    }
}
