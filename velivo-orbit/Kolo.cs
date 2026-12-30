using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // ⚪ jedno koło: program, plik, miejsce albo czynność. Najechanie lekko je powiększa i rozjaśnia obwód; ruch tylko przekształceniem (karta graficzna), bez cieni i rozmyć
    sealed class Kolo : Button
    {
        internal static readonly FontFamily Czcionka = new FontFamily(new Uri("pack://application:,,,/VelivoOrbit;component/"), "./czcionka/#Nunito, Segoe UI");
        internal static Brush B(uint k) { var b = new SolidColorBrush(Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k)); b.Freeze(); return b; }
        // barwy obu wyglądów w jednym miejscu; po zmianie okno rysuje się od nowa, a to, co stoi stale (góra, szukanie, dymek), bierze je z zasobów programu
        internal static Brush Napis, Szary, Mieta, Linia, TloProgram, TloMiejsce, TloMenu, TloPola, PoleBrzeg, TloDymka, Zaslona, Tor, Orbita1, Orbita2, Poswiata, Wiersz, CelTlo, KulaCien; internal static readonly Brush Ciemny = B(0xFF0D1B22), Pusty = Brushes.Transparent;
        internal static bool Jasny { get; private set; }
        static Kolo() => Wyglad(false);
        internal static void Wyglad(bool jasny)
        {
            Jasny = jasny; Brush W(uint ciemny, uint jas) => B(jasny ? jas : ciemny);
            Napis = W(0xFFF4F2FF, 0xFF23264A); Szary = W(0xFFC9C8E4, 0xFF565A82); Mieta = W(0xFF5FE3C0, 0xFF1FA586); Linia = W(0x40FFFFFF, 0x668F86C8); TloProgram = W(0xFF1E2140, 0xFFF9F7FF); TloMiejsce = W(0xFF2C3570, 0xFFF3EFFF); TloMenu = W(0xFF362C70, 0xFFFBF9FF);
            // pola do pisania są lekko wklęsłe: cień u góry, światło na dolnej krawędzi
            Brush Pion(params (double p, uint c)[] k) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var (p, c) in k) g.GradientStops.Add(new GradientStop(((SolidColorBrush)B(c)).Color, p)); g.Freeze(); return g; }
            TloPola = jasny ? Pion((0, 0xFFD9D0F0), (0.45, 0xFFF6F3FF), (1, 0xFFFFFFFF)) : Pion((0, 0xFF05060F), (0.45, 0xFF12142B), (1, 0xFF1E2140)); PoleBrzeg = jasny ? Pion((0, 0xB08F86C8), (1, 0xFFFFFFFF)) : Pion((0, 0x40000000), (1, 0x70FFFFFF)); TloDymka = W(0xF715172A, 0xFAFFFFFF); Zaslona = W(0xB30A0B18, 0xBFD6D0EC); Tor = W(0x38FFFFFF, 0x386D62B0); Orbita1 = W(0x38FFFFFF, 0x4D6D62B0); Orbita2 = W(0x14FFFFFF, 0x266D62B0); Poswiata = W(0x0FFFFFFF, 0x1F6D62B0); Wiersz = W(0x18FFFFFF, 0x146D62B0); CelTlo = W(0xFF3D7F86, 0xFFA9E8D7);
            var z = Application.Current?.Resources; if (z == null) return; z["Napis"] = Napis; z["Szary"] = Szary; z["Mieta"] = Mieta; z["Linia"] = Linia; z["TloProgram"] = TloProgram; z["TloPola"] = TloPola; z["PoleBrzeg"] = PoleBrzeg; z["PigulkaCien"] = W(0xFF05060F, 0xFF5A4F9A); z["Zaslona"] = Zaslona; z["Tapeta"] = Tapeta();
            Brush G(double x, double y, double r, params (double p, uint c)[] k) { var g = new RadialGradientBrush { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = r, RadiusY = r }; foreach (var (p, c) in k) g.GradientStops.Add(new GradientStop(((SolidColorBrush)B(c)).Color, p)); g.Freeze(); return g; }
            z["KulaCien"] = KulaCien = jasny ? G(0.5, 0.5, 0.5, (0.55, 0x705A4F9A), (0.8, 0x265A4F9A), (1, 0x005A4F9A)) : G(0.5, 0.5, 0.5, (0.55, 0x8C05060F), (0.8, 0x3005060F), (1, 0x0005060F));
            z["KulaBrzeg"] = jasny ? G(0.36, 0.28, 0.82, (0.42, 0x007A68C0), (0.78, 0x3A7A68C0), (1, 0x805B49A6)) : G(0.36, 0.28, 0.82, (0.42, 0x00060716), (0.78, 0x5C060716), (1, 0xC4060716));
            z["KulaOdbicie"] = jasny ? G(0.7, 0.93, 0.34, (0, 0x99FFFFFF), (1, 0x00FFFFFF)) : G(0.7, 0.93, 0.34, (0, 0x4D8FB4FF), (1, 0x008FB4FF));
            z["KulaPolysk"] = jasny ? G(0.33, 0.17, 0.34, (0, 0xFFFFFFFF), (0.35, 0xB3FFFFFF), (1, 0x00FFFFFF)) : G(0.33, 0.17, 0.36, (0, 0x73FFFFFF), (0.3, 0x3DDCD6FF), (1, 0x00DCD6FF));
            // dymki, otwarta grupa i małe panele są z tego samego szkła co przyciski (właściciel 2026-12-27: „tak samo te okienka”); światło i cień łagodniejsze, bo leży na nich tekst
            var sz = new DrawingGroup(); void S(Brush b, double k) { var w = new DrawingGroup { Opacity = k }; w.Children.Add(new GeometryDrawing(b, null, new RectangleGeometry(new Rect(0, 0, 100, 100)))); sz.Children.Add(w); } S(W(0xFA1E2140, 0xFCF9F7FF), 1); S((Brush)z["KulaBrzeg"], 0.6); S((Brush)z["KulaOdbicie"], 1); S((Brush)z["KulaPolysk"], 0.6); var szk = new DrawingBrush(sz) { Stretch = Stretch.Fill }; szk.Freeze(); z["TloDymka"] = TloDymka = szk;
            z["Halo"] = W(0x2EFFFFFF, 0x336D62B0); z["Wcisniete"] = W(0x665FE3C0, 0x661FA586); z["Najechane"] = W(0xFF3F3870, 0xFFE2D9FB); z["Podpis"] = W(0x70FFFFFF, 0x9023264A);
        }
        internal static Brush Kadlub => Jasny ? _kadlubJ : _kadlub; static readonly Brush _kadlub = B(0xFF12132E), _kadlubJ = B(0xFFECEBFB);   // oprawa programu w jego wielkości
        internal static Brush Tapeta() => TloKosmosu.Wybrane > 0 && TloKosmosu.Pedzel() is Brush kosmos ? kosmos : BarwyVelivo();
        internal static Brush BarwyVelivo() { if (!Jasny) return Velivo.VelivoTlo.Tlo(); var t = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xD3, 0xE5, 0xF7), 0), new GradientStop(Color.FromRgb(0xE6, 0xD9, 0xF5), 0.6), new GradientStop(Color.FromRgb(0xD3, 0xEF, 0xE1), 1) }, new Point(0, 0), new Point(1, 1)); t.Freeze(); return t; }
        // blask odrobinę mocniejszy, żeby było widać, że wędruje (właściciel 2026-12-24: „troszkę bardziej widoczna”)
        internal static Brush KulaBlask() => Jasny ? Sfera(0xFFFFFFFF, 0xFFF6F2FF, 0xFFD3C7F1, 0xFFA897DA) : Sfera(0xFF978AEE, 0xFF52469A, 0xFF1E1D40, 0xFF0A0A1B);
        internal static Brush Kula() => Jasny ? Sfera(0xFFFFFFFF, 0xFFF8F5FF, 0xFFDCD2F5, 0xFFB3A4DE) : Sfera(0xFF8576DC, 0xFF4A3F8A, 0xFF1E1D40, 0xFF0B0B1E);
        // jedna barwa jako kula (planety)
        internal static Brush Planeta(Brush b) { var c = ((SolidColorBrush)b).Color; uint M(double k, byte do_) { byte X(byte v) => (byte)(v + (do_ - v) * k); return 0xFF000000u | (uint)X(c.R) << 16 | (uint)X(c.G) << 8 | X(c.B); } return Sfera(M(0.75, 255), M(0.18, 255), M(0.22, 0), M(0.55, 0)); }
        static Brush Sfera(uint a, uint b, uint c, uint d) { var g = new RadialGradientBrush { Center = new Point(0.36, 0.28), GradientOrigin = new Point(0.31, 0.2), RadiusX = 0.8, RadiusY = 0.8 }; foreach (var (p, k) in new[] { (0.0, a), (0.32, b), (0.78, c), (1.0, d) }) g.GradientStops.Add(new GradientStop(((SolidColorBrush)B(k)).Color, p)); g.Freeze(); return g; }
        static readonly Brush[] _kafle = { B(0xFFFF8F6B), B(0xFF5FE3C0), B(0xFF8FB4FF), B(0xFFFFD36B), B(0xFFB5A6FF), B(0xFF7FE0B0) };
        // kula: cień pod spodem, światło z lewej u góry, ciemniejsza druga strona i odbite światło od dołu - same gradienty (karta graficzna), bez rozmyć
        const string Pod = "<Ellipse Margin='-9,3,-9,-17' Fill='{DynamicResource KulaCien}' IsHitTestVisible='False'/>", Nad = "<Ellipse Fill='{DynamicResource KulaBrzeg}' IsHitTestVisible='False'/><Ellipse Fill='{DynamicResource KulaOdbicie}' IsHitTestVisible='False'/><Ellipse Fill='{DynamicResource KulaPolysk}' IsHitTestVisible='False'/>";
        static readonly ControlTemplate _kula = Szablon(Pod, Nad), _plaskie = Szablon("", "");
        static ControlTemplate Szablon(string pod, string nad) => (ControlTemplate)XamlReader.Parse((@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Grid RenderTransformOrigin='0.5,0.5'><Grid.RenderTransform><ScaleTransform x:Name='s'/></Grid.RenderTransform>
<Ellipse x:Name='h' Margin='-7' Fill='{DynamicResource Halo}' Opacity='0'/><Grid x:Name='karta'><!--POD--><Ellipse Fill='{TemplateBinding Background}'/><!--NAD--><Ellipse Stroke='{TemplateBinding BorderBrush}' StrokeThickness='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}'/><Ellipse x:Name='f' Margin='-5' Stroke='{DynamicResource Mieta}' StrokeThickness='3' Opacity='0'/>
<Canvas x:Name='ozdoba' Width='0' Height='0' IsHitTestVisible='False'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></Grid>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='Opacity' Value='1'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='h' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.14'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleX' To='1.06' Duration='0:0:0.18'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleY' To='1.06' Duration='0:0:0.18'><DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
<Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='h' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.2'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:0.2'/><DoubleAnimation Storyboard.TargetName='s' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:0.2'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='h' Property='Fill' Value='{DynamicResource Wcisniete}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>").Replace("<!--POD-->", pod).Replace("<!--NAD-->", nad));

        internal string Klucz; internal IntPtr H; internal System.Windows.Shapes.Ellipse Podglad; internal bool Srodkowe, Stoi; internal Rzecz R; internal string Miejsce; internal double D; internal string Dymek1; internal Brush Barwa;   // Barwa - obwód kuli należącej do gwiazdozbioru
        // Srodek: gdzie kula jest teraz, razem ze spokojnym ruchem (_r); _t służy tylko przeciąganiu i wpływaniu na miejsce
        Point _srodek; internal Point Srodek { get => new Point(_srodek.X + _r.X, _srodek.Y + _r.Y); set => _srodek = value; }
        internal void Odsun(double x, double y) { _r.X = x; _r.Y = y; }
        readonly TranslateTransform _t = new TranslateTransform(), _r = new TranslateTransform(); readonly ScaleTransform _s = new ScaleTransform(1, 1);
        // powierzchnia planety zamiast jednej barwy; napis zawsze biały z cieniem, żeby był czytelny na każdej. null = zwykła kula
        Brush _powierzchnia; internal Brush TloMoje => _powierzchnia ?? TloMiejsce;
        string _nazwaP; internal void Planeta(Brush b, bool pierscien, string nazwa)
        {
            if (ReferenceEquals(b, _powierzchnia) && nazwa == _nazwaP) return; _powierzchnia = b; _nazwaP = nazwa; Background = TloMoje; if (Content is Panel p) foreach (var n in Napisy(p)) { n.Foreground = b == null ? Napis : B(0xFFFFFFFF); n.Effect = b == null ? null : new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = Math.Max(4, D * 0.045), ShadowDepth = 1, Opacity = 0.95, Color = Colors.Black }; }
            ApplyTemplate(); if (!(GetTemplateChild("ozdoba") is Canvas o)) return; o.Children.Clear(); if (b == null) return; if (nazwa != null) o.Children.Add(new NazwaPlanety(nazwa, D)); if (!pierscien) return; var i = new Image { Source = WygladPlanet.Pierscien, Width = 2 * D, Height = 2 * D }; Canvas.SetLeft(i, -D); Canvas.SetTop(i, -D); o.Children.Add(i);
        }
        // koło bez własnego tła leży wprost na okręgu centralnym
        internal void Cien(Action<TextBlock> a) { if (_plaskie1 && Content is Panel p) foreach (var n in Napisy(p)) a(n); }
        static System.Collections.Generic.IEnumerable<TextBlock> Napisy(Panel p) { foreach (UIElement e in p.Children) if (e is TextBlock t) yield return t; else if (e is Przewijany z) yield return z.Tekst; }
        // gotowy obraz kuli na karcie graficznej: cztery gradienty, ikona i napis liczą się raz, a w ruchu karta tylko przesuwa obrazek. Dwa razy gęstszy niż ekran, żeby litery zostały ostre. Podgląd okna i przewijany napis zmieniają się cały czas, więc ich to nie dotyczy.
        // Na karcie leży samo wnętrze (karta), a powiększanie i poświata po najechaniu są nad nim. Gdy leżała cała kula razem z powiększaniem, każda klatka najechania liczyła ją od nowa z cieniami i ikoną - ruch myszy po ikonach zacinał cały Kosmos (właściciel 2026-12-29)
        internal void NaKarte(bool tak) { tak &= !ZawszeZywe && H == IntPtr.Zero && _film == null && !_przewija; ApplyTemplate(); if (!(GetTemplateChild("karta") is Grid g) || tak == g.CacheMode is BitmapCache) return; g.CacheMode = tak ? new BitmapCache(2) : null; }
        bool _przewija; internal bool ZawszeZywe;   // obraz zmienia się w każdej klatce, więc nie może leżeć na karcie jako gotowy
        Grid _obraz; double _io; string _podpis; readonly bool _plaskie1;

        internal Kolo(double d, Brush tlo, Brush obwod, double grubosc = 1)
        {
            _plaskie1 = ReferenceEquals(tlo, Pusty); Template = _plaskie1 ? _plaskie : _kula; FocusVisualStyle = null; Width = Height = D = d; Background = tlo; BorderBrush = obwod; Tag = grubosc; Foreground = Napis; FontFamily = Czcionka; Cursor = System.Windows.Input.Cursors.Hand;
            RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = new TransformGroup { Children = { _s, _t, _r } };
        }
        internal static TextBlock T(string t, double w, FontWeight? g = null, Brush b = null) => new TextBlock { Text = t, FontFamily = Czcionka, FontSize = w, FontWeight = g ?? FontWeights.Bold, Foreground = b ?? Napis, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center };

        internal Kolo Tresc(ImageSource i, string nazwa, double obraz, double pismo, double szer, int wiersze = 2)
        {
            _podpis = nazwa; _io = obraz; _obraz = new Grid { Width = obraz, Height = obraz, Margin = new Thickness(0, 0, 0, 3) }; if (i != null) Obraz(i); else if (nazwa.Length > 0) Litera(nazwa);
            pismo = Miesci(nazwa, pismo, szer); bool jeden = wiersze == 1; if (!jeden) wiersze = Zmiesc(nazwa, ref pismo, szer, wiersze); var t = T(nazwa, pismo); t.MaxWidth = szer; double wys = pismo * 1.22 * Math.Min(3, wiersze) + 1; t.MaxHeight = wys; t.LineHeight = pismo * 1.2; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.TextTrimming = TextTrimming.CharacterEllipsis;
            if (jeden) { t.TextWrapping = TextWrapping.NoWrap; t.MaxWidth = double.PositiveInfinity; t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); jeden = t.DesiredSize.Width > szer; t.MaxWidth = szer; }   // jeden wiersz przewija się w bok, kilka w górę
            var p = new StackPanel(); p.Children.Add(_obraz); p.Children.Add((_przewija = jeden || wiersze > 3) ? jeden ? new Przewijany(t, szer) : new Przewijany(t, szer, wys) : (UIElement)t); Content = p; System.Windows.Automation.AutomationProperties.SetName(this, nazwa); if (Ikony.Miniatura(i) || WygladFolderow.Jak(i) == WygladFolderow.Uklad.Pelny) Obraz(i); return this;
        }
        // złoty znak na brzegu kuli: czekają nowe wiadomości; przy pojawieniu się kilka razy pulsuje. Przy małej ikonie w półksiężycu stoi z lewej (właściciel 2026-12-29)
        Border _znak; string _znakT;
        // gdzie stoi licznik i jak jest duży (kapsuła na środku Kosmosu go omija); null = nie ma
        internal (Point p, double r)? Licznik { get { if (_znak == null || D < 60) return null; double w = _znak.Height, o = D * 0.4 - w * 0.1; return (new Point(Srodek.X + o, Srodek.Y - o), w / 2); } }
        internal void Znaczek(string t, string opis)
        {
            if (t == _znakT) return; ApplyTemplate(); if (!((GetTemplateChild("ozdoba") as Canvas)?.Parent is Grid g)) return; _znakT = t; if (_znak != null) g.Children.Remove(_znak); _znak = null; System.Windows.Automation.AutomationProperties.SetHelpText(this, t == null ? "" : opis); if (t == null) return;
            bool maly = D < 60, lewa = maly && _numerT == 0; double w = maly ? D * 0.56 : Math.Max(24, Math.Min(38, D * 0.2)); var n = T(t, w * 0.56, null, Ciemny); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, 0, 0, 1); var s = new ScaleTransform(1, 1);
            _znak = new Border { Height = w, MinWidth = w, CornerRadius = new CornerRadius(w / 2), Padding = new Thickness(w * 0.22, 0, w * 0.22, 0), Background = B(0xFFFFD36B), BorderBrush = B(0xE6FFF6DC), BorderThickness = new Thickness(1.5), HorizontalAlignment = lewa ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = lewa ? new Thickness(-w * 0.45, -w * 0.3, 0, 0) : maly ? new Thickness(0, -w * 0.3, -w * 0.45, 0) : new Thickness(0, D * 0.1 - w * 0.4, D * 0.1 - w * 0.4, 0), IsHitTestVisible = false, Child = n, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = s, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Color = Color.FromRgb(0xFF, 0xD3, 0x6B), Opacity = 0.75 } }; g.Children.Add(_znak);
            var a = new DoubleAnimation(1, 1.28, TimeSpan.FromMilliseconds(330)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(4), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        // numer pulpitu, na którym jest program: monitorek z lewej, żeby nie mylił się z licznikiem po prawej (makieta, właściciel 2026-12-29); 0 = bez numeru
        Grid _numer; int _numerT;
        internal void Numer(int nr)
        {
            if (nr == _numerT) return; ApplyTemplate(); if (!((GetTemplateChild("ozdoba") as Canvas)?.Parent is Grid g)) return; _numerT = nr; if (_numer != null) g.Children.Remove(_numer); _numer = null; if (nr == 0) return; if (_znak?.HorizontalAlignment == HorizontalAlignment.Left) { var z = _znak.Margin; _znak.HorizontalAlignment = HorizontalAlignment.Right; _znak.Margin = new Thickness(0, z.Top, z.Left, 0); }
            double h = D < 80 ? 20 : Math.Max(26, Math.Min(38, D * 0.17)), w = h * 1.15, m = D < 80 ? -4 : D * 0.146 - h / 2, kr = Math.Max(1.6, h * 0.07); var n = T(nr.ToString(), h * 0.56, FontWeights.Bold); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, -h * 0.14, 0, -h * 0.1);
            _numer = new Grid { Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(D < 80 ? m - 3 : m, m, 0, 0), IsHitTestVisible = false };
            _numer.Children.Add(new Border { Height = h * 0.8, CornerRadius = new CornerRadius(h * 0.17), Background = TloDymka, BorderBrush = Mieta, BorderThickness = new Thickness(kr), VerticalAlignment = VerticalAlignment.Top, Child = n }); _numer.Children.Add(new Border { Width = w * 0.42, Height = kr, CornerRadius = new CornerRadius(kr / 2), Background = Mieta, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom }); g.Children.Add(_numer);
        }
        // mały drugi wiersz pod nazwą: stan tego, co kryje się w kuli
        internal void Dopisz(string s) { var t = T(s, Math.Max(11, D * 0.075), FontWeights.Normal, Mieta); t.TextWrapping = TextWrapping.NoWrap; ((StackPanel)Content).Children.Add(new Przewijany(t, D * 0.8) { HorizontalAlignment = HorizontalAlignment.Center }); System.Windows.Automation.AutomationProperties.SetName(this, _podpis + ", " + s); }
        // za długa nazwa najpierw trochę maleje, a gdy to nie wystarcza, dostaje trzeci wiersz; jeszcze dłuższa przewija się (Przewijany)
        static int Zmiesc(string nazwa, ref double pismo, double szer, int cel)
        {
            if (nazwa.IndexOf('\n') < 0 && nazwa.Length * pismo * 0.45 < szer) return cel; double p = pismo, najmniej = Math.Min(pismo, Math.Max(11, pismo * 0.82)); int ile = cel;
            var t = T(nazwa, p); t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; for (; ; p -= 0.5) { p = Math.Max(p, najmniej); t.FontSize = p; t.LineHeight = 10; t.Measure(new Size(szer, double.PositiveInfinity)); ile = (int)Math.Round(t.DesiredSize.Height / 10); if (ile <= cel || p <= najmniej) break; }
            pismo = p; return Math.Max(cel, ile);
        }
        // samo koło z ikoną, bez podpisu (listwa)
        internal Kolo Sama(ImageSource i, string nazwa, double obraz) { _podpis = null; _io = obraz; _obraz = new Grid { Width = obraz, Height = obraz }; Content = _obraz; if (i != null) Obraz(i); else Litera(nazwa); System.Windows.Automation.AutomationProperties.SetName(this, nazwa); return this; }
        void Litera(string n) { int k = 0; foreach (var c in n) k = (k * 31 + c) & 0xFFFF; var x = n.StartsWith("Velivo ", StringComparison.Ordinal) && n.Length > 7 ? n[7] : n[0]; _obraz.Children.Add(new Border { CornerRadius = new CornerRadius(_io * 0.3), Background = _kafle[k % _kafle.Length] }); var t = T(char.ToUpperInvariant(x).ToString(), _io * 0.48, null, Ciemny); t.VerticalAlignment = VerticalAlignment.Center; _obraz.Children.Add(t); Flaga(); }
        // nagranie: klatka filmu na całej kuli albo znak na zwykłej, pod spodem nazwa i czas. Ikona z Windows tu nie wchodzi
        bool _nagranie; internal void Nagranie(ImageSource klatka, ImageSource znak, string nazwa, string pod, bool brak, bool wMenu = false)
        {
            _nagranie = true; _obraz = null; double b = D - 4; var g = new Grid { Width = b, Height = b }; if (klatka != null)
            {
                var z = new ImageBrush(klatka) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(z, BitmapScalingMode.HighQuality); g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = z, Opacity = brak ? 0.4 : 1 }); g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = _podNapis, IsHitTestVisible = false });
                foreach (var s in new[] { "KulaBrzeg", "KulaOdbicie" }) { var e = new System.Windows.Shapes.Ellipse { IsHitTestVisible = false }; e.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, s); g.Children.Add(e); }
            }
            var p = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, D * (wMenu ? 0.74 : klatka != null ? 0.6 : 0.2), 0, 0) }; if (klatka == null) p.Children.Add(new Image { Source = znak, Width = D * 0.34, Height = D * 0.34, Margin = new Thickness(0, 0, 0, D * 0.05), Opacity = brak ? 0.4 : 1 });
            double pt = Math.Max(12, Math.Min(wMenu ? 30 : 19, D * 0.085)); var n1 = T(nazwa, pt, null, klatka != null ? B(0xFFFFFFFF) : null); if (brak) n1.Opacity = 0.55; p.Children.Add(new Przewijany(n1, D * 0.82)); if (!string.IsNullOrEmpty(pod)) p.Children.Add(new Przewijany(T(pod, Math.Max(11, pt * 0.8), FontWeights.Normal, brak ? _nieMa : klatka != null ? B(0xFFE4E2F6) : Szary), D * 0.72)); g.Children.Add(p); if (Sieciowa) g.Children.Add(ZnakS(Math.Max(16, D * 0.17), D * 0.14, D * 0.12)); Content = g; System.Windows.Automation.AutomationProperties.SetName(this, nazwa + (string.IsNullOrEmpty(pod) ? "" : ", " + pod));
        }
        static readonly Brush _podNapis = Zamroz1(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 6, 7, 22), 0.42), new GradientStop(Color.FromArgb(0xC8, 6, 7, 22), 0.8), new GradientStop(Color.FromArgb(0xE0, 6, 7, 22), 1) }, 90)), _nieMa = B(0xFFFF8F6B); static Brush Zamroz1(Brush b) { b.Freeze(); return b; }
        // film na żywo w miejscu ikony; po filmie wraca to, co było
        ImageSource _film, _ikonaPotem; object _przedFilmem;
        internal void Film(ImageSource i)
        {
            if (ReferenceEquals(i, _film)) return; if (_film != null) { _film = null; if (_plaskie1) { _obraz.Children.Clear(); foreach (var x in (UIElement[])_przedFilmem) _obraz.Children.Add(x); } else Content = _przedFilmem; _przedFilmem = null; if (_ikonaPotem != null) { var p = _ikonaPotem; _ikonaPotem = null; Obraz(p); } }
            if (i == null || _obraz == null) return; NaKarte(false); if (_plaskie1) { var l = new UIElement[_obraz.Children.Count]; _obraz.Children.CopyTo(l, 0); _przedFilmem = l; } else _przedFilmem = Content; Zdjecie(i); _film = i;
        }
        internal void Obraz(ImageSource i) { if (_nagranie) return; if (_film != null) { _ikonaPotem = i; return; } var jak = WygladFolderow.Jak(i); if (Ikony.Miniatura(i) || jak == WygladFolderow.Uklad.Pelny) { Zdjecie(i); return; } _obraz.Children.Clear(); var o = new Image { Source = i, Stretch = Stretch.Uniform }; if (jak == WygladFolderow.Uklad.Szeroki && _podpis != null) o.Margin = new Thickness(-_io * 0.32, -_io * 0.06, -_io * 0.32, 0); RenderOptions.SetBitmapScalingMode(o, BitmapScalingMode.HighQuality); _obraz.Children.Add(o); Flaga(); }
        // chorągiewka jak na Księżycu: ta rzecz jest przypięta i nie zmienia miejsca. Mała, zawsze w prawym dolnym rogu ikony (wybór właściciela 2026-12-24), więc nie wchodzi na sąsiadów
        // dwa ekrany połączone przewodem: rzecz leży na innym komputerze i działa przez sieć (właściciel 2026-12-28: gry, programy, pliki, „folderami i w ogóle”). Lewy górny róg ikony, bo w prawym dolnym stoi chorągiewka
        internal bool WSieci; static readonly ImageSource _siec = ZnakSieci();
        static ImageSource ZnakSieci()
        {
            var g = new DrawingGroup(); var bialy = B(0xFFFFFFFF); var tlo = new RadialGradientBrush { Center = new Point(0.38, 0.3), GradientOrigin = new Point(0.33, 0.22), RadiusX = 0.8, RadiusY = 0.8 }; foreach (var (p, k) in new[] { (0.0, 0xFF9CC8FFu), (0.4, 0xFF3F86F0u), (1.0, 0xFF173B94u) }) tlo.GradientStops.Add(new GradientStop(((SolidColorBrush)B(k)).Color, p));
            g.Children.Add(new GeometryDrawing(tlo, new Pen(bialy, 2), new EllipseGeometry(new Point(20, 20), 19, 19))); var linia = new Pen(bialy, 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; g.Children.Add(new GeometryDrawing(null, linia, Geometry.Parse("M14,19 V27 H20"))); g.Children.Add(new GeometryDrawing(bialy, null, new RectangleGeometry(new Rect(7.5, 9.5, 13, 9.5), 2, 2))); g.Children.Add(new GeometryDrawing(bialy, null, new RectangleGeometry(new Rect(20, 21.5, 13, 9.5), 2, 2))); g.Freeze(); var i = new DrawingImage(g); i.Freeze(); return i;
        }
        internal static Image ZnakS(double b, double x = 0, double y = 0) => new Image { Source = _siec, Width = b, Height = b, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(x, y, 0, 0), IsHitTestVisible = false };
        // zwykły obrazek programu (tytuł nad oknem, orbita, małe okna) z tym samym znakiem
        internal static FrameworkElement ZSiecia(Image i, bool siec) { if (!siec) return i; var g = new Grid { HorizontalAlignment = i.HorizontalAlignment, VerticalAlignment = i.VerticalAlignment, Margin = i.Margin, IsHitTestVisible = false }; i.Margin = new Thickness(); double b = Math.Max(11, i.Width * 0.42); g.Children.Add(i); g.Children.Add(ZnakS(b, -b * 0.35, -b * 0.3)); return g; }
        internal bool SiecNaDole;   // z lewej u góry stoi licznik wiadomości (półksiężyc)
        bool Sieciowa => WSieci || R?.Siec == true;
        void Flaga() { if (Sieciowa && _io >= 20) { double b = Math.Max(14, _io * 0.4); var z = ZnakS(b, -b * 0.4, -b * 0.2); if (SiecNaDole) { z.VerticalAlignment = VerticalAlignment.Bottom; z.Margin = new Thickness(-b * 0.1, 0, 0, -b * 0.3); } _obraz.Children.Add(z); } if (Stoi) _obraz.Children.Add(new Image { Source = Rysunek("przypiete"), Width = _io * 0.33, Height = _io * 0.33, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -_io * 0.04, -_io * 0.02), IsHitTestVisible = false }); }
        // zdjęcie wypełnia całą kulę, nazwa na pasku u dołu (jak podgląd otwartych programów); w płaskim kółku - na miejscu ikony
        void Zdjecie(ImageSource i)
        {
            double b = _plaskie1 ? _io : D - 4; var g = _plaskie1 ? _obraz : new Grid { Width = b, Height = b }; g.Children.Clear(); var z = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(z, BitmapScalingMode.HighQuality); g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = z }); if (_plaskie1) { Flaga(); return; }
            foreach (var s in new[] { "KulaBrzeg", "KulaOdbicie" }) { var e = new System.Windows.Shapes.Ellipse { IsHitTestVisible = false }; e.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, s); g.Children.Add(e); }
            if (!string.IsNullOrEmpty(_podpis)) { bool teczka = WygladFolderow.Jak(i) == WygladFolderow.Uklad.Pelny; double p = Math.Max(12, D * (teczka ? 0.09 : 0.078)), szer = D * (teczka ? 0.8 : 0.66); var t = T(_podpis.Replace('\n', ' '), p); t.LineHeight = p * 1.18; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = teczka ? null : TloDymka, Padding = new Thickness(9, 3, 9, 4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, D * 0.1), Child = new Przewijany(t, szer, p * 2.36 + 1) }); if (teczka) { t.Foreground = Brushes.White; t.TextAlignment = TextAlignment.Center; } }
            if (Sieciowa) g.Children.Add(ZnakS(Math.Max(16, D * 0.17), D * 0.14, D * 0.12)); Content = g;
        }
        // pismo tak duże, żeby najdłuższe słowo zmieściło się w całości
        internal static double Miesci(string t, double pismo, double szer) { int n = 1; foreach (var s in t.Split(' ', '\n', '-')) n = Math.Max(n, s.Length); return Math.Max(10, Math.Min(pismo, szer / (n * 0.6))); }
        internal Kolo Sam(string t, double pismo) { pismo = Miesci(t, pismo, D * 0.84); var x = T(t, pismo); x.MaxWidth = D * 0.88; Content = x; return this; }

        internal void Postaw(Canvas c, Point p) { Srodek = p; Canvas.SetLeft(this, p.X - D / 2); Canvas.SetTop(this, p.Y - D / 2); c.Children.Add(this); }
        // to samo koło miało przed chwilą inną wielkość: zmienia ją płynnie
        internal void Rosnij(double od) { var a = new DoubleAnimation(od, 1, TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }; _s.BeginAnimation(ScaleTransform.ScaleXProperty, a); _s.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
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
        // podniesione koło jest większe - widać, że trzymam je w ręku
        internal void Unies(bool tak) { foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) _s.BeginAnimation(p, new DoubleAnimation(tak ? 1.14 : 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }
        internal void Dosun(double x) => _t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, 0, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });   // z przesunięcia na swoje miejsce
        internal void Przesun(double x, double y) { _t.BeginAnimation(TranslateTransform.XProperty, null); _t.BeginAnimation(TranslateTransform.YProperty, null); _t.X = x; _t.Y = y; }

        // rysunek miejsca z Rysunki.cs
        internal static ImageSource Rysunek(string m)
        {
            if ((Rysunki.Dane.ContainsKey(m) || m.Length > 1 && Rysunki.Dane.ContainsKey(m.Substring(0, m.Length - 1))) && Zestaw.Daj(m) is ImageSource re) return re;
            if (m.StartsWith("folder:", StringComparison.Ordinal) || m.StartsWith("kosz:", StringComparison.Ordinal)) return WygladFolderow.Rysunek(m); if (m.StartsWith("kokpit-", StringComparison.Ordinal)) return Okno.ObrazKokpitu(m[7] - '0'); if (m.StartsWith("kc-", StringComparison.Ordinal)) return KulaCentralna.Miniatura(m[3] - '0'); if (m.StartsWith("pl-", StringComparison.Ordinal)) return WygladPlanet.Miniatura(int.Parse(m.Substring(3))); if (m.StartsWith("t-", StringComparison.Ordinal)) return TloKosmosu.Miniatura(int.Parse(m.Substring(2))); if (m.StartsWith("k-", StringComparison.Ordinal)) return _gotowe.TryGetValue(m, out var ku) ? ku : _gotowe[m] = KursorOrbita.Ikona(m[2] - '0'); if (_gotowe.TryGetValue(m, out var jest)) return jest; if (!Rysunki.Dane.TryGetValue(m, out var l)) { if (m.Length < 2 || !Rysunki.Dane.TryGetValue(m.Substring(0, m.Length - 1), out var pod) || !Rysunki.Dane.TryGetValue(m.Substring(m.Length - 1), out var znaczek)) return null; l = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(pod, znaczek)); } var g = new DrawingGroup();
            g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(82, 125, 236, 210))));
            foreach (var w in l)
            {
                var c = w.Split('|'); Brush Br(string s) => s == "" ? null : (Brush)new BrushConverter().ConvertFromInvariantString(s);
                var p = c[1] == "" ? null : new Pen(Br(c[1]), Liczba(c[2])) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (p != null && c[3] != "") p.DashStyle = new DashStyle(Array.ConvertAll(c[3].Split(' '), x => Liczba(x) / p.Thickness), 0);
                var k = Geometry.Parse(c[5]).Clone(); if (c[4] != "") k.Transform = new MatrixTransform(Matrix.Parse(c[4])); g.Children.Add(new GeometryDrawing(Br(c[0]), p, k));
            }
            g.ClipGeometry = new RectangleGeometry(new Rect(82, 100, 236, 235)); var i = new DrawingImage(g); i.Freeze(); _gotowe[m] = i; return i;
        }
        static readonly System.Collections.Generic.Dictionary<string, ImageSource> _gotowe = new System.Collections.Generic.Dictionary<string, ImageSource>();   // rysunek składany raz
        static double Liczba(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
