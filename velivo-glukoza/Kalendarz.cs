using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    // 📅 kalendarz i 🕒 zegarek przy polach daty i godziny (makieta zaakceptowana 2026-12-20): wybór myszą, wpisywanie z klawiatury dalej działa
    sealed partial class App
    {
        static readonly string[] DataFormaty = { "d.M.yyyy", "dd.MM.yyyy", "d.MM.yyyy", "dd.M.yyyy" };
        static bool DataZ(string s, out DateTime d) => DateTime.TryParseExact((s ?? "").Trim(), DataFormaty, CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        static CultureInfo KulturaDat => Velivo.Jezyk.EnG ? CultureInfo.GetCultureInfo("en-GB") : CultureInfo.GetCultureInfo("pl-PL");

        static Border MalyPrzycisk(string ikona, string tip, Action a)
        {
            var b = new Border { Width = 32, Height = 30, CornerRadius = new CornerRadius(7), Background = Btn, Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = tip, Child = new TextBlock { Text = ikona, FontSize = 15, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.MouseEnter += (s, e) => b.Background = BtnH; b.MouseLeave += (s, e) => b.Background = Btn;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; a(); }; return b;
        }
        static Popup Okienko(UIElement cel, UIElement tresc) => new Popup
        {
            PlacementTarget = cel, Placement = PlacementMode.Bottom, VerticalOffset = 4, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade,
            Child = new Border { Background = B(0x1C, 0x20, 0x30), BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x7C, 0x5C, 0xFF)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12), Margin = new Thickness(0, 0, 14, 14), Child = tresc, Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.6, Color = Colors.Black } }
        };
        static Border Kom(string t, Brush tlo, Brush tekst, Action a, double w = 34, double h = 30, bool ramka = false)
        {
            var b = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(7), Background = tlo, BorderBrush = ramka ? Tq : null, BorderThickness = new Thickness(ramka ? 1 : 0), Margin = new Thickness(1), Cursor = Cursors.Hand, Child = new TextBlock { Text = t, FontSize = 13.5, Foreground = tekst, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            if (tlo == Brushes.Transparent) { b.MouseEnter += (s, e) => b.Background = B(0x3F, 0x38, 0x70); b.MouseLeave += (s, e) => b.Background = Brushes.Transparent; }
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; a(); }; return b;
        }

        // pole daty + 📅: miesiąc ‹ ›, klik w nazwę miesiąca – wybór miesiąca i roku, klik w dzień – data wpisana, okienko znika
        static UIElement DataPole(TextBox data)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(data);
            var tresc = new StackPanel { Width = 258 }; Popup pop = null; DateTime mies = DateTime.Today; bool miesiace = false;
            void Ustaw(DateTime d) { data.Text = d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture); pop.IsOpen = false; data.Focus(); }
            void Rysuj()
            {
                tresc.Children.Clear(); var k = KulturaDat; DataZ(data.Text, out var wyb);
                var nag = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var lewy = Kom("‹", Btn, Fg, () => { mies = mies.AddMonths(miesiace ? -12 : -1); Rysuj(); }, 28, 26); DockPanel.SetDock(lewy, Dock.Left); nag.Children.Add(lewy);
                var prawy = Kom("›", Btn, Fg, () => { mies = mies.AddMonths(miesiace ? 12 : 1); Rysuj(); }, 28, 26); DockPanel.SetDock(prawy, Dock.Right); nag.Children.Add(prawy);
                var tyt = new TextBlock { Text = (miesiace ? mies.Year.ToString() : k.DateTimeFormat.GetMonthName(mies.Month) + " " + mies.Year) + " ▾", FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = T("Wybierz miesiąc i rok") };
                tyt.MouseLeftButtonUp += (s, e) => { e.Handled = true; miesiace = !miesiace; Rysuj(); }; nag.Children.Add(tyt); tresc.Children.Add(nag);
                if (miesiace)
                {
                    var g = new UniformGrid { Columns = 3 };
                    for (int m = 1; m <= 12; m++) { int mm = m; bool on = mm == mies.Month; g.Children.Add(Kom(k.DateTimeFormat.GetAbbreviatedMonthName(mm), on ? Acc : Brushes.Transparent, on ? Brushes.White : Fg, () => { mies = new DateTime(mies.Year, mm, 1); miesiace = false; Rysuj(); }, 80, 32)); }
                    tresc.Children.Add(g); return;
                }
                var dni = new UniformGrid { Columns = 7 };
                foreach (var n in DniNazwy()) dni.Children.Add(new TextBlock { Text = n, FontSize = 11.5, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
                var p1 = new DateTime(mies.Year, mies.Month, 1); var od = p1.AddDays(-(((int)p1.DayOfWeek + 6) % 7));
                for (int i = 0; i < 42; i++)
                {
                    var d = od.AddDays(i); if (i == 35 && d.Month != mies.Month) break;   // szósty tydzień tylko, gdy potrzebny
                    bool ten = d.Month == mies.Month, on = d == wyb.Date;
                    dni.Children.Add(Kom(d.Day.ToString(), on ? Acc : Brushes.Transparent, on ? Brushes.White : ten ? Fg : Dim, () => Ustaw(d), 34, 28, d == DateTime.Today && !on));
                }
                tresc.Children.Add(dni);
                var skr = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                skr.Children.Add(Chip(T("Dziś"), false, () => Ustaw(DateTime.Today))); skr.Children.Add(Chip(T("Wczoraj"), false, () => Ustaw(DateTime.Today.AddDays(-1))));
                skr.Children.Add(Chip(T("◀ rok"), false, () => { mies = mies.AddYears(-1); Rysuj(); }));
                tresc.Children.Add(skr);
            }
            var b = MalyPrzycisk("📅", T("Kalendarz – wybierz dzień"), () => { mies = DataZ(data.Text, out var d0) ? d0 : DateTime.Today; miesiace = false; Rysuj(); pop.IsOpen = true; });
            pop = Okienko(b, tresc); sp.Children.Add(b); return sp;
        }

        // pole godziny + 🕒: ▲▼ albo kółko myszy (minuty co 5, z Ctrl co 1), przytrzymanie ▲▼ – szybko; Teraz / −15 min / −1 h; OK
        static UIElement GodzPole(TextBox godz)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(godz);
            Popup pop = null; var hT = new TextBlock { FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center };
            var mT = new TextBlock { FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center };
            TimeSpan Teraz() => Godzina(godz.Text, out var t) ? t : new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0);
            void Pisz(TimeSpan t) { t = TimeSpan.FromMinutes(((int)t.TotalMinutes % 1440 + 1440) % 1440); godz.Text = new DateTime(t.Ticks).ToString("HH:mm"); hT.Text = t.Hours.ToString("00"); mT.Text = t.Minutes.ToString("00"); }
            int Krok() => (Keyboard.Modifiers & ModifierKeys.Control) != 0 ? 1 : 5;
            void DodajMin(int m, bool minuty)
            {
                var t = Teraz();
                if (minuty && Math.Abs(m) == 5) { int mm = (int)t.TotalMinutes; mm = m > 0 ? (mm / 5 + 1) * 5 : ((mm + 4) / 5 - 1) * 5; Pisz(TimeSpan.FromMinutes(mm)); }   // co 5 – równe minuty
                else Pisz(t.Add(TimeSpan.FromMinutes(m)));
            }
            Border Strzalka(string t, Action a)
            {
                var b = new Border { Width = 54, Height = 24, CornerRadius = new CornerRadius(6), Background = Btn, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, Child = new TextBlock { Text = t, FontSize = 11, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                var zeg = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
                zeg.Tick += (s, e) => { zeg.Interval = TimeSpan.FromMilliseconds(70); a(); };
                b.MouseEnter += (s, e) => b.Background = BtnH; b.MouseLeave += (s, e) => { b.Background = Btn; zeg.Stop(); };
                b.MouseLeftButtonDown += (s, e) => { e.Handled = true; a(); zeg.Interval = TimeSpan.FromMilliseconds(380); zeg.Start(); b.CaptureMouse(); };
                b.MouseLeftButtonUp += (s, e) => { e.Handled = true; zeg.Stop(); b.ReleaseMouseCapture(); };
                b.LostMouseCapture += (s, e) => zeg.Stop(); return b;
            }
            StackPanel Kolumna(TextBlock liczba, string podpis, bool minuty)
            {
                var k = new StackPanel { Width = 70, Background = Brushes.Transparent };
                k.Children.Add(Strzalka("▲", () => DodajMin(minuty ? Krok() : 60, minuty))); k.Children.Add(liczba); k.Children.Add(Strzalka("▼", () => DodajMin(minuty ? -Krok() : -60, minuty)));
                k.Children.Add(new TextBlock { Text = podpis, FontSize = 11.5, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                k.MouseWheel += (s, e) => { e.Handled = true; int z = e.Delta > 0 ? 1 : -1; DodajMin(minuty ? z * Krok() : z * 60, minuty); }; return k;
            }
            var tresc = new StackPanel { Width = 250 };
            var g = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            g.Children.Add(Kolumna(hT, T("godzina"), false)); g.Children.Add(new TextBlock { Text = ":", FontSize = 34, FontWeight = FontWeights.SemiBold, Foreground = Fg, Margin = new Thickness(4, 18, 4, 0) }); g.Children.Add(Kolumna(mT, T("minuta"), true));
            tresc.Children.Add(g);
            var skr = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            skr.Children.Add(Chip(T("Teraz"), false, () => Pisz(new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, 0))));
            skr.Children.Add(Chip(T("−15 min"), false, () => DodajMin(-15, false))); skr.Children.Add(Chip(T("−1 h"), false, () => DodajMin(-60, false)));
            tresc.Children.Add(skr);
            var ok = Przycisk("OK", () => { pop.IsOpen = false; godz.Focus(); }, true); ok.HorizontalAlignment = HorizontalAlignment.Center; tresc.Children.Add(ok);
            var b = MalyPrzycisk("🕒", T("Zegarek – ustaw godzinę myszą"), () => { Pisz(Teraz()); pop.IsOpen = true; });
            pop = Okienko(b, tresc); sp.Children.Add(b); return sp;
        }
    }
}
