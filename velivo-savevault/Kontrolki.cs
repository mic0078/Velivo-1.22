using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VelivoSaveVault
{
    // kontrolki w stylu Velivo (te same co w Velivo Kopia): własne szablony, bez białego tła Windows
    static class K
    {
        internal const string IkPtaszek = "M5,12.5 L10,17.5 L19,7";
        internal static readonly Brush Win = Velivo.VelivoTlo.Tlo(), Card = Velivo.VelivoTlo.K(0xA8, 0x0C, 0x12, 0x24), Line = Velivo.VelivoTlo.K(0x2B, 0xFF, 0xFF, 0xFF), Fg = Velivo.VelivoTlo.Tekst, Dim = B(0xC6, 0xCD, 0xEA),
            Ok = B(0x4A, 0xDE, 0x80), Warn = B(0xFF, 0xC0, 0x4D), Hot = B(0xF8, 0x71, 0x71), Turkus = B(0x22, 0xB8, 0xD4), Wybrane = B(0x0D, 0x5C, 0x73), Jasna = B(0x2D, 0xD4, 0xE4), Fiolet = B(0x3A, 0x2A, 0x78), FioletLinia = B(0x8F, 0x7B, 0xEA), Najechane = Velivo.VelivoTlo.K(0x22, 0xFF, 0xFF, 0xFF);
        internal static readonly Brush Grad = new LinearGradientBrush(Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0x0E, 0x9F, 0xB5), 0);
        internal static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        internal static TextBlock T(string t, double size = 14, Brush fg = null, FontWeight? w = null) => new TextBlock { Text = t, FontSize = size, Foreground = fg ?? Fg, FontWeight = w ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        internal static TextBlock Linijka(string t, double size, Brush fg, FontWeight? w = null) { var x = T(t, size, fg, w); x.TextWrapping = TextWrapping.NoWrap; x.TextTrimming = TextTrimming.CharacterEllipsis; return x; }
        internal static Viewbox Ikona(string d, double size = 18)
        {
            var c = new Canvas { Width = 24, Height = 24 }; c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Stroke = Brushes.White, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
            return new Viewbox { Width = size, Height = size, Child = c };
        }
        internal static Border Karta(UIElement e, double gora = 0) => new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, gora, 0, 0), Child = e };
        internal static StackPanel Tytul(string t, string ikona = null, Brush kolo = null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            if (ikona != null) sp.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = kolo, Margin = new Thickness(0, 0, 10, 0), Child = Ikona(ikona) });
            var x = T(t, 17, Fg, FontWeights.SemiBold); x.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(x); return sp;
        }
        // własne szablony kontrolek (bez białego tła Windows po najechaniu / wyłączeniu)
        internal static ControlTemplate Szablon(Type typ, Brush tlo, Brush ramka, Brush najechane, double promien, Thickness wnetrze, HorizontalAlignment wyrownanie, Brush zazn = null, Brush zaznRamka = null)
        {
            var bd = new FrameworkElementFactory(typeof(Border), "b"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(promien)); bd.SetValue(Border.PaddingProperty, wnetrze);
            bd.SetValue(Border.BackgroundProperty, tlo); bd.SetValue(Border.BorderBrushProperty, ramka); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, wyrownanie); cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); bd.AppendChild(cp);
            var tpl = new ControlTemplate(typ) { VisualTree = bd };
            var na = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; if (najechane == null) na.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85)); else na.Setters.Add(new Setter(Border.BackgroundProperty, najechane, "b")); tpl.Triggers.Add(na);
            if (zazn != null) { var z = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true }; z.Setters.Add(new Setter(Border.BackgroundProperty, zazn, "b")); z.Setters.Add(new Setter(Border.BorderBrushProperty, zaznRamka, "b")); tpl.Triggers.Add(z); }
            var wy = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; wy.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45)); tpl.Triggers.Add(wy);
            return tpl;
        }
        internal static Button Btn(string t, Action a, bool duzy = false, bool glowny = false, bool usuwa = false)
        {
            var b = new Button { Content = T(t, duzy ? 17 : 14, Fg, FontWeights.SemiBold), Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 10, 0), HorizontalAlignment = HorizontalAlignment.Left,
                Template = Szablon(typeof(Button), glowny ? Grad : usuwa ? B(0xA3, 0x30, 0x3F) : Fiolet, glowny ? Jasna : usuwa ? B(0xF0, 0x80, 0x8C) : FioletLinia, null, duzy ? 12 : 10, duzy ? new Thickness(24, 10, 24, 11) : new Thickness(12, 6, 12, 7), HorizontalAlignment.Center) };
            b.Click += (s, e) => a(); return b;
        }
        // pole wyboru: kwadrat z ptaszkiem i dowolna treść obok
        internal static CheckBox Ptaszek(UIElement tresc, bool wl, Action<bool> zmiana)
        {
            var zn = Ikona(IkPtaszek, 17); var kw = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Child = zn };
            var d = new DockPanel(); DockPanel.SetDock(kw, Dock.Left); d.Children.Add(kw); d.Children.Add(tresc);
            var cb = new CheckBox { Content = d, IsChecked = wl, Cursor = System.Windows.Input.Cursors.Hand, Template = Szablon(typeof(CheckBox), Brushes.Transparent, Brushes.Transparent, Najechane, 8, new Thickness(4, 0, 4, 0), HorizontalAlignment.Stretch) };
            void Rysuj() { bool on = cb.IsChecked == true; zn.Visibility = on ? Visibility.Visible : Visibility.Hidden; kw.Background = on ? B(0x0E, 0x9F, 0xB5) : Brushes.Transparent; kw.BorderBrush = on ? Turkus : B(0x8F, 0x9A, 0xC4); }
            Rysuj(); cb.Checked += (s, e) => Rysuj(); cb.Unchecked += (s, e) => Rysuj(); cb.Click += (s, e) => zmiana(cb.IsChecked == true); return cb;
        }
        // lista wyboru w stylu Velivo: przycisk z bieżącym wyborem, kliknięcie - menu z listą
        internal static Button Lista(string[] items, int sel, Action<int> zmiana)
        {
            sel = Math.Max(0, Math.Min(items.Length - 1, sel));
            Button b = null; b = Btn(items[sel] + " ▾", () => { b.ContextMenu.PlacementTarget = b; b.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; b.ContextMenu.IsOpen = true; }); b.Margin = new Thickness(0, 0, 8, 0);
            var ramka = new FrameworkElementFactory(typeof(Border)); ramka.SetValue(Border.BackgroundProperty, B(0x24, 0x1C, 0x48)); ramka.SetValue(Border.BorderBrushProperty, FioletLinia); ramka.SetValue(Border.BorderThicknessProperty, new Thickness(1)); ramka.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); ramka.SetValue(Border.PaddingProperty, new Thickness(4));
            var sv = new FrameworkElementFactory(typeof(ScrollViewer)); sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto); sv.SetValue(FrameworkElement.MaxHeightProperty, 330.0); sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); ramka.AppendChild(sv);
            var cm = new ContextMenu { HasDropShadow = false, Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = ramka } }; cm.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Pasek());
            for (int i = 0; i < items.Length; i++)
            {
                int k = i; var bd = new FrameworkElementFactory(typeof(Border), "b"); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.PaddingProperty, new Thickness(12, 6, 18, 6));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.ContentSourceProperty, "Header"); bd.AppendChild(cp);
                var tpl = new ControlTemplate(typeof(MenuItem)) { VisualTree = bd }; var na = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; na.Setters.Add(new Setter(Border.BackgroundProperty, Wybrane, "b")); tpl.Triggers.Add(na);
                var mi = new MenuItem { Header = T(items[i], 14), Template = tpl };
                mi.Click += (s, e) => { ((TextBlock)b.Content).Text = items[k] + " ▾"; zmiana(k); };
                cm.Items.Add(mi);
            }
            b.ContextMenu = cm; return b;
        }
        // wąski pasek przewijania w kolorach Velivo (tylko długie listy, w swojej ramce)
        internal static Style Pasek() => (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'><Setter Property='Width' Value='12'/><Setter Property='MinWidth' Value='12'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#8F7BEA' CornerRadius='4' Margin='3,0,1,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");
        internal static ScrollViewer Przewijane(UIElement e) { var sv = new ScrollViewer { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; sv.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Pasek()); return sv; }
        internal static Grid Siatka(params double[] wys) { var g = new Grid(); foreach (var h in wys) g.RowDefinitions.Add(new RowDefinition { Height = h < 0 ? new GridLength(-h, GridUnitType.Star) : new GridLength(h) }); return g; }
        internal static void Dodaj(Grid g, UIElement e, int rzad, int kol = 0) { Grid.SetRow(e, rzad); Grid.SetColumn(e, kol); g.Children.Add(e); }

        // układ okien i pytań - wspólne dla programów Velivo Gaming Machine
        internal static readonly System.Globalization.CultureInfo Kult = System.Globalization.CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL");
        internal static StackPanel Dwa(string gora, string dol, double size = 15, Thickness? m = null, Brush kolor = null) { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = m ?? new Thickness() }; sp.Children.Add(Linijka(gora, size, kolor ?? Fg, FontWeights.SemiBold)); var d = Linijka(dol, 12.5, Dim); d.ToolTip = dol; sp.Children.Add(d); return sp; }
        // ⏳ klepsydra: piasek przesypuje się 2 s, potem obrót. Animacja istnieje tylko wtedy, gdy element widać; Stoi = przerwane
        internal sealed class Klepsydra : Viewbox
        {
            readonly RotateTransform obrot = new RotateTransform(0, 12, 12); readonly TranslateTransform gora = new TranslateTransform(), dol = new TranslateTransform(0, 6.5); readonly System.Windows.Shapes.Path struga; bool stoi, chodzi;
            internal Klepsydra(double d)
            {
                Width = Height = d; VerticalAlignment = VerticalAlignment.Center; Brush piasek = B(0xFF, 0xD1, 0x66); System.Windows.Shapes.Path P(string g, Brush w, Brush k) => new System.Windows.Shapes.Path { Data = Geometry.Parse(g), Fill = w, Stroke = k, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                var szklo = Geometry.Parse("M7.6,4 H16.4 V6.2 C16.4,8.9 12.7,10.4 12.5,12 C12.7,13.6 16.4,15.1 16.4,17.8 V20 H7.6 V17.8 C7.6,15.1 11.3,13.6 11.5,12 C11.3,10.4 7.6,8.9 7.6,6.2 Z"); var wn = new Canvas { Width = 24, Height = 24, Clip = szklo };
                var a = P("M5,5.2 H19 V12.2 H5 Z", piasek, null); a.RenderTransform = gora; var b = P("M5,14.5 H19 V20.5 H5 Z", piasek, null); b.RenderTransform = dol; struga = P("M11.6,11 H12.4 V20.5 H11.6 Z", piasek, null); wn.Children.Add(a); wn.Children.Add(b); wn.Children.Add(struga);
                var c = new Canvas { Width = 24, Height = 24, RenderTransform = obrot }; c.Children.Add(wn); c.Children.Add(P("M5.5,3.2 H18.5 M5.5,20.8 H18.5 M7,3.5 V6.2 C7,9.2 10.9,10.5 10.9,12 S7,14.8 7,17.8 V20.5 M17,3.5 V6.2 C17,9.2 13.1,10.5 13.1,12 S17,14.8 17,17.8 V20.5", null, Brushes.White)); Child = c; IsVisibleChanged += (s, e) => Ustaw(); Loaded += (s, e) => Ustaw(); Unloaded += (s, e) => Ustaw();
            }
            internal bool Stoi { set { if (stoi == value) return; stoi = value; Ustaw(); } }
            void Ustaw()
            {
                bool on = IsVisible && IsLoaded && !stoi; if (on == chodzi) return; chodzi = on;
                System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames A(double z, double doo, double pocz, double kon) { var x = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(2.6), RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }; foreach (var (w, t) in new[] { (z, 0.0), (z, pocz), (doo, kon), (doo, 1.0) }) x.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(w, System.Windows.Media.Animation.KeyTime.FromPercent(t))); System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(x, 30); return x; }
                obrot.BeginAnimation(RotateTransform.AngleProperty, on ? A(0, 180, 0.8, 1) : null); gora.BeginAnimation(TranslateTransform.YProperty, on ? A(0, 7, 0, 0.78) : null); dol.BeginAnimation(TranslateTransform.YProperty, on ? A(6.5, 0, 0, 0.78) : null); struga.BeginAnimation(UIElement.OpacityProperty, on ? A(1, 0, 0.74, 0.78) : null);
                if (!on) { gora.Y = 3.5; dol.Y = 3.2; }
            }
        }
        // koło w pasku stanu: ikona, a podczas pracy klepsydra
        internal sealed class KoloStanu : Border
        {
            readonly Grid g = new Grid(); readonly Klepsydra k = new Klepsydra(22) { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center }; UIElement ik; string teraz;
            internal KoloStanu(string ikona) { Width = Height = 32; CornerRadius = new CornerRadius(16); VerticalAlignment = VerticalAlignment.Center; Child = g; g.Children.Add(k); Ustaw(ikona, Turkus); }
            internal void Ustaw(string ikona, Brush kolor) { Background = kolor; k.Visibility = Visibility.Collapsed; if (teraz != ikona) { if (ik != null) g.Children.Remove(ik); teraz = ikona; g.Children.Add(ik = Ikona(ikona, 18.5)); } ik.Visibility = Visibility.Visible; }
            internal void Pracuje(bool stoi = false) { Background = stoi ? B(0xB4, 0x7A, 0x12) : B(0x0E, 0x9F, 0xB5); ik.Visibility = Visibility.Collapsed; k.Stoi = stoi; k.Visibility = Visibility.Visible; }
        }
        internal const string IkOk = "M5,12.5 L9.5,17 L19,7.5";
        internal static Border Kolo(string ikona, Brush kolor, double d = 32) => new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), Background = kolor, Child = Ikona(ikona, d * 0.58), VerticalAlignment = VerticalAlignment.Center };
        internal static Button Maly(string t, Action a, bool glowny = false) { var b = Btn(t, a, false, glowny); b.VerticalAlignment = VerticalAlignment.Center; ((TextBlock)b.Content).FontSize = 13; return b; }
        internal static Grid Kolumny(params UIElement[] el) { var g = new Grid { Margin = new Thickness(18, 0, 18, 0) }; for (int i = 0; i < el.Length; i++) { if (i > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); g.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(g, el[i], 0, i * 2); } return g; }
        internal static DockPanel Stopka() => new DockPanel { Margin = new Thickness(18, 0, 18, 8) };
        internal static T1 WPrawo<T1>(T1 e) where T1 : FrameworkElement { DockPanel.SetDock(e, Dock.Right); e.VerticalAlignment = VerticalAlignment.Center; return e; }
        internal static string Mb(long b) => b < 100L << 10 ? "< " + 0.1.ToString(Kult) + " MB" : b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", Kult) + " GB" : (b / 1048576.0).ToString(b < 10L << 20 ? "0.0" : "0", Kult) + " MB";
        internal static void Napis(TextBlock t, string s) { t.Text = s; t.ToolTip = s; }
        internal static void Zaznacz(CheckBox c, bool on) { if (c.IsChecked == on) return; c.IsChecked = on; }
        internal static RadioButton Kropka(string grupa, string t, string o, Action a)
        {
            var kr = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = Brushes.White }; var k = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 10, 0), Child = kr, VerticalAlignment = VerticalAlignment.Center };
            var d = new DockPanel(); d.Children.Add(k); if (o == null) { var x = T(t, 14.5); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); } else { var x = Dwa(t, o, 14.5); ((TextBlock)x.Children[0]).FontWeight = FontWeights.Normal; ((TextBlock)x.Children[1]).TextWrapping = TextWrapping.Wrap; d.Children.Add(x); }
            var r = new RadioButton { Content = d, GroupName = grupa, Cursor = Cursors.Hand, MinHeight = 28, Margin = new Thickness(0, 2, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, Brushes.Transparent, Najechane, 8, new Thickness(4, 1, 4, 1), HorizontalAlignment.Stretch) };
            void Rys() { bool on = r.IsChecked == true; kr.Visibility = on ? Visibility.Visible : Visibility.Hidden; k.Background = on ? B(0x0E, 0x9F, 0xB5) : Brushes.Transparent; k.BorderBrush = on ? Turkus : B(0x8F, 0x9A, 0xC4); }
            r.Checked += (s, e) => { Rys(); a?.Invoke(); }; r.Unchecked += (s, e) => Rys(); Rys(); return r;
        }
        // przyciski: (napis, wynik, główny, usuwa); zamknięcie okna = wynik 0
        internal static int Okienko(Window win, string nazwa, string tytul, FrameworkElement tresc, double szer, double wys, params (string t, int w, bool gl, bool us)[] b)
        {
            int wynik = 0; bool widac = win.IsVisible;
            var o = new Window { Title = nazwa, Icon = win.Icon, Width = Math.Min(szer, SystemParameters.WorkArea.Width - 20), Height = Math.Min(wys, SystemParameters.WorkArea.Height - 20), ResizeMode = ResizeMode.NoResize, ShowInTaskbar = !widac, Topmost = !widac, Background = Win, WindowStartupLocation = widac ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen };
            if (widac) o.Owner = win.OwnedWindows.OfType<Window>().LastOrDefault(x => x.IsVisible) ?? win;
            var g = Siatka(62, -1, 70); g.Width = szer - 16; g.Height = wys - 39; var ty = Linijka(tytul, 20, Fg, FontWeights.SemiBold); ty.Margin = new Thickness(24, 0, 24, 0); ty.VerticalAlignment = VerticalAlignment.Center; Dodaj(g, ty, 0);
            var k = Karta(tresc); k.Margin = new Thickness(24, 0, 24, 0); Dodaj(g, k, 1);
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            foreach (var x in b) { var y = x; var bt = Btn(y.t, () => { wynik = y.w; o.Close(); }, false, y.gl, y.us); bt.IsDefault = y.gl; bt.IsCancel = y.w == 0; r.Children.Add(bt); } Dodaj(g, r, 2);
            o.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; o.ShowDialog(); return wynik;
        }
        internal static TextBlock Tekst(string t) { var x = T(t, 15); x.VerticalAlignment = VerticalAlignment.Center; return x; }
        internal static double Wysokosc(string t) => Math.Min(520, 200 + 21 * t.Split('\n').Sum(x => 1 + x.Length / 68));
    }
}
