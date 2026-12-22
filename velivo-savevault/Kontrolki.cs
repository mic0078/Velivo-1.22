using System;
using System.Windows;
using System.Windows.Controls;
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
    }
}
