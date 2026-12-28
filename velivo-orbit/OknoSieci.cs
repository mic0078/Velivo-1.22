using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌐 „Internet i sieć” (makiety właściciela 2026-12-28, „Buduj wszystko”): wyłącznik internetu i sieci domowej oraz ruch w sieci. Tarcza programów jest w Tarcza.cs
    sealed partial class Okno
    {
        bool siecPracuje, wylacznikWidac, tarczaWidac; string siecCzeka;

        internal void StartSieci()
        {
            Sluza.Zmiana += ZmianaSluzy; Sluza.Dolacz(); RuchSieci.Start(); PilnujFolderow();
        }
        void KoniecSieci() { Sluza.Zmiana -= ZmianaSluzy; RuchSieci.Koniec(); foreach (var f in straze) f.Dispose(); straze.Clear(); }
        void ZmianaSluzy(bool sama) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (zamyka) return; if (sama) Melduj(Meldunki.Nowe, Tr("Internet i sieć domowa znowu działają"), Tr("Windows zakończył wyłącznik, więc wszystko wróciło"), Tr("Pokaż"), OtworzWylacznik, Kolo.Rysunek("internet"));
            Kacik.Zglos(); if (wylacznikWidac) RysujWylacznik(); else if (WidacSiec && nakladka.Visibility != Visibility.Visible) Rysuj(null, false);
        }));
        bool WidacSiec => w.T == Typ.Temat && w.Id == "Internet i sieć" && WidacKosmos;
        // rzeczy Orbita wśród stron ustawień Windows: gwiazdka zamiast nazwy strony
        void NaszaStrona(string co) { if (co == "*wylacznik") OtworzWylacznik(); else if (co == "*ruch") OtworzRuchSieci(); else if (co == "*programy") OtworzProgramy(); else OtworzTarcze(); }
        internal static string NazwaRzeczy((string Nazwa, string Co) x) => Tr(x.Co == "*wylacznik" ? "Wyłącznik internetu" : x.Co == "*tarcza" ? "Tarcza (firewall)" : x.Nazwa);
        Punkt PunktTematu((string Nazwa, string Co) x)
        {
            if (x.Co[0] != '*') return new Punkt { T = Tr(x.Nazwa), Obraz = ObrazPanelu(x.Nazwa), A = p => { var c = PanelWindows.Polecenie(x.Co); Puszczaj(c.co, Tr(x.Nazwa), false, c.arg); } };
            var q = new Punkt { T = Tr(x.Nazwa), A = p => NaszaStrona(x.Co) };
            if (x.Co == "*programy") q.Obraz = Kolo.Rysunek("odinstaluj");
            else if (x.Co == "*wylacznik") { q.Obraz = Kolo.Rysunek(_stany[Sluza.Stan].rys); q.Pod = Tr(new[] { "Wszystko działa", "Tylko sieć domowa", "Wszystko odcięte" }[Sluza.Stan]); }
            else if (x.Co == "*ruch") { q.Obraz = ObrazRuchu(); q.Pod = Tr("Dziś ") + RuchSieci.Ile(RuchSieci.Dnia(DateTime.Now).Razem); }
            else { int n = oslony?.Count ?? 0; q.Obraz = ObrazTarczy(n > 0 ? 1 : -1, Kolo.Rysunek("internet")); if (oslony != null) q.Pod = n == 0 ? Tr("Opuszczona") : Tr("Za osłoną: ") + n; else CzytajOslony(() => { if (WidacSiec && nakladka.Visibility != Visibility.Visible) Rysuj(null, false); }); }
            return q;
        }
        static ImageSource _ruch; static ImageSource ObrazRuchu()
        {
            if (_ruch != null) return _ruch; Brush G(uint a, uint b) => new LinearGradientBrush(((SolidColorBrush)Kolo.B(a)).Color, ((SolidColorBrush)Kolo.B(b)).Color, 90); var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 74, 74))));
            g.Children.Add(new GeometryDrawing(G(0xFF8FF5D9, 0xFF2AA98C), null, Geometry.Parse("M22,8 h14 v30 h12 L29,62 10,38 h12 Z"))); g.Children.Add(new GeometryDrawing(G(0xFFFFD08A, 0xFFE0893A), null, Geometry.Parse("M50,66 h12 V36 h9 L56,14 41,36 h9 Z"))); var i = new DrawingImage(g); i.Freeze(); return _ruch = i;
        }

        // wspólna rama paneli: tytuł, zdanie, krzyżyk i „Wróć”
        // Tarcza, wyłącznik i ruch w sieci mają jedną, stałą wielkość, także na dużym monitorze: czytelnie, ale bez zajmowania całego ekranu (właściciel 2026-12-28)
        const double OknoW = 1120, OknoH = 828; double SkalaOkna(double h) => Math.Min(1, 0.906 * h / Math.Max(1, Ekran.ActualHeight - 32));
        Canvas PanelSieci(double W, double H, string tytul, string opis, ImageSource znak, Action wroc, out Action<FrameworkElement, double, double, bool> Na, double wysoko = 1)
        {
            nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H), true); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c);
            Na = (e, x, y, zPrawej) => { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }; double x0 = 52;
            if (znak != null) { var im = new Image { Source = znak, Width = 96, Height = 96 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Na(im, 48, 22, false); x0 = 162; }
            var ty = NapisOkna(tytul, 34, true, Kolo.Mieta, 0); ty.TextWrapping = TextWrapping.NoWrap; Na(new Przewijany(ty, W - x0 - 120), x0, znak == null ? 30 : 32, false); var op = NapisOkna(opis, 19, false, Kolo.Szary, 0); Na(new Przewijany(op, W - x0 - 60), x0, znak == null ? 80 : 82, false);
            Na(ZamknijOkno(), 38, 30, true); var b = Przycisk(Tr("Wróć"), 18, wroc, true); b.Height = 50; b.MinWidth = 120; Na(b, 48, H - 82, true); NaSrodek(kap, W, H, wysoko); return c;
        }
        static StackPanel Pion(params UIElement[] l) { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var x in l) s.Children.Add(x); return s; }

        // ---------- wyłącznik ----------
        static readonly (string rys, string t, string o)[] _stany = { ("internet", "Wszystko\nwłączone", "Internet działa. Sieć domowa działa."), ("dom", "Tylko\nsieć domowa", "Strony i programy nie mają internetu. Drukarka, telewizor i komputery w domu działają."), ("p-klodka", "Wszystko\nodcięte", "Komputer jest sam. Nic nie wychodzi i nic nie wchodzi, także z domu.") };
        internal void OtworzWylacznik() { Dzwiek.Graj("menu"); Nakladka(); wylacznikWidac = true; poZamknieciu = () => { wylacznikWidac = false; PoPowrocie(() => { if (WidacSiec) Rysuj(null, false); }); }; RysujWylacznik(); PierwszyRaz("wylacznik", true); }
        void RysujWylacznik()
        {
            if (WElipsie) { WylacznikWElipsie(); return; }
            const double W = OknoW, H = 690, D = 236; PanelSieci(W, H, Tr("Internet i sieć domowa"), Tr("Kliknij kulę. Zmiana działa od razu, dla wszystkich programów."), null, ZamknijNakladke, out var Na, SkalaOkna(H)); double kol = (W - 104) / 3;
            for (int i = 0; i < 3; i++)
            {
                int s = i; var (rys, t, o) = _stany[i]; bool on = Sluza.Stan == i; double x = 52 + (i + 0.5) * kol; var k = new Kolo(D, Kolo.TloProgram, on ? Kolo.Mieta : Kolo.Linia, on ? 4 : 1); var im = new Image { Source = Kolo.Rysunek(rys), Width = 90, Height = 90, Margin = new Thickness(0, 0, 0, 8) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); k.Content = Pion(im, Kolo.T(Tr(t), 22)); System.Windows.Automation.AutomationProperties.SetName(k, Tr(t).Replace('\n', ' ')); k.Click += (q, e) => ZmienSiec(s); Na(k, x - D / 2, 130, false); if (on) k.Loaded += (q, e) => k.Focus();
                var op = Kolo.T(Tr(o), 17, FontWeights.Normal); op.Width = kol - 34; double y = 384; if (on) { var te = Kolo.T(Tr("Tak jest teraz"), 18, null, Kolo.Mieta); te.Width = kol; Na(te, x - kol / 2, y, false); y += 28; } Na(op, x - op.Width / 2, y, false);
            }
            var pas = new Border { Width = W - 104, Height = 54, CornerRadius = new CornerRadius(27), Background = Kolo.TloPola, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }; var n = Kolo.T("", 18, FontWeights.Normal); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; var wlk = Kolo.Mieta; var wyl = PanelWindows.Barwa(Pom);
            void R(string t, Brush b = null) => n.Inlines.Add(b == null ? new System.Windows.Documents.Run(t) : new System.Windows.Documents.Run(t) { Foreground = b, FontWeight = FontWeights.Bold }); 
            if (siecPracuje) R(siecCzeka, wlk); else { R(Tr("Internet") + ": "); R(Sluza.Stan == 0 ? Tr("włączony") : KiedyWylaczony(), Sluza.Stan == 0 ? wlk : wyl); R("          " + Tr("Sieć domowa") + ": "); R(Tr(Sluza.Stan == 2 ? "odcięta" : "włączona"), Sluza.Stan == 2 ? wyl : wlk); } pas.Child = new Przewijany(n) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) }; Na(pas, 52, 528, false);
            Na(new Przewijany(NapisOkna(Tr("Po ponownym uruchomieniu komputera wszystko wraca samo. Windows pyta o zgodę raz."), 17, false, Kolo.Szary, 0), W - 260), 56, H - 68, false);
        }
        static string KiedyWylaczony() { var od = Sluza.Od; return Tr("wyłączony od ") + (od.Date == DateTime.Today ? "" : od.ToString("d MMMM, ", Ku)) + od.ToString("HH:mm"); }
        internal void ZmienSiec(int stan)
        {
            if (siecPracuje || stan == Sluza.Stan) return; siecPracuje = true; siecCzeka = Tr(Sluza.Dziala() ? "Przełączam…" : "Czekam na Twoją zgodę w oknie Windows…"); Dzwiek.Graj("menu"); if (wylacznikWidac) RysujWylacznik();
            ThreadPool.QueueUserWorkItem(_ => { var blad = Sluza.Zrob("SIEC", stan.ToString()); Dispatcher.BeginInvoke(new Action(() =>
            {
                siecPracuje = false; if (zamyka) return; if (wylacznikWidac) RysujWylacznik(); if (blad != null) { MeldujZmiane(Meldunki.Blad, Tr("Internet i sieć zostają bez zmian"), blad, Tr("Spróbuj ponownie"), () => ZmienSiec(stan)); return; }
                MeldujZmiane(Meldunki.Gotowe, Tr(new[] { "Internet i sieć domowa włączone", "Internet wyłączony", "Internet i sieć domowa odcięte" }[stan]), Tr(new[] { "Wszystkie programy mają dostęp", "Sieć domowa działa dalej", "Komputer jest sam, aż włączysz sieć z powrotem" }[stan]));
            })); });
        }
    }
}
