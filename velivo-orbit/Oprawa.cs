using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // 🫧 oprawa programu: nasza tapeta z miękko zaokrąglonym otworem, w którym widać program; zasłania jego prostokątne rogi i pasek tytułu Windows, nad otworem tytuł i okrągłe „zamknij”.
    // Program nie jest zmieniany ani przycinany - to osobne okno nad nim; przezroczysty środek przepuszcza mysz. Rysowane tylko przy zmianie.
    sealed class Oprawa : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);

        internal struct Otwor { internal IntPtr H; internal Przestrzen.Prostokat P; internal string Tytul; internal bool Teraz; internal double Rog; }
        readonly Okno o; readonly double rog; readonly Canvas c = new Canvas(); IntPtr ja; string stan = "";
        internal static readonly Brush Obwod = Zamroz(new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0));
        static Brush Zamroz(Brush b) { b.Freeze(); return b; }

        // rog = zaokrąglenie zewnętrznego brzegu; mała oprawa (pytania programów) ma też zaokrąglony zewnętrzny brzeg
        internal Oprawa(Okno o, double rog)
        {
            this.o = o; this.rog = rog; Title = "Velivo Orbit – oprawa"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; Content = c;
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80); };
        }

        // pole = cała oprawa, otwory = programy (punkty ekranu), skala monitora
        internal void Pokaz(Przestrzen.Prostokat pole, List<Otwor> otwory, double skala, bool zewnetrznyRog, ImageSource ikona)
        {
            var nowy = pole.L + "," + pole.T + "," + pole.W + "," + pole.H + "," + skala + string.Join("|", otwory.Select(x => x.H + ":" + x.P.L + "," + x.P.T + "," + x.P.W + "," + x.P.H + x.Tytul + x.Teraz + x.Rog)) + (ikona != null); bool byla = IsVisible, inna = nowy != stan;
            if (nowy != stan) { stan = nowy; Rysuj(pole, otwory, skala, zewnetrznyRog, ikona); Width = pole.W / skala; Height = pole.H / skala; }
            if (!byla) { Show(); if (o.Anim) c.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))); }
            // na wierzch tylko, gdy trzeba - inaczej co chwilę zasłaniałaby widżety i inne rzeczy „zawsze na wierzchu”
            if (!byla || inna || otwory.Any(x => Przestrzen.Nad(x.H, ja))) SetWindowPos(ja, new IntPtr(-1), pole.L, pole.T, pole.W, pole.H, 0x10);
        }
        internal void Schowaj() { if (IsVisible) Hide(); }

        void Rysuj(Przestrzen.Prostokat pole, List<Otwor> otwory, double s, bool zewn, ImageSource ikona)
        {
            c.Children.Clear(); double W = pole.W / s, H = pole.H / s; Geometry g = zewn ? new RectangleGeometry(new Rect(0, 0, W, H), rog + 10, rog + 10) : new RectangleGeometry(new Rect(0, 0, W, H));
            Rect R(Otwor x) => new Rect((x.P.L - pole.L) / s, (x.P.T - pole.T) / s, x.P.W / s, x.P.H / s);
            foreach (var x in otwory) g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(R(x), x.Rog, x.Rog)); g.Freeze();
            c.Children.Add(new Path { Data = g, Fill = Kolo.Tapeta() });
            if (zewn) c.Children.Add(new Rectangle { Width = W, Height = H, RadiusX = rog + 10, RadiusY = rog + 10, Stroke = Kolo.Linia, StrokeThickness = 1 });
            foreach (var x in otwory)
            {
                var r = R(x); var ob = new Rectangle { Width = r.Width + 4, Height = r.Height + 4, RadiusX = x.Rog + 2, RadiusY = x.Rog + 2, Stroke = x.Teraz ? Obwod : Kolo.Linia, StrokeThickness = x.Teraz ? 2.5 : 1.5, IsHitTestVisible = false }; Canvas.SetLeft(ob, r.X - 2); Canvas.SetTop(ob, r.Y - 2); c.Children.Add(ob);
                double od = otwory.Where(q => q.H != x.H && q.P.B <= x.P.T).Select(q => R(q).Bottom + 3).DefaultIfEmpty(0).Max(), gora = Math.Max(30, r.Y - od - 4), d = Math.Min(34, gora - 6); var uch = x.H;
                var t = Kolo.T(x.Tytul, 15.5); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; t.MaxWidth = Math.Max(40, r.Width - 170); var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                if (ikona != null && x.Teraz) { var i = new Image { Source = ikona, Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); sp.Children.Add(i); } sp.Children.Add(t);
                var gr = new Grid { Width = r.Width, Height = gora, IsHitTestVisible = false }; gr.Children.Add(sp); Canvas.SetLeft(gr, r.X); Canvas.SetTop(gr, od); c.Children.Add(gr);
                var z = new Kolo(d, Kolo.TloProgram, Kolo.Linia); z.Content = new Path { Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; System.Windows.Automation.AutomationProperties.SetName(z, Tr("Zamknij")); z.ToolTip = Listwa.Dymek(Tr("Zamknij")); z.Click += (q, e) => Win.Zamknij(new[] { uch });
                Canvas.SetLeft(z, r.Right - d - 12); Canvas.SetTop(z, od + (gora - d) / 2); c.Children.Add(z); if (zewn) continue;
                // zwijanie: kawałek orbity z satelitą - program staje się satelitą na głównym ekranie
                var na = new Kolo(d, Kolo.TloProgram, Kolo.Linia); var rys = new Grid { Width = 16, Height = 14 }; rys.Children.Add(new Path { Data = Geometry.Parse("M1,7 Q8,13.5 15,7"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); rys.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) });
                na.Content = rys; System.Windows.Automation.AutomationProperties.SetName(na, Tr("Zwiń na orbitę")); na.ToolTip = Listwa.Dymek(Tr("Zwiń na orbitę")); na.Click += (q, e) => o.NaOrbite(uch); Canvas.SetLeft(na, r.Right - 2 * d - 20); Canvas.SetTop(na, od + (gora - d) / 2); c.Children.Add(na);
            }
        }
    }
}
