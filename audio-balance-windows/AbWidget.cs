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
            var p = m.Eng.Proc; bool on = m.Eng.Aktywny;
            string sub = !m.Eng.Running ? L.T("stop") : p.Bypass ? L.T("wył.") : on ? (AbEngine.Korekta(p) >= 0 ? "▲+" : "▼") + AbEngine.Korekta(p).ToString("0") : "0";
            try { System.IO.Directory.CreateDirectory(MonDir); System.IO.File.WriteAllText(System.IO.Path.Combine(MonDir, "ab-stan.txt"), (on ? AbEngine.Wynik(p).ToString("0.0", CultureInfo.InvariantCulture) : "-") + "\t" + sub + "\t" + (on && p.Pre.Teraz.IsEnabled ? Math.Min(0, p.Pre.CurrentGainReductionDb).ToString("0.0", CultureInfo.InvariantCulture) : "0") + "\t" + (on ? p.GainDb.ToString("0.0", CultureInfo.InvariantCulture) : "0")); } catch (Exception) { }   // pola: wynik LUFS, podpis, kompresor (dB ≤ 0), podgłaśnianie/ściszanie (dB) - jak wykres pracy w oknie
            bool wMon = false;
            try { var z = System.IO.Path.Combine(MonDir, "ab-w-monitorze.txt"); wMon = System.IO.File.Exists(z) && (DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(z)).TotalSeconds < 4; } catch (Exception) { }
            if (w != null) w.Visibility = wMon ? Visibility.Hidden : Visibility.Visible;
        }

        public void Toggle() { if (w != null) Close(); else Show(); }
        public void Close() { var x = w; w = null; x?.Close(); m.Put("widzet", "0"); }

        const double Min = 70, Max = 240;
        // 🔵 kształt (menu widżetu): A ramka – sama liczba dB, przezroczyste tło (domyślny, właściciel 14.12), B ścięty w 2/3, C półkole, D pełny okrąg
        static readonly (string k, string n, double h)[] Ksztalty = { ("A", L.T("Ramka – sama liczba"), 38), ("B", L.T("Ścięty w 2/3"), 67), ("C", L.T("Półkole (kopuła)"), 52), ("D", L.T("Pełny okrąg"), 100) };   // A domyślny (właściciel)
        static double Wys(string k) { foreach (var x in Ksztalty) if (x.k == k) return x.h; return 38; }
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        public void Show()
        {
            if (w != null) { w.Show(); w.Activate(); return; }
            m.Put("widzet", "1");
            double S = double.TryParse(m.Get("widzet-r"), NumberStyles.Float, CultureInfo.InvariantCulture, out var r0) ? Math.Max(Min, Math.Min(Max, r0)) : 130;
            double cut = Wys(m.Get("widzet-ksztalt"));   // wysokość rysunku 100 × cut: okrąg ścięty prostą na dole (stoi na pasku zadań) albo pełny
            w = new Window { Title = "Velivo Audio Balance – widżet", Width = S, Height = S * cut / 100, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = m.Get("widzet-top") != "0", WindowStartupLocation = WindowStartupLocation.Manual };
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop, vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            double px = double.TryParse(m.Get("widzet-x"), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : SystemParameters.WorkArea.Right - S - 20;
            double py = double.TryParse(m.Get("widzet-y"), NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ? y : SystemParameters.WorkArea.Top + 20;
            if (px < vl || px > vr - 40 || py < vt || py > vb - 40) { px = SystemParameters.WorkArea.Right - S - 20; py = SystemParameters.WorkArea.Top + 20; }   // drugi monitor odłączony - widżet wraca na główny ekran, nie ginie poza nim
            w.Left = px; w.Top = py;
            if (double.TryParse(m.Get("widzet-alfa"), NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) w.Opacity = a;
            // rysunek 100 × 100 w Viewbox - pierścień, poświata i liczby rosną razem z widżetem
            var c = new Canvas { Width = 100, Height = cut, ClipToBounds = true };
            double lim = cut >= 100 ? 150 : Math.Min(150, Math.Acos(Math.Max(-1, Math.Min(1, (54 - cut) / 40))) * 180 / Math.PI);   // łuk korekty kończy się nad prostą podstawą
            bool mini = cut == Wys("A");   // ▭ ramka – sama liczba: bez pierścienia i łuku
            if (mini) c.Children.Add(new System.Windows.Shapes.Rectangle { Width = 98, Height = cut - 2, RadiusX = 9, RadiusY = 9, StrokeThickness = 1.6, Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Stroke = new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0), Margin = new Thickness(1) });   // tło 1/255: niewidoczne, a widżet da się chwycić myszą
            Geometry tlo = new EllipseGeometry(new Point(50, 50), 49, 49);
            if (cut < 100) tlo = Geometry.Combine(tlo, new RectangleGeometry(new Rect(0, 0, 100, cut)), GeometryCombineMode.Intersect, null);
            if (!mini) c.Children.Add(new Path { Data = tlo, Fill = Velivo.VelivoTlo.Tlo(), Stroke = new SolidColorBrush(Color.FromArgb(0x73, 0x7C, 0x5C, 0xFF)), StrokeThickness = 0.8 });
            Point Pk(double deg) { double rr = deg * Math.PI / 180; return new Point(50 + 40 * Math.Sin(rr), 50 - 40 * Math.Cos(rr)); }
            var torF = new PathFigure { StartPoint = Pk(-lim), IsClosed = false, IsFilled = false }; torF.Segments.Add(new ArcSegment(Pk(lim), new Size(40, 40), 0, lim > 90, SweepDirection.Clockwise, true));
            if (!mini) c.Children.Add(new Path { Data = new PathGeometry(new[] { torF }), Stroke = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)), StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            var lukG = new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(50, 10) };   // od środka (ciemniejszy fiolet) do końca łuku (jasny turkus) – w prawo i w lewo tak samo
            var seg = new ArcSegment { Size = new Size(40, 40) }; var fig = new PathFigure { StartPoint = new Point(50, 10), IsClosed = false, IsFilled = false }; fig.Segments.Add(seg);
            var luk = new Path { Data = new PathGeometry(new[] { fig }), Stroke = lukG, StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x2E, 0xD3, 0xC6), BlurRadius = 7, ShadowDepth = 0, Opacity = 0.9 } };
            if (!mini) c.Children.Add(luk);
            var zielony = B(0x4A, 0xDE, 0x80); var zolty = B(0xFA, 0xCC, 0x15);
            var dbT = new TextBlock { Foreground = zielony, FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom };
            var dbJ = new TextBlock { Text = " dB", Foreground = zielony, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2) };   // jednostka mniejsza - liczba może być większa
            // liczba dB zawsze w środku pierścienia i nad podstawą: największy prostokąt (proporcje jednej linii) w kole (r 35) nad cięciem, tekst powiększany / pomniejszany do niego (Viewbox) - każdy kształt, każda wielkość, każda długość liczby
            double yb = Math.Min(cut - 3, 70), bw = 0, bh = 0, bt = 0;
            for (double h = 10; h <= 44; h += 1) { double yt = yb - h, d = Math.Max(Math.Abs(yt - 50), Math.Abs(yb - 50)); if (d >= 35) continue; double wd = 2 * Math.Sqrt(35 * 35 - d * d); if (Math.Min(wd / 70, h / 27) > Math.Min(bw / 70, bh / 27)) { bw = wd; bh = h; bt = yt; } }
            var wzor = new StackPanel { Orientation = Orientation.Horizontal, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Center };   // niewidoczny wzór najszerszej liczby - stała wielkość liczby dB (Viewbox nie zmienia skali przy krótszej liczbie)
            wzor.Children.Add(new TextBlock { Text = "-88.8", FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom }); wzor.Children.Add(new TextBlock { Text = " dB", FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2) });
            var liczba = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; liczba.Children.Add(dbT); liczba.Children.Add(dbJ);
            var sp = new Grid(); sp.Children.Add(wzor); sp.Children.Add(liczba);
            if (mini) { bw = 88; bh = cut - 12; bt = 6; liczba.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 0.9 }; }   // cień: liczba czytelna na jasnym i ciemnym pulpicie
            var mid = new Viewbox { Width = bw, Height = bh, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Child = sp }; Canvas.SetLeft(mid, 50 - bw / 2); Canvas.SetTop(mid, bt); c.Children.Add(mid);
            w.Content = new Viewbox { Child = c, Stretch = Stretch.Uniform };
            void Luk(double db, bool widac)
            {
                luk.Visibility = widac ? Visibility.Visible : Visibility.Hidden; if (!widac || mini) return;
                double kat = Math.Max(-lim, Math.Min(lim, db * 10)); if (Math.Abs(kat) < 0.6) kat = kat < 0 ? -0.6 : 0.6;   // + w prawo, − w lewo; 10° na dB; przy 0 – sama kropka
                double rad = kat * Math.PI / 180; seg.Point = new Point(50 + 40 * Math.Sin(rad), 50 - 40 * Math.Cos(rad)); seg.SweepDirection = kat > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise; lukG.EndPoint = seg.Point;
            }
            void Rozmiar(double ns)
            {
                ns = Math.Round(Math.Max(Min, Math.Min(Max, ns))); double d = (ns - w.Width) / 2; if (Math.Abs(d) < 0.01) return;
                w.Left -= d; w.Top -= 2 * d * cut / 100; w.Width = ns; w.Height = ns * cut / 100; m.Put("widzet-r", ns.ToString(CultureInfo.InvariantCulture));   // rośnie w górę i na boki - podstawa zostaje na miejscu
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
            foreach (var (kz, n, _) in Ksztalty) { var kk = kz; It((cut == Wys(kk) ? "✔ " : "    ") + L.T("◔ Kształt: ") + L.T(n), () => { m.Put("widzet-ksztalt", kk); var t = w; w = null; t.Close(); Show(); }); }   // własny szablon menu nie ma podmenu - kształty w jednej liście
            It(L.T("✕ Zamknij widżet z pulpitu"), Close);
            cm.Opened += (s, e) => { byp.Header = m.Eng.Proc.Bypass ? L.T("⏻ Włącz przetwarzanie") : L.T("⏻ Bez przetwarzania"); top.Header = (w.Topmost ? "✔ " : "") + L.T("📌 Zawsze na wierzchu"); sl.Value = w.Width; al.Value = Math.Round(w.Opacity * 100); };
            var info = new TextBlock(); w.ContextMenu = cm; w.ToolTip = info;
            var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            int k = 0;
            tm.Tick += (s, e) =>
            {
                var p = m.Eng.Proc; bool on = m.Eng.Aktywny;
                disp += ((on ? AbEngine.Korekta(p) : 0) - disp) * 0.35;   // płynny ruch łuku - szybciej (ok. 0,15 s), jak kafelek ZMIANA
                string stan = !m.Eng.Running ? L.T("stop") : p.Bypass ? L.T("wył.") : null;   // nic nie gra - 0,0 dB (nie ma czego poprawiać), nie napis
                Luk(disp, stan == null);
                if (++k % 2 != 0) return;   // liczba co 0,1 s
                if (stan != null) { dbT.Text = stan; dbT.Foreground = zielony; dbJ.Visibility = Visibility.Collapsed; }
                else { double r1 = on ? Math.Round(AbEngine.Korekta(p), 1) + 0.0 : 0.0; dbT.Text = (r1 >= 0 ? "+" : "") + r1.ToString("0.0"); dbT.Foreground = dbJ.Foreground = r1 < 0 ? zolty : zielony; dbJ.Visibility = Visibility.Visible; }   // ścisza - żółty, podgłaśnia - zielony (jak wykres pracy w oknie)
                info.Text = !m.Eng.Running ? L.T("zatrzymany") : p.Bypass ? L.T("bez przetwarzania") : !on ? L.T("nic nie gra – korekta 0,0 dB")
                    : L.T("źródło ") + AbEngine.Zrodlo(p).ToString("0.0") + " LUFS\n" + L.T("korekta ") + (disp >= 0 ? "+" : "") + disp.ToString("0.0") + " dB = " + L.T("wyrównanie ") + p.GainDb.ToString("+0.0;-0.0;0.0") + (p.Pre.Teraz.IsEnabled ? L.T(", kompresor: podbicie ") + p.Pre.MakeupNowDb.ToString("+0.0;-0.0;0.0") + L.T(", ściszanie ") + Math.Min(0, p.Pre.CurrentGainReductionDb).ToString("0.0") : "") + "\n" + L.T("WYNIK (LUFS): ") + AbEngine.Wynik(p).ToString("0.0") + (m.Eng.Si.Opis.Length > 0 ? "\n" + m.Eng.Si.Opis : "");
                info.Text += "\n" + L.T("Przeciągnij, aby przesunąć · dwuklik – okno programu · kółko myszy – przezroczystość · Ctrl + kółko – wielkość · prawy przycisk – menu");
            };
            var ten = w; w.Closed += (s, e) => { tm.Stop(); if (ReferenceEquals(w, ten)) w = null; }; tm.Start(); w.Show();   // zamknięty inaczej niż z menu (Alt+F4) - następne „pokaż” tworzy nowy, zamiast wołać Show na zamkniętym oknie (wyjątek)
        }
    }
}
