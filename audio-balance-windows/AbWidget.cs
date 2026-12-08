using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Velivo
{
    // 📌 widżet na pulpicie (makieta właściciela 2026-12-08, `dokumentacja/makieta-audiobalance-widzet.html`): okrągły - góra pierścienia = 0 dB, łuk w prawo = podgłaśnia, w lewo = ścisza (właściciel);
    //    w środku korekta (dB) i wynik (LUFS); wielkość płynnie (Ctrl + kółko albo suwak w menu), kółko - przezroczystość, przeciąganie, menu, dwuklik = okno programu
    sealed class AbWidget
    {
        readonly AbMain m; Window w; double disp;
        public AbWidget(AbMain main) { m = main; }
        public bool Open => w != null;
        // 🧩 Velivo Monitor pokazuje Audio Balance w swojej karcie i na pasku zadań: stan co sekundę do pliku; gdy Monitor go pokazuje - własny widżet schowany
        static readonly string MonDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Monitor");
        int tk;
        public void Tick()
        {
            if (++tk % 10 != 0) return;
            var p = m.Eng.Proc; bool on = m.Eng.Running && p.Raw.ShortTerm > -69;
            string sub = !m.Eng.Running ? L.T("stop") : p.Bypass ? L.T("wył.") : on ? (p.GainDb >= 0 ? "▲+" : "▼") + p.GainDb.ToString("0") : L.T("cisza");
            try { System.IO.Directory.CreateDirectory(MonDir); System.IO.File.WriteAllText(System.IO.Path.Combine(MonDir, "ab-stan.txt"), (on ? Wynik(p).ToString("0.0", CultureInfo.InvariantCulture) : "-") + "\t" + sub + "\t" + (on && p.Pre.Params.IsEnabled ? Math.Min(0, p.Pre.CurrentGainReductionDb).ToString("0.0", CultureInfo.InvariantCulture) : "0") + "\t" + (on ? p.GainDb.ToString("0.0", CultureInfo.InvariantCulture) : "0")); } catch (Exception) { }   // pola: wynik LUFS, podpis, kompresor (dB ≤ 0), podgłaśnianie/ściszanie (dB) - jak wykres pracy w oknie
            bool wMon = false;
            try { var z = System.IO.Path.Combine(MonDir, "ab-w-monitorze.txt"); wMon = System.IO.File.Exists(z) && (DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(z)).TotalSeconds < 4; } catch (Exception) { }
            if (w != null) w.Visibility = wMon ? Visibility.Hidden : Visibility.Visible;
        }

        public void Toggle() { if (w != null) Close(); else Show(); }
        public void Close() { var x = w; w = null; x?.Close(); m.Put("widzet", "0"); }

        // 🎚 korekta, którą Audio Balance teraz daje źródłu: wyrównanie LUFS + kompresor (podbicie i redukcja)
        static double Korekta(AbProcessor p) => p.GainDb + (p.Pre.Params.IsEnabled ? p.Pre.MakeupNowDb + Math.Min(0, p.Pre.CurrentGainReductionDb) : 0);
        static double Wynik(AbProcessor p) => p.Out.Gated10 > -70 ? p.Out.Gated10 : p.Out.ShortTerm;   // ten sam pomiar co kafelek WYNIK w oknie (10 s)
        const double Min = 70, Max = 240;
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        public void Show()
        {
            if (w != null) { w.Show(); w.Activate(); return; }
            m.Put("widzet", "1");
            double S = double.TryParse(m.Get("widzet-r"), NumberStyles.Float, CultureInfo.InvariantCulture, out var r0) ? Math.Max(Min, Math.Min(Max, r0)) : 130;
            w = new Window { Title = "Velivo Audio Balance – widżet", Width = S, Height = S, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = m.Get("widzet-top") != "0", WindowStartupLocation = WindowStartupLocation.Manual };
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop, vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            double px = double.TryParse(m.Get("widzet-x"), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : SystemParameters.WorkArea.Right - S - 20;
            double py = double.TryParse(m.Get("widzet-y"), NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ? y : SystemParameters.WorkArea.Top + 20;
            if (px < vl || px > vr - 40 || py < vt || py > vb - 40) { px = SystemParameters.WorkArea.Right - S - 20; py = SystemParameters.WorkArea.Top + 20; }   // drugi monitor odłączony - widżet wraca na główny ekran, nie ginie poza nim
            w.Left = px; w.Top = py;
            if (double.TryParse(m.Get("widzet-alfa"), NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) w.Opacity = a;
            // rysunek 100 × 100 w Viewbox - pierścień, poświata i liczby rosną razem z widżetem
            var c = new Canvas { Width = 100, Height = 100 };
            c.Children.Add(new Ellipse { Width = 98, Height = 98, Fill = Velivo.VelivoTlo.Tlo(), Stroke = new SolidColorBrush(Color.FromArgb(0x73, 0x7C, 0x5C, 0xFF)), StrokeThickness = 0.8 }); Canvas.SetLeft(c.Children[0], 1); Canvas.SetTop(c.Children[0], 1);
            var tor = new Ellipse { Width = 80, Height = 80, Stroke = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)), StrokeThickness = 5 }; Canvas.SetLeft(tor, 10); Canvas.SetTop(tor, 10); c.Children.Add(tor);
            var seg = new ArcSegment { Size = new Size(40, 40) }; var fig = new PathFigure { StartPoint = new Point(50, 10), IsClosed = false, IsFilled = false }; fig.Segments.Add(seg);
            var luk = new Path { Data = new PathGeometry(new[] { fig }), Stroke = new LinearGradientBrush(Color.FromRgb(0x2E, 0xD3, 0xC6), Color.FromRgb(0x7C, 0x5C, 0xFF), 0), StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x2E, 0xD3, 0xC6), BlurRadius = 7, ShadowDepth = 0, Opacity = 0.9 } };
            c.Children.Add(luk);
            var zielony = B(0x4A, 0xDE, 0x80); var zolty = B(0xFA, 0xCC, 0x15);
            var dbT = new TextBlock { Foreground = zielony, FontSize = 15, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            var lfT = new TextBlock { Foreground = B(0x9A, 0xA3, 0xC0), FontSize = 8, HorizontalAlignment = HorizontalAlignment.Center };
            var mid = new Grid { Width = 100, Height = 100 }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) }; sp.Children.Add(dbT); sp.Children.Add(lfT); mid.Children.Add(sp); c.Children.Add(mid);
            w.Content = new Viewbox { Child = c, Stretch = Stretch.Uniform };
            void Luk(double db, bool widac)
            {
                luk.Visibility = widac ? Visibility.Visible : Visibility.Hidden; if (!widac) return;
                double kat = Math.Max(-150, Math.Min(150, db * 10)); if (Math.Abs(kat) < 0.6) kat = kat < 0 ? -0.6 : 0.6;   // + w prawo, − w lewo; 10° na dB; przy 0 – sama kropka
                double rad = kat * Math.PI / 180; seg.Point = new Point(50 + 40 * Math.Sin(rad), 50 - 40 * Math.Cos(rad)); seg.SweepDirection = kat > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
            }
            void Rozmiar(double ns)
            {
                ns = Math.Round(Math.Max(Min, Math.Min(Max, ns))); double d = (ns - w.Width) / 2; if (Math.Abs(d) < 0.01) return;
                w.Left -= d; w.Top -= d; w.Width = w.Height = ns; m.Put("widzet-r", ns.ToString(CultureInfo.InvariantCulture));   // rośnie od środka, nie od rogu
            }
            void Alfa(double v) { w.Opacity = Math.Round(Math.Max(0.1, Math.Min(1, v)), 2); m.Put("widzet-alfa", w.Opacity.ToString(CultureInfo.InvariantCulture)); }   // 10–100 %
            // 🧲 przeciąganie z magnesem do innych widżetów Velivo i krawędzi ekranu; dwuklik - okno Audio Balance
            Velivo.WidzetMagnes.Podlacz(w, (l, t) => { m.Put("widzet-x", l.ToString(CultureInfo.InvariantCulture)); m.Put("widzet-y", t.ToString(CultureInfo.InvariantCulture)); }, m.ShowMain);
            w.MouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { Rozmiar(w.Width + e.Delta / 120.0 * 8); return; }   // Ctrl + kółko - wielkość
                Alfa(w.Opacity + (e.Delta > 0 ? 0.05 : -0.05));
            };
            // menu w kolorach Velivo (nigdy domyślne podświetlenie Windows)
            var mt = new ControlTemplate(typeof(ContextMenu)); var mb = new FrameworkElementFactory(typeof(Border)); mb.SetValue(Border.BackgroundProperty, B(0x1C, 0x20, 0x30)); mb.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x66, 0x7C, 0x5C, 0xFF))); mb.SetValue(Border.BorderThicknessProperty, new Thickness(1)); mb.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); mb.SetValue(Border.PaddingProperty, new Thickness(4));
            mb.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); mt.VisualTree = mb;
            var it = new ControlTemplate(typeof(MenuItem)); var ib = new FrameworkElementFactory(typeof(Border), "bd"); ib.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); ib.SetValue(Border.PaddingProperty, new Thickness(10, 6, 14, 6)); ib.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var ic = new FrameworkElementFactory(typeof(ContentPresenter)); ic.SetValue(ContentPresenter.ContentSourceProperty, "Header"); ib.AppendChild(ic); it.VisualTree = ib;
            var hv = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; hv.Setters.Add(new Setter(Border.BackgroundProperty, B(0x4C, 0x38, 0x8C), "bd")); it.Triggers.Add(hv);
            var ist = new Style(typeof(MenuItem)); ist.Setters.Add(new Setter(Control.TemplateProperty, it)); ist.Setters.Add(new Setter(Control.ForegroundProperty, B(0xE8, 0xEA, 0xF2))); ist.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            var cm = new ContextMenu { Template = mt, HasDropShadow = true }; cm.Resources.Add(typeof(MenuItem), ist);
            MenuItem It(string h, Action act) { var mi = new MenuItem { Header = h }; mi.Click += (s, e) => act(); cm.Items.Add(mi); return mi; }
            It(L.T("🎚 Otwórz Audio Balance"), m.ShowMain);
            var byp = It("", () => m.ToggleBypass());
            var top = It("", () => { w.Topmost = !w.Topmost; m.Put("widzet-top", w.Topmost ? "1" : "0"); });
            var sl = new Slider { Minimum = Min, Maximum = Max, Width = 130, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = B(0x2E, 0xD3, 0xC6), ToolTip = L.T("Wielkość widżetu – także Ctrl + kółko myszy na widżecie") };
            if (AbStyl.Res.Contains(typeof(Slider))) sl.Style = (Style)AbStyl.Res[typeof(Slider)];
            sl.ValueChanged += (s, e) => Rozmiar(e.NewValue);
            var rh = new StackPanel { Orientation = Orientation.Horizontal }; rh.Children.Add(new TextBlock { Text = L.T("↔ Wielkość"), VerticalAlignment = VerticalAlignment.Center }); rh.Children.Add(sl);
            cm.Items.Add(new MenuItem { Header = rh, StaysOpenOnClick = true });
            var al = new Slider { Minimum = 10, Maximum = 100, Width = 130, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = B(0x2E, 0xD3, 0xC6), ToolTip = L.T("Przezroczystość widżetu 10–100 % – także kółko myszy na widżecie") };
            if (AbStyl.Res.Contains(typeof(Slider))) al.Style = (Style)AbStyl.Res[typeof(Slider)];
            var alT = new TextBlock { Width = 36, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            al.ValueChanged += (s, e) => { alT.Text = Math.Round(e.NewValue) + " %"; Alfa(e.NewValue / 100); };
            var ah = new StackPanel { Orientation = Orientation.Horizontal }; ah.Children.Add(new TextBlock { Text = L.T("◐ Widoczność"), VerticalAlignment = VerticalAlignment.Center }); ah.Children.Add(al); ah.Children.Add(alT);
            cm.Items.Add(new MenuItem { Header = ah, StaysOpenOnClick = true });
            cm.Items.Add(new Separator { Background = new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(4, 3, 4, 3) });
            It(L.T("✕ Zamknij widżet z pulpitu"), Close);
            cm.Opened += (s, e) => { byp.Header = m.Eng.Proc.Bypass ? L.T("⏻ Włącz przetwarzanie") : L.T("⏻ Bez przetwarzania"); top.Header = (w.Topmost ? "✔ " : "") + L.T("📌 Zawsze na wierzchu"); sl.Value = w.Width; al.Value = Math.Round(w.Opacity * 100); };
            var info = new TextBlock(); w.ContextMenu = cm; w.ToolTip = info;
            var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            int k = 0;
            tm.Tick += (s, e) =>
            {
                var p = m.Eng.Proc; bool on = m.Eng.Running && !p.Bypass && p.Raw.ShortTerm > -69;
                disp += ((on ? Korekta(p) : 0) - disp) * 0.15;   // płynny ruch łuku (jak na nagraniu)
                string stan = !m.Eng.Running ? L.T("stop") : p.Bypass ? L.T("wył.") : !on ? L.T("Cisza") : null;
                Luk(disp, stan == null);
                if (++k % 4 != 0) return;
                if (stan != null) { dbT.Text = stan; dbT.Foreground = zielony; lfT.Text = ""; lfT.Visibility = Visibility.Collapsed; }
                else { double r1 = Math.Round(disp, 1) + 0.0; dbT.Text = (r1 >= 0 ? "+" : "") + r1.ToString("0.0") + " dB"; dbT.Foreground = r1 < 0 ? zolty : zielony; lfT.Text = Wynik(p).ToString("0.0") + " LUFS"; lfT.Visibility = Visibility.Visible; }   // ścisza - żółty, podgłaśnia - zielony (jak wykres pracy w oknie)
                info.Text = !m.Eng.Running ? L.T("zatrzymany") : p.Bypass ? L.T("bez przetwarzania") : !on ? L.T("cisza")
                    : L.T("źródło ") + (p.Raw.Gated10 > -70 ? p.Raw.Gated10 : p.Raw.ShortTerm).ToString("0.0") + " LUFS\n" + L.T("korekta ") + (disp >= 0 ? "+" : "") + disp.ToString("0.0") + " dB = " + L.T("wyrównanie ") + p.GainDb.ToString("+0.0;-0.0;0.0") + (p.Pre.Params.IsEnabled ? L.T(", kompresor: podbicie ") + p.Pre.MakeupNowDb.ToString("+0.0;-0.0;0.0") + L.T(", ściszanie ") + Math.Min(0, p.Pre.CurrentGainReductionDb).ToString("0.0") : "") + "\n" + L.T("WYNIK (LUFS): ") + Wynik(p).ToString("0.0");
                info.Text += "\n" + L.T("Przeciągnij, aby przesunąć · dwuklik – okno programu · kółko myszy – przezroczystość · Ctrl + kółko – wielkość · prawy przycisk – menu");
            };
            w.Closed += (s, e) => tm.Stop(); tm.Start(); w.Show();
        }
    }
}
