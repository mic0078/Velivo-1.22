// 🎨 Wygląd Velivo dla Echo Sync (WPF, zatwierdzona makieta dokumentacja/makieta-echosync.html, wariant B):
// tapeta, półprzezroczyste karty, własne szablony każdej kontrolki - najechanie, zaznaczenie i stan wyłączony w kolorach Velivo, nigdy domyślne Windows.
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MojSync
{
    static class S
    {
        static SolidColorBrush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        internal static readonly Brush Tlo = Velivo.VelivoTlo.Tlo(), Karta = Velivo.VelivoTlo.Karta, Pole = Velivo.VelivoTlo.Pole, Linia = Velivo.VelivoTlo.Linia,
            Tekst = Velivo.VelivoTlo.Tekst, Szary = Velivo.VelivoTlo.Szary, Najechane = Velivo.VelivoTlo.Najechane, Zaznaczone = Velivo.VelivoTlo.Zaznaczone,
            Akcent = B(0xFF, 0x6A, 0x3B, 0xE0), AkcentJasny = B(0xFF, 0x8B, 0x6B, 0xF0), AkcentNajechany = B(0xFF, 0x7C, 0x4F, 0xF0), RamkaZazn = B(0xFF, 0x6E, 0x61, 0xC9),
            Przycisk = B(0x14, 0xFF, 0xFF, 0xFF), KartaRamka = B(0x24, 0xFF, 0xFF, 0xFF), Kreska = B(0x1F, 0xFF, 0xFF, 0xFF),
            Ok = B(0xFF, 0x86, 0xEF, 0xAC), Zle = B(0xFF, 0xFC, 0xA5, 0xA5), Uwaga = B(0xFF, 0xFC, 0xD3, 0x4D), Nieb = B(0xFF, 0x9C, 0xC3, 0xFF),
            Menu = B(0xFF, 0x26, 0x22, 0x3C), MenuNajechane = B(0xFF, 0x4C, 0x38, 0x8C), Bursztyn = B(0xCC, 0x46, 0x38, 0x18);
        internal static readonly Color KAkcent = Color.FromRgb(0x6A, 0x3B, 0xE0), KTurkus = Color.FromRgb(0x2D, 0xD4, 0xBF);
        internal static readonly FontFamily Czcionka = new FontFamily("Segoe UI"), Mono = new FontFamily("Consolas");

        static Binding Z(string w) => new Binding(w) { RelativeSource = RelativeSource.TemplatedParent };

        internal static TextBlock Txt(string t, double size = 13, Brush c = null, bool bold = false, bool zawijaj = false) =>
            new TextBlock { Text = t, FontSize = size, Foreground = c ?? Tekst, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = zawijaj ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = zawijaj ? TextTrimming.None : TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

        internal static Border KartaB(UIElement w, Thickness? pad = null) => new Border { Background = Karta, BorderBrush = KartaRamka, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = pad ?? new Thickness(10), Child = w };

        // ---------- przyciski
        static ControlTemplate SzablonPrzycisku(Brush najechane)
        {
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, Z("Background")); bd.SetBinding(Border.BorderBrushProperty, Z("BorderBrush"));
            bd.SetBinding(Border.BorderThicknessProperty, Z("BorderThickness")); bd.SetBinding(Border.PaddingProperty, Z("Padding"));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetBinding(ContentPresenter.HorizontalAlignmentProperty, Z("HorizontalContentAlignment")); cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp); t.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, najechane, "bd")); t.Triggers.Add(h);
            var p = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true }; p.Setters.Add(new Setter(Border.BackgroundProperty, Zaznaczone, "bd")); t.Triggers.Add(p);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45)); t.Triggers.Add(off);
            return t;
        }
        static readonly ControlTemplate TPrzycisk = SzablonPrzycisku(Najechane), TAkcent = SzablonPrzycisku(AkcentNajechany);

        internal static Button Btn(string t, Action a = null, string tip = null, bool akcent = false)
        {
            var b = new Button { Content = t, Padding = new Thickness(12, 6, 12, 6), Foreground = Tekst, FontSize = 13, Background = akcent ? Akcent : Przycisk, BorderBrush = akcent ? AkcentJasny : Linia, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Template = akcent ? TAkcent : TPrzycisk, ToolTip = tip, HorizontalContentAlignment = HorizontalAlignment.Center };
            if (akcent) b.FontWeight = FontWeights.SemiBold;
            if (a != null) b.Click += (s, e) => a();
            return b;
        }

        // ---------- kratka (kwadrat z ✓ jak w makiecie) i przycisk wyboru
        static ControlTemplate Kratka(bool okragla)
        {
            var t = new ControlTemplate(okragla ? typeof(RadioButton) : typeof(CheckBox));
            var sp = new FrameworkElementFactory(typeof(StackPanel)); sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); sp.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            var box = new FrameworkElementFactory(typeof(Border), "box"); box.SetValue(FrameworkElement.WidthProperty, 16.0); box.SetValue(FrameworkElement.HeightProperty, 16.0);
            box.SetValue(Border.CornerRadiusProperty, new CornerRadius(okragla ? 8 : 4)); box.SetValue(Border.BackgroundProperty, Pole); box.SetValue(Border.BorderBrushProperty, Linia); box.SetValue(Border.BorderThicknessProperty, new Thickness(1)); box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var zn = new FrameworkElementFactory(typeof(TextBlock), "zn"); zn.SetValue(TextBlock.TextProperty, okragla ? "●" : "✓"); zn.SetValue(TextBlock.ForegroundProperty, Brushes.White); zn.SetValue(TextBlock.FontSizeProperty, okragla ? 9.0 : 12.0); zn.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            zn.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); zn.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); zn.SetValue(UIElement.VisibilityProperty, Visibility.Hidden); zn.SetValue(FrameworkElement.MarginProperty, new Thickness(0, -1, 0, 0));
            box.AppendChild(zn); sp.AppendChild(box);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(FrameworkElement.MarginProperty, new Thickness(7, 0, 0, 0)); cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); sp.AppendChild(cp);
            t.VisualTree = sp;
            var on = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true }; on.Setters.Add(new Setter(Border.BackgroundProperty, Akcent, "box")); on.Setters.Add(new Setter(Border.BorderBrushProperty, AkcentJasny, "box")); on.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "zn")); t.Triggers.Add(on);
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BorderBrushProperty, AkcentJasny, "box")); t.Triggers.Add(h);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5)); t.Triggers.Add(off);
            return t;
        }
        internal static CheckBox Chk(string t, string tip = null) => new CheckBox { Content = t, Foreground = Tekst, ToolTip = tip, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        internal static RadioButton Rad(string t, string grupa) => new RadioButton { Content = t, GroupName = grupa, Foreground = Tekst, Cursor = Cursors.Hand, Margin = new Thickness(0, 4, 0, 4) };

        // ---------- pole tekstowe: ramka Velivo, przy pisaniu kolor akcentu (bez systemowego niebieskiego)
        static ControlTemplate SzablonPola()
        {
            var t = new ControlTemplate(typeof(TextBox)); var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetBinding(Border.BackgroundProperty, Z("Background")); bd.SetBinding(Border.BorderBrushProperty, Z("BorderBrush"));
            var sv = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost"); sv.SetBinding(Control.PaddingProperty, Z("Padding")); sv.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); bd.AppendChild(sv); t.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BorderBrushProperty, RamkaZazn, "bd")); t.Triggers.Add(h);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, AkcentJasny, "bd")); t.Triggers.Add(f);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5)); t.Triggers.Add(off);
            return t;
        }
        internal static TextBox Pole_(string tekst = "", string tip = null) => new TextBox { Text = tekst, ToolTip = tip, VerticalContentAlignment = VerticalAlignment.Center, MinHeight = 30 };

        // ---------- menu (podświetlenie fioletowe z jasnym tekstem)
        static ControlTemplate SzablonMenu()
        {
            var t = new ControlTemplate(typeof(ContextMenu)); var bd = new FrameworkElementFactory(typeof(Border)); bd.SetValue(Border.BackgroundProperty, Menu); bd.SetValue(Border.BorderBrushProperty, RamkaZazn); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1)); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); bd.SetValue(Border.PaddingProperty, new Thickness(4));
            bd.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); t.VisualTree = bd; return t;
        }
        static ControlTemplate SzablonPozycji()
        {
            var t = new ControlTemplate(typeof(MenuItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); bd.SetValue(Border.PaddingProperty, new Thickness(12, 6, 18, 6)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.ContentSourceProperty, "Header"); bd.AppendChild(cp); t.VisualTree = bd;
            var hv = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; hv.Setters.Add(new Setter(Border.BackgroundProperty, MenuNajechane, "bd")); t.Triggers.Add(hv);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5)); t.Triggers.Add(off);
            return t;
        }

        // ---------- pasek przewijania: cienki, ciemny (systemowy jasnoszary razi na tapecie)
        static ControlTemplate SzablonPaska()
        {
            var t = new ControlTemplate(typeof(ScrollBar));
            var g = new FrameworkElementFactory(typeof(Grid)); g.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            var tr = new FrameworkElementFactory(typeof(Track), "PART_Track"); tr.SetBinding(Track.OrientationProperty, Z("Orientation"));
            var th = new FrameworkElementFactory(typeof(Thumb)); var tt = new ControlTemplate(typeof(Thumb));
            var tb = new FrameworkElementFactory(typeof(Border), "kciuk"); tb.SetValue(Border.CornerRadiusProperty, new CornerRadius(4)); tb.SetValue(Border.BackgroundProperty, B(0x70, 0xFF, 0xFF, 0xFF)); tb.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
            tt.VisualTree = tb; var th1 = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; th1.Setters.Add(new Setter(Border.BackgroundProperty, B(0xB0, 0xFF, 0xFF, 0xFF), "kciuk")); tt.Triggers.Add(th1);
            th.SetValue(Control.TemplateProperty, tt); tr.AppendChild(th); g.AppendChild(tr); t.VisualTree = g;
            var pion = new Trigger { Property = ScrollBar.OrientationProperty, Value = Orientation.Vertical }; pion.Setters.Add(new Setter(Track.IsDirectionReversedProperty, true, "PART_Track")); t.Triggers.Add(pion);
            return t;
        }

        // ---------- wiersz listy zadań / listy w oknach (najechanie i zaznaczenie Velivo)
        static ControlTemplate SzablonWiersza()
        {
            var t = new ControlTemplate(typeof(ListBoxItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); bd.SetBinding(Border.PaddingProperty, Z("Padding"));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.BorderBrushProperty, Brushes.Transparent); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1)); bd.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); t.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Najechane, "bd")); t.Triggers.Add(h);
            var s = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; s.Setters.Add(new Setter(Border.BackgroundProperty, Zaznaczone, "bd")); s.Setters.Add(new Setter(Border.BorderBrushProperty, RamkaZazn, "bd")); t.Triggers.Add(s);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55)); t.Triggers.Add(off);
            return t;
        }

        // ---------- tabela (ListView + GridView): wiersz z kolumnami (GridViewRowPresenter), nagłówek z uchwytem zmiany szerokości (PART_HeaderGripper)
        static ControlTemplate SzablonWierszaTabeli()
        {
            var t = new ControlTemplate(typeof(ListViewItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.PaddingProperty, new Thickness(0, 2, 0, 2));
            var rp = new FrameworkElementFactory(typeof(GridViewRowPresenter)); rp.SetBinding(GridViewRowPresenter.ColumnsProperty, new Binding { Path = new PropertyPath(GridView.ColumnCollectionProperty), RelativeSource = RelativeSource.TemplatedParent });
            bd.AppendChild(rp); t.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Najechane, "bd")); t.Triggers.Add(h);
            var s = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; s.Setters.Add(new Setter(Border.BackgroundProperty, Zaznaczone, "bd")); t.Triggers.Add(s);
            return t;
        }
        static ControlTemplate SzablonNaglowka()
        {
            var t = new ControlTemplate(typeof(GridViewColumnHeader));
            var g = new FrameworkElementFactory(typeof(Grid));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.BackgroundProperty, B(0xFF, 0x1A, 0x18, 0x30)); bd.SetValue(Border.BorderBrushProperty, Kreska); bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 1, 1)); bd.SetValue(Border.PaddingProperty, new Thickness(8, 5, 8, 5));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left); bd.AppendChild(cp); g.AppendChild(bd);
            var gr = new FrameworkElementFactory(typeof(Thumb), "PART_HeaderGripper"); gr.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right); gr.SetValue(FrameworkElement.WidthProperty, 8.0); gr.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, -4, 0)); gr.SetValue(FrameworkElement.CursorProperty, Cursors.SizeWE);
            var gt = new ControlTemplate(typeof(Thumb)); var gb = new FrameworkElementFactory(typeof(Border)); gb.SetValue(Border.BackgroundProperty, Brushes.Transparent); gt.VisualTree = gb; gr.SetValue(Control.TemplateProperty, gt);
            g.AppendChild(gr); t.VisualTree = g;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Najechane, "bd")); t.Triggers.Add(h);
            return t;
        }

        static ControlTemplate SzablonPodpowiedzi()
        {
            var t = new ControlTemplate(typeof(ToolTip)); var bd = new FrameworkElementFactory(typeof(Border)); bd.SetValue(Border.BackgroundProperty, Menu); bd.SetValue(Border.BorderBrushProperty, RamkaZazn); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1)); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.PaddingProperty, new Thickness(9, 6, 9, 6));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); bd.AppendChild(cp); t.VisualTree = bd; return t;
        }

        static Style Styl(Type typ, params Setter[] s) { var st = new Style(typ); foreach (var x in s) st.Setters.Add(x); return st; }

        // style domyślne całego programu - w zasobach aplikacji, więc dostają je też okna dialogowe i menu (każdy nowy element dostaje wygląd Velivo bez pamiętania o tym)
        internal static void Zasoby(ResourceDictionary r)
        {
            r[typeof(TextBox)] = Styl(typeof(TextBox), new Setter(Control.TemplateProperty, SzablonPola()), new Setter(Control.BackgroundProperty, Pole), new Setter(Control.BorderBrushProperty, Linia), new Setter(Control.ForegroundProperty, Tekst),
                new Setter(TextBoxBase.CaretBrushProperty, Tekst), new Setter(TextBoxBase.SelectionBrushProperty, Akcent), new Setter(Control.PaddingProperty, new Thickness(6, 4, 6, 4)), new Setter(Control.FontSizeProperty, 13.0));
            r[typeof(CheckBox)] = Styl(typeof(CheckBox), new Setter(Control.TemplateProperty, Kratka(false)), new Setter(Control.ForegroundProperty, Tekst));
            r[typeof(RadioButton)] = Styl(typeof(RadioButton), new Setter(Control.TemplateProperty, Kratka(true)), new Setter(Control.ForegroundProperty, Tekst));
            r[typeof(ContextMenu)] = Styl(typeof(ContextMenu), new Setter(Control.TemplateProperty, SzablonMenu()), new Setter(Control.ForegroundProperty, Tekst), new Setter(ContextMenu.HasDropShadowProperty, true));
            r[typeof(MenuItem)] = Styl(typeof(MenuItem), new Setter(Control.TemplateProperty, SzablonPozycji()), new Setter(Control.ForegroundProperty, Tekst), new Setter(Control.FontSizeProperty, 13.0));
            var sep = new ControlTemplate(typeof(Separator)); var sb = new FrameworkElementFactory(typeof(Border)); sb.SetValue(FrameworkElement.HeightProperty, 1.0); sb.SetValue(Border.BackgroundProperty, Kreska); sb.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 4)); sep.VisualTree = sb;
            r[typeof(Separator)] = Styl(typeof(Separator), new Setter(Control.TemplateProperty, sep));
            r[typeof(ScrollBar)] = Styl(typeof(ScrollBar), new Setter(Control.TemplateProperty, SzablonPaska()), new Setter(FrameworkElement.MinWidthProperty, 10.0), new Setter(FrameworkElement.MinHeightProperty, 10.0), new Setter(FrameworkElement.WidthProperty, double.NaN));
            r[typeof(ListBoxItem)] = Styl(typeof(ListBoxItem), new Setter(Control.TemplateProperty, SzablonWiersza()), new Setter(Control.ForegroundProperty, Tekst), new Setter(Control.PaddingProperty, new Thickness(9, 6, 9, 6)), new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            r[typeof(ListViewItem)] = Styl(typeof(ListViewItem), new Setter(Control.TemplateProperty, SzablonWierszaTabeli()), new Setter(Control.ForegroundProperty, new Binding("Kolor")), new Setter(Control.FontWeightProperty, new Binding("Waga")));
            r[typeof(GridViewColumnHeader)] = Styl(typeof(GridViewColumnHeader), new Setter(Control.TemplateProperty, SzablonNaglowka()), new Setter(Control.ForegroundProperty, Szary), new Setter(Control.FontSizeProperty, 12.0), new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            r[typeof(ToolTip)] = Styl(typeof(ToolTip), new Setter(Control.TemplateProperty, SzablonPodpowiedzi()), new Setter(Control.ForegroundProperty, Tekst), new Setter(Control.FontSizeProperty, 12.5));
            r[SystemColors.ControlBrushKey] = Karta;   // róg między paskami przewijania (systemowo jasnoszary kwadrat)
        }

        // lista bez systemowego szablonu (Windows maluje wyłączoną listę na biało - np. w trakcie synchronizacji)
        static ControlTemplate SzablonListy()
        {
            var t = new ControlTemplate(typeof(ListBox)); var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetBinding(Border.BackgroundProperty, Z("Background")); bd.SetBinding(Border.BorderBrushProperty, Z("BorderBrush")); bd.SetBinding(Border.BorderThicknessProperty, Z("BorderThickness"));
            var sv = new FrameworkElementFactory(typeof(ScrollViewer)); sv.SetValue(UIElement.FocusableProperty, false); sv.SetBinding(Control.PaddingProperty, Z("Padding"));
            sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); bd.AppendChild(sv); t.VisualTree = bd;
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.6)); t.Triggers.Add(off);
            return t;
        }
        internal static readonly ControlTemplate TLista = SzablonListy();
        internal static ListBox Lista() => new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Tekst, Template = TLista };

        internal static ListView Tabela() => new ListView { Background = Pole, BorderBrush = Kreska, BorderThickness = new Thickness(1), Foreground = Tekst, FontSize = 12.5 };

        internal static GridViewColumn Kolumna(string naglowek, string pole, double szer, bool doPrawej = false)
        {
            var k = new GridViewColumn { Header = naglowek, Width = szer };
            var f = new FrameworkElementFactory(typeof(TextBlock)); f.SetBinding(TextBlock.TextProperty, new Binding(pole)); f.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            if (doPrawej) f.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            k.CellTemplate = new DataTemplate { VisualTree = f };
            return k;
        }

        // ---------- okno: tapeta, czcionka, ciemny pasek tytułu (Windows 10 2004+ / 11)
        internal static void Okno(Window w)
        {
            w.Background = Tlo; w.Foreground = Tekst; w.FontFamily = Czcionka; w.FontSize = 13;
            try { w.Icon = Program.IkonaWpf(); } catch (Exception) { }
            w.SourceInitialized += (s, e) =>
            {
                try { int on = 1; var h = new WindowInteropHelper(w).Handle; if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4); } catch (Exception) { }
            };
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    }

    // ▾ wybór z listy (zamiast systemowego ComboBox, którego rozwinięta lista jest biała): przycisk + menu Velivo z ✓ przy bieżącej pozycji
    sealed class Wybor : Button
    {
        readonly string[] pozycje; int idx = -1; readonly TextBlock tekst;
        public event Action Zmiana;
        public Wybor(string[] pozycje, double szer = 0)
        {
            this.pozycje = pozycje;
            Style = null; Template = S.Btn("").Template; Background = S.Pole; BorderBrush = S.Linia; BorderThickness = new Thickness(1); Foreground = S.Tekst; Padding = new Thickness(9, 5, 9, 5); Cursor = Cursors.Hand; HorizontalContentAlignment = HorizontalAlignment.Stretch;
            if (szer > 0) Width = szer;
            var g = new DockPanel(); var st = S.Txt("▾", 12, S.Szary); DockPanel.SetDock(st, Dock.Right); st.Margin = new Thickness(8, 0, 0, 0); g.Children.Add(st);
            tekst = S.Txt(""); g.Children.Add(tekst); Content = g;
            Click += (s, e) =>
            {
                var m = new ContextMenu { PlacementTarget = this, Placement = PlacementMode.Bottom, MinWidth = ActualWidth };
                for (int i = 0; i < this.pozycje.Length; i++)
                {
                    int k = i; var mi = new MenuItem { Header = (i == idx ? "✓  " : "     ") + this.pozycje[i] };
                    mi.Click += (a, b) => { if (k == idx) return; Ustaw(k); Zmiana?.Invoke(); };
                    m.Items.Add(mi);
                }
                m.IsOpen = true;
            };
        }
        public int Indeks { get => idx; set => Ustaw(value); }
        void Ustaw(int i) { idx = Math.Max(-1, Math.Min(pozycje.Length - 1, i)); tekst.Text = idx >= 0 ? pozycje[idx] : ""; }
    }
}
