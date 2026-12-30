using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using Prostokat = VelivoOrbit.Przestrzen.Prostokat;

namespace VelivoOrbit
{
    // 🌀 skok przez tunel przy otwieraniu (pomysł właściciela 2026-12-25, film zatwierdzony): z klikniętego miejsca rośnie okrągłe przejście, ekran leci tunelem, a gdy okno programu już jest, przejście otwiera się na nim.
    // Osobne okno na wierzchu i osobny wątek: leci płynnie, gdy Orbit szuka okna, przepuszcza mysz i nie zabiera klawiatury. Program rusza od razu po kliknięciu - tunel tylko wypełnia czekanie.
    // Obraz liczy karta (tunel/tunel.ps, źródło dokumentacja/tunel-orbit.hlsl i .py). Okrągły kształt to wycięcie okna, bo okna przezroczyste karta musi co klatkę oddawać procesorowi
    sealed class ObrazTunelu : ShaderEffect
    {
        static readonly PixelShader program = Program(); static PixelShader Program() { var p = new PixelShader { UriSource = Adres("tunel.ps") }; p.Freeze(); return p; }
        static Uri Adres(string n) => new Uri("pack://application:,,,/VelivoOrbit;component/tunel/" + n);
        internal static ImageBrush Pedzel(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = Adres(n); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); var p = new ImageBrush(b); p.Freeze(); return p; }
        public static readonly DependencyProperty RdzenProperty = RegisterPixelShaderSamplerProperty("Rdzen", typeof(ObrazTunelu), 0, SamplingMode.Bilinear), SmugiProperty = RegisterPixelShaderSamplerProperty("Smugi", typeof(ObrazTunelu), 1, SamplingMode.Bilinear), SiatkaProperty = RegisterPixelShaderSamplerProperty("Siatka", typeof(ObrazTunelu), 2, SamplingMode.Bilinear);
        public static readonly DependencyProperty SrodekProperty = Stala("Srodek", 0), WygiecieProperty = Stala("Wygiecie", 1), DrogaProperty = Stala("Droga", 2);
        static DependencyProperty Stala(string n, int i) => DependencyProperty.Register(n, typeof(Point4D), typeof(ObrazTunelu), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i)));
        internal ObrazTunelu() { PixelShader = program; SetValue(SmugiProperty, Pedzel("smugi.jpg")); SetValue(SiatkaProperty, Pedzel("siatka.jpg")); foreach (var p in new[] { RdzenProperty, SmugiProperty, SiatkaProperty, SrodekProperty, WygiecieProperty, DrogaProperty }) UpdateShaderValue(p); }
        // t: sekundy lotu; srodek: gdzie na ekranie jest koniec tunelu
        internal Vector Ustaw(double t, Point srodek, double proporcje)
        {
            var g = new Vector(0.15 * Math.Sin(t * 1.0), 0.15 * Math.Cos(t * 0.8)); double F(double x) => x - Math.Floor(x);
            SetValue(SrodekProperty, new Point4D(srodek.X, srodek.Y, proporcje, 1)); SetValue(WygiecieProperty, new Point4D(g.X, g.Y, 0.05, 0)); SetValue(DrogaProperty, new Point4D(F(t * 0.42), F(t * 0.95), F(t * 0.70 + 0.3), F(t * 0.55 + 0.6))); return g;
        }
    }

    sealed class Tunel
    {
        internal const int Wylaczony = 0, Krotki = 1, Pelny = 2, DoOkna = 3; internal static readonly string[] Nazwy = { "wyłączony", "krótki", "pełny", "do gotowego okna" }; internal const double NajdluzejProgram = 40, NajdluzejGra = 120;
        // jak długo: wejście, najkrótszy lot, wyjście i ile najwyżej czeka na okno
        internal readonly struct Czas { internal readonly double Wejscie, Lot, Wyjscie, Najdluzej; internal Czas(double a, double b, double c, double d) { Wejscie = a; Lot = b; Wyjscie = c; Najdluzej = d; } }
        internal static Czas Jaki(int tryb, bool program) => tryb == DoOkna && program ? new Czas(0.45, 0.55, 0.45, NajdluzejGra + 5) : tryb == Pelny && program ? new Czas(0.45, 0.55, 0.45, 6) : new Czas(0.24, 0.06, 0.30, 1.2);
        // karta bez sprzętowego rysowania liczyłaby cały ekran procesorem
        internal static Func<bool> Karta = () => RenderCapability.Tier >> 16 >= 2;

        static readonly SolidColorBrush Granat = Barwa(); static SolidColorBrush Barwa() { var b = new SolidColorBrush(Color.FromRgb(3, 4, 18)); b.Freeze(); return b; }
        static Tunel jedyny; static readonly object _kl = new object(); Dispatcher d; Window okno; ObrazTunelu obraz; Image ikona; TextBlock napis, procent; StackPanel podpis; Ellipse brzeg; Grid calosc; IntPtr h; readonly ManualResetEventSlim gotowy = new ManualResetEventSlim();
        Czas czas; double start, wyjscieOd; Point skad; Prostokat pole; Action zakryty; volatile bool leci; bool koniec, czeka; int rog, rozgrzewka, klatek; BitmapCache gestosc; readonly System.Diagnostics.Stopwatch zegar = System.Diagnostics.Stopwatch.StartNew(); double T => zegar.Elapsed.TotalSeconds;
        internal static bool Leci => jedyny?.leci == true;

        Tunel()
        {
            var t = new Thread(() =>
            {
                try { Zbuduj(); d = Dispatcher.CurrentDispatcher; gotowy.Set(); Dispatcher.Run(); } catch (Exception ex) { Dziennik.Blad(ex, "tunel"); leci = false; gotowy.Set(); }
            }) { IsBackground = true, Name = "Velivo-tunel" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Zbuduj()
        {
            obraz = new ObrazTunelu(); var tlo = new Grid { CacheMode = gestosc = new BitmapCache(0.6), Children = { new Rectangle { Fill = ObrazTunelu.Pedzel("rdzen.jpg"), Effect = obraz } } };   // obraz świateł wystarczy liczyć w mniejszej gęstości; ostre zostają ikona i brzeg przejścia
            ikona = new Image { Width = 1, Height = 1, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; RenderOptions.SetBitmapScalingMode(ikona, BitmapScalingMode.HighQuality);
            var p = new RadialGradientBrush(); foreach (var (g, k) in new[] { (0.86, 0x00000000u), (0.94, 0x70706CFFu), (0.985, 0xF0B9C4FFu), (1.0, 0xFFFFFFFFu) }) p.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k), g)); p.Freeze();
            brzeg = new Ellipse { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Fill = p }; napis = new TextBlock { FontFamily = Kolo.Czcionka, FontWeight = FontWeights.Bold, FontSize = 20, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 6, 0, 0), Opacity = 0, TextWrapping = TextWrapping.Wrap }; procent = new TextBlock { FontFamily = Kolo.Czcionka, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center }; podpis = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { procent, napis } }; calosc = new Grid { ClipToBounds = true, Children = { tlo, ikona, podpis, brzeg } };
            okno = new Window { Title = "", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Background = Granat, Left = 0, Top = 0, Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight, Content = calosc };
            okno.PreviewMouseDown += (s, e) => { e.Handled = true; if (czeka) koniec = przerwany = true; };   // przy długim locie kliknięcie albo Esc odsłania ekran
            h = new WindowInteropHelper(okno).EnsureHandle(); HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Granat.Color; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x20 | 0x80 | 0x08000000);   // mysz i klawiatura przechodzą do okna pod spodem
            Schowaj(); okno.Show(); Schowaj();
        }
        // nie znika naprawdę, tylko czeka poza ekranem z pustym kształtem: pokazane od nowa mignęłoby czernią, zanim karta narysuje pierwszą klatkę
        void Schowaj() { SetWindowRgn(h, CreateRectRgn(0, 0, 0, 0), false); SetWindowPos(h, IntPtr.Zero, -32000, -32000, 0, 0, 0x1 | 0x4 | 0x10); }
        static Tunel Daj() { lock (_kl) return jedyny ?? (jedyny = new Tunel()); }
        // przy starcie Orbita, w tle: pierwszy skok nie czeka na wczytanie obrazów
        internal static void Przygotuj(int tryb) { if (tryb != Wylaczony && Karta()) Daj(); }

        // skad: punkt ekranu w pikselach. zakryty: chwila, gdy ekran jest już zasłonięty
        internal static bool Skocz(int tryb, bool program, Prostokat pole, Point skad, ImageSource ikona, Action zakryty = null, string nazwa = null, int rog = 0, double typowy = 0, Action<double> zmierzony = null)
        {
            if (tryb == Wylaczony || !Karta() || pole.W < 200 || pole.H < 200) return false; var t = Daj(); if (!t.gotowy.Wait(400) || t.d == null) return false; if (ikona != null && !ikona.IsFrozen) ikona = null;
            var a = new Action(() => { try { t.rog = rog; t.typowy = tryb == Pelny || tryb == DoOkna ? typowy : 0; t.zmierzony = zmierzony; t.Zacznij(Jaki(tryb, program), pole, skad, ikona, zakryty, tryb == DoOkna && program ? nazwa ?? "" : null); } catch (Exception ex) { t.Padl(ex); } }); t.d.BeginInvoke(DispatcherPriority.Send, a); return true;
        }
        // okno programu już jest (albo nic się nie otworzyło) - przejście otwiera się na tym, co jest pod spodem
        // pewne = false: samo pojawienie się okna; przy „do gotowego okna” to jeszcze za wcześnie
        internal static void Otworz(bool pewne = false) { var t = jedyny; if (t?.d != null) t.d.BeginInvoke(new Action(() => { if (!pewne && t.czeka || t.koniec) return; t.koniec = true; if (t.leci && t.typowy > 0) t.zmierzony?.Invoke(t.T - t.start); })); }

        // Windows nie mówi, ile programu już się wczytało, więc procent wynika z tego, jak długo ten sam program otwierał się poprzednio (właściciel 2026-12-30). Sto jest dopiero, gdy okno naprawdę stoi
        double typowy; Action<double> zmierzony; bool przerwany; int pokazany;
        internal static int Procent(double t, double typowy) => (int)(t < typowy ? 90 * t / typowy : 90 + 9 * (1 - Math.Exp(-(t - typowy) / typowy)));

        void Zacznij(Czas c, Prostokat p, Point q, ImageSource i, Action z, string nazwa)
        {
            Zakryj(); czas = c; pole = p; skad = q.X >= p.L && q.X < p.R && q.Y >= p.T && q.Y < p.B ? new Point(q.X - p.L, q.Y - p.T) : new Point(p.W / 2.0, p.H / 2.0); zakryty = z; ikona.Source = i; ikona.Opacity = 0; czeka = nazwa != null; int st = GetWindowLong(h, -20); SetWindowLong(h, -20, czeka ? st & ~0x20 : st | 0x20); napis.Opacity = 0; napis.Text = czeka ? Velivo.Jezyk.Tr("Otwieram: ") + nazwa + "\n" + Velivo.Jezyk.Tr("Kliknij albo naciśnij Esc, żeby zobaczyć ekran") : ""; koniec = false; przerwany = false; pokazany = -1; procent.Text = ""; procent.Visibility = typowy > 0 ? Visibility.Visible : Visibility.Collapsed; wyjscieOd = -1; start = T; klatek = 0; rozgrzewka = 2; SetWindowRgn(h, CreateRectRgn(0, 0, 0, 0), false);
            SetWindowPos(h, new IntPtr(-1), p.L, p.T, p.W, p.H, 0x10 | 0x200); if (!leci) { leci = true; CompositionTarget.Rendering += Klatka; } Rysuj();
        }
        void Klatka(object s, EventArgs e) { try { Rysuj(); } catch (Exception ex) { Padl(ex); } }
        void Padl(Exception ex) { Dziennik.Blad(ex, "tunel"); Koncz(); }
        void Zakryj() { var z = zakryty; zakryty = null; z?.Invoke(); }
        void Koncz() { if (leci) { leci = false; CompositionTarget.Rendering -= Klatka; } Schowaj(); ikona.Source = null; Zakryj(); }

        void Rysuj()
        {
            if (rozgrzewka > 0) { rozgrzewka--; start = T; obraz.Ustaw(3, new Point(skad.X / pole.W, skad.Y / pole.H), (double)pole.W / pole.H); return; }   // przejście otwiera się dopiero, gdy karta ma już obraz
            klatek++; double t = T - start, wej = czas.Wejscie, we = Math.Min(1, t / wej); if (we >= 1) Zakryj();
            if (czeka) { if (t > 0.6 && (GetAsyncKeyState(0x1B) & 0x8000) != 0) koniec = przerwany = true; napis.Opacity = Math.Max(0, Math.Min(1, (t - 3) / 0.6)) * (wyjscieOd < 0 ? 1 : 0); }
            if (wyjscieOd < 0 && t >= wej + czas.Lot && (koniec || t > wej + czas.Najdluzej)) wyjscieOd = t; double wy = wyjscieOd < 0 ? 0 : (t - wyjscieOd) / czas.Wyjscie; if (wy >= 1) { if (klatek > 8 && t / klatek > 0.028) gestosc.RenderAtScale = Math.Max(0.3, gestosc.RenderAtScale * 0.7); Koncz(); return; }   // słabsza karta: następny skok ma mniejszą gęstość, więc jest płynniejszy
            double W = pole.W, H = pole.H, k = we * we * (3 - 2 * we); var sr = new Point(skad.X + (W / 2 - skad.X) * k, skad.Y + (H / 2 - skad.Y) * k); var g = obraz.Ustaw(t * 1.15 + 3, new Point(sr.X / W, sr.Y / H), W / H);
            double Zasieg(Point c) => Math.Sqrt(Math.Pow(Math.Max(c.X, W - c.X), 2) + Math.Pow(Math.Max(c.Y, H - c.Y), 2)); double skala = calosc.ActualWidth > 0 ? calosc.ActualWidth / W : 1;
            if (typowy > 0)
            {
                int ile = koniec && !przerwany ? 100 : Math.Max(0, Procent(t, typowy)); if (ile != pokazany) { pokazany = ile; procent.Text = ile + " %"; procent.FontSize = Math.Max(22, Math.Min(64, H * skala * 0.065)); podpis.Margin = new Thickness(20, 0, 20, H * skala * 0.07); napis.FontSize = H * skala < 560 ? 15 : 20; } podpis.Opacity = we * (1 - Math.Min(1, wy * 1.5));
            }
            else podpis.Opacity = 1;
            if (wy > 0) { var c = new Point(W / 2, H / 2); double r = Zasieg(c) * wy * wy; Ksztalt(r, true); Brzeg(c, r * 1.10 + 4, skala, 1 - wy); }
            else if (we < 1) { double r = Zasieg(sr) * we * we * 1.02 + 2; Ksztalt(r, false, sr); Brzeg(sr, r, skala, 1); } else { Ksztalt(-1, false); brzeg.Visibility = Visibility.Collapsed; }
            // ikona programu rośnie na końcu tunelu
            if (ikona.Source != null) { double i = Math.Max(0, Math.Min(1, (t - wej * 0.5) / (wej * 0.5 + czas.Lot + 0.25))), b = H * (0.03 + 0.27 * i * i) * skala; ikona.Width = ikona.Height = b; ikona.Opacity = Math.Min(1, i * 4) * (1 - Math.Min(1, wy * 3)); ikona.Margin = new Thickness((sr.X + g.X * H * (1 - i)) * skala - b / 2, (sr.Y + g.Y * H * (1 - i)) * skala - b / 2, -9999, -9999); }
        }
        void Brzeg(Point c, double r, double skala, double moc) { brzeg.Visibility = Visibility.Visible; brzeg.Width = brzeg.Height = 2 * r * skala; brzeg.Opacity = moc; brzeg.Margin = new Thickness((c.X - r) * skala, (c.Y - r) * skala, -9999, -9999); }
        // r < 0: całe okno; dziura: wszystko oprócz koła na środku
        void Ksztalt(double r, bool dziura, Point c = default)
        {
            if (r < 0) { var o = rog > 0 ? Ramka() : IntPtr.Zero; if (SetWindowRgn(h, o, true) == 0 && o != IntPtr.Zero) DeleteObject(o); return; } if (dziura) c = new Point(pole.W / 2.0, pole.H / 2.0); var k = CreateEllipticRgn((int)(c.X - r), (int)(c.Y - r), (int)(c.X + r) + 1, (int)(c.Y + r) + 1);
            if (dziura) { var w = Ramka(); CombineRgn(w, w, k, 4); DeleteObject(k); k = w; } else if (rog > 0) { var w = Ramka(); CombineRgn(k, k, w, 1); DeleteObject(w); } if (SetWindowRgn(h, k, true) == 0) DeleteObject(k);   // przyjęty kształt należy już do Windows
        }

        // tunel w samym oknie programu ma jego zaokrąglone rogi
        IntPtr Ramka() => rog > 0 ? CreateRoundRectRgn(0, 0, pole.W + 1, pole.H + 1, 2 * rog, 2 * rog) : CreateRectRgn(0, 0, pole.W, pole.H); [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wy, uint co); [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool rysuj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d); [DllImport("gdi32.dll")] static extern IntPtr CreateEllipticRgn(int a, int b, int c, int d); [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr w, IntPtr a, IntPtr b, int jak); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    }
}
