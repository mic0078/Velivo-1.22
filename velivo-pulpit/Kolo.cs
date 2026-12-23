using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace VelivoPulpit
{
    // ⚪ jedno koło: program, plik, miejsce albo czynność. Najechanie lekko je powiększa i rozjaśnia obwód; ruch tylko przekształceniem (karta graficzna), bez cieni i rozmyć
    sealed class Kolo : Button
    {
        internal static readonly FontFamily Czcionka = new FontFamily(new Uri("pack://application:,,,/VelivoPulpit;component/"), "./czcionka/#Nunito, Segoe UI");
        internal static Brush B(uint k) { var b = new SolidColorBrush(Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k)); b.Freeze(); return b; }
        internal static readonly Brush Napis = B(0xFFF4F2FF), Szary = B(0xFFC9C8E4), Mieta = B(0xFF5FE3C0), Ciemny = B(0xFF0D1B22), Linia = B(0x40FFFFFF), TloProgram = B(0xD9141729), TloMiejsce = B(0xE026305F), TloMenu = B(0xFF2B2358), Pusty = Brushes.Transparent;
        static readonly Brush[] _kafle = { B(0xFFFF8F6B), B(0xFF5FE3C0), B(0xFF8FB4FF), B(0xFFFFD36B), B(0xFFB5A6FF), B(0xFF7FE0B0) };
        static readonly ControlTemplate _szablon = (ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Grid RenderTransformOrigin='0.5,0.5'><Grid.RenderTransform><ScaleTransform x:Name='s'/></Grid.RenderTransform>
<Ellipse x:Name='h' Margin='-7' Fill='#2EFFFFFF' Opacity='0'/><Ellipse Fill='{TemplateBinding Background}' Stroke='{TemplateBinding BorderBrush}' StrokeThickness='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}'/><Ellipse x:Name='f' Margin='-5' Stroke='#5FE3C0' StrokeThickness='3' Opacity='0'/>
<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='Opacity' Value='1'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='h' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.14'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleX' To='1.06' Duration='0:0:0.18'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleY' To='1.06' Duration='0:0:0.18'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
<Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='h' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.2'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:0.2'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:0.2'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='h' Property='Fill' Value='#665FE3C0'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

        internal string Klucz; internal bool Srodkowe; internal Rzecz R; internal string Miejsce; internal double D; internal Point Srodek;
        readonly TranslateTransform _t = new TranslateTransform(); readonly ScaleTransform _s = new ScaleTransform(1, 1);
        Grid _obraz; double _io;

        internal Kolo(double d, Brush tlo, Brush obwod, double grubosc = 1)
        {
            Template = _szablon; FocusVisualStyle = null; Width = Height = D = d; Background = tlo; BorderBrush = obwod; Tag = grubosc; Foreground = Napis; FontFamily = Czcionka; Cursor = System.Windows.Input.Cursors.Hand;
            RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = new TransformGroup { Children = { _s, _t } };
        }
        internal static TextBlock T(string t, double w, FontWeight? g = null, Brush b = null) => new TextBlock { Text = t, FontFamily = Czcionka, FontSize = w, FontWeight = g ?? FontWeights.Bold, Foreground = b ?? Napis, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center };

        internal Kolo Tresc(ImageSource i, string nazwa, double obraz, double pismo, double szer, int wiersze = 2)
        {
            _io = obraz; _obraz = new Grid { Width = obraz, Height = obraz, Margin = new Thickness(0, 0, 0, 3) }; if (i != null) Obraz(i); else if (nazwa.Length > 0) Litera(nazwa);
            pismo = Miesci(nazwa, pismo, szer); var t = T(nazwa, pismo); t.MaxWidth = szer; t.MaxHeight = pismo * 1.22 * wiersze + 1; t.LineHeight = pismo * 1.2; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.TextTrimming = TextTrimming.CharacterEllipsis;
            var p = new StackPanel(); p.Children.Add(_obraz); p.Children.Add(t); Content = p; System.Windows.Automation.AutomationProperties.SetName(this, nazwa); return this;
        }
        void Litera(string n) { int k = 0; foreach (var c in n) k = (k * 31 + c) & 0xFFFF; var x = n.StartsWith("Velivo ", StringComparison.Ordinal) && n.Length > 7 ? n[7] : n[0]; _obraz.Children.Add(new Border { CornerRadius = new CornerRadius(_io * 0.3), Background = _kafle[k % _kafle.Length] }); var t = T(char.ToUpperInvariant(x).ToString(), _io * 0.48, null, Ciemny); t.VerticalAlignment = VerticalAlignment.Center; _obraz.Children.Add(t); }
        internal void Obraz(ImageSource i) { _obraz.Children.Clear(); var o = new Image { Source = i, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(o, BitmapScalingMode.HighQuality); _obraz.Children.Add(o); }
        // pismo tak duże, żeby najdłuższe słowo zmieściło się w całości
        static double Miesci(string t, double pismo, double szer) { int n = 1; foreach (var s in t.Split(' ', '\n', '-')) n = Math.Max(n, s.Length); return Math.Max(10, Math.Min(pismo, szer / (n * 0.6))); }
        internal Kolo Sam(string t, double pismo) { pismo = Miesci(t, pismo, D * 0.84); var x = T(t, pismo); x.MaxWidth = D * 0.88; Content = x; return this; }

        internal void Postaw(Canvas c, Point p) { Srodek = p; Canvas.SetLeft(this, p.X - D / 2); Canvas.SetTop(this, p.Y - D / 2); c.Children.Add(this); }
        // skad = poprzednie miejsce tego samego koła (płynie) albo punkt, z którego się rozwija
        internal void Wplyn(Point skad, bool znane, int opoznienie)
        {
            var o = TimeSpan.FromMilliseconds(opoznienie); var e = new QuinticEase { EasingMode = EasingMode.EaseOut }; var d = TimeSpan.FromMilliseconds(znane ? 360 : 520);
            DoubleAnimation A(double z, double na) => new DoubleAnimation(z, na, d) { BeginTime = o, EasingFunction = e, FillBehavior = FillBehavior.Stop };
            var x = A(skad.X - Srodek.X, 0); var y = A(skad.Y - Srodek.Y, 0);
            if (!znane)
            {
                _s.ScaleX = _s.ScaleY = 0.25; Opacity = 0; _t.X = skad.X - Srodek.X; _t.Y = skad.Y - Srodek.Y;   // stan początkowy na czas opóźnienia
                var sk = A(0.25, 1); var w = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { BeginTime = o, FillBehavior = FillBehavior.Stop };
                sk.Completed += (q, z) => { _s.ScaleX = _s.ScaleY = 1; _t.X = _t.Y = 0; Opacity = _docelowa; };
                _s.BeginAnimation(ScaleTransform.ScaleXProperty, sk); _s.BeginAnimation(ScaleTransform.ScaleYProperty, A(0.25, 1)); w.Completed += (q, z) => Opacity = _docelowa; BeginAnimation(OpacityProperty, w);
            }
            _t.BeginAnimation(TranslateTransform.XProperty, x); _t.BeginAnimation(TranslateTransform.YProperty, y);
        }
        double _docelowa = 1;
        internal void Przygas(bool tak) { _docelowa = tak ? 0.16 : 1; BeginAnimation(OpacityProperty, new DoubleAnimation(_docelowa, TimeSpan.FromMilliseconds(160))); }
        internal void Przesun(double x, double y) { _t.BeginAnimation(TranslateTransform.XProperty, null); _t.BeginAnimation(TranslateTransform.YProperty, null); _t.X = x; _t.Y = y; }

        // rysunek miejsca z Rysunki.cs
        internal static ImageSource Rysunek(string m)
        {
            if (!Rysunki.Dane.TryGetValue(m, out var l)) return null; var g = new DrawingGroup();
            g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(82, 125, 236, 210))));
            foreach (var w in l)
            {
                var c = w.Split('|'); Brush Br(string s) => s == "" ? null : (Brush)new BrushConverter().ConvertFromInvariantString(s);
                var p = c[1] == "" ? null : new Pen(Br(c[1]), Liczba(c[2])) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (p != null && c[3] != "") p.DashStyle = new DashStyle(Array.ConvertAll(c[3].Split(' '), x => Liczba(x) / p.Thickness), 0);
                var k = Geometry.Parse(c[5]).Clone(); if (c[4] != "") k.Transform = new MatrixTransform(Matrix.Parse(c[4])); g.Children.Add(new GeometryDrawing(Br(c[0]), p, k));
            }
            g.ClipGeometry = new RectangleGeometry(new Rect(82, 100, 236, 235)); var i = new DrawingImage(g); i.Freeze(); return i;
        }
        static double Liczba(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
