using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎮 odczyt kontrolera (XInput: Xbox i zgodne). Brakującego szukamy rzadko i poza oknem, bo pytanie o pusty port potrafi trwać
    static class Pad
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Stan { internal uint Nr; internal ushort Przyciski; internal byte LT, RT; internal short LX, LY, RX, RY; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int Stan14(int nr, out Stan s);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int Stan91(int nr, out Stan s);
        static volatile bool _stary; static volatile int _nr = -1; static int _szuka, _kiedy = Environment.TickCount - 10000;
        internal const int Gora = 1, Dol = 2, Lewo = 4, Prawo = 8, Menu = 0x10, Widok = 0x20, L3 = 0x40, R3 = 0x80, LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
        static int Pytaj(int nr, out Stan s) { if (!_stary) try { return Stan14(nr, out s); } catch (DllNotFoundException) { _stary = true; } return Stan91(nr, out s); }
        internal static Func<Stan?> Czytaj = Odczyt;
        static Stan? Odczyt()
        {
            int nr = _nr; if (nr >= 0) { if (Pytaj(nr, out var s) == 0) return s; _nr = -1; }
            if (Environment.TickCount - _kiedy > 2000 && Interlocked.Exchange(ref _szuka, 1) == 0) { _kiedy = Environment.TickCount; ThreadPool.QueueUserWorkItem(_ => { try { for (int i = 0; i < 4; i++) if (Pytaj(i, out var x) == 0) { _nr = i; break; } } catch (Exception ex) { Dziennik.Blad(ex, "kontroler"); } finally { Interlocked.Exchange(ref _szuka, 0); } }); }
            return null;
        }
        // Gaming Machine steruje padem także poza grami? Wtedy jeden przycisk robiłby dwie rzeczy naraz
        internal static string PlikGier = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Kontroler", "profile.json");
        internal static bool DrugiProgram()
        {
            try
            {
                if (!File.Exists(PlikGier)) return false; var j = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(PlikGier));
                return j.TryGetValue("Enabled", out var e) && e is true && j.TryGetValue("Profiles", out var p) && p is System.Collections.IEnumerable l && l.OfType<Dictionary<string, object>>().Any(x => (x.TryGetValue("Exe", out var q) ? q as string : "") == "" && x.TryGetValue("Active", out var a) && a is true);
            }
            catch (Exception ex) { Dziennik.Blad(ex, "kontroler w Gaming Machine"); return false; }
        }
    }

    // 🎮 Orbit z kanapy (właściciel 2026-12-24). Domyślnie wyłączony; działa tylko, gdy Orbit jest na wierzchu, więc w grach i programach nic nie robi. Poza Orbitem jedno: przytrzymane Widok i Menu wracają do Kosmosu
    sealed partial class Okno
    {
        DispatcherTimer padZ; ushort padByly; int padKier = -1; double padPowtorz, padGlos, padObrot, padRazem = -1, padDymekOd = -1; bool padUzyty, padJest, padWrocil; string padWidok; ToolTip padDymek; FrameworkElement padOstatni;
        readonly System.Diagnostics.Stopwatch padCzas = new System.Diagnostics.Stopwatch(); readonly Dictionary<string, string> padPamiec = new Dictionary<string, string>(); internal Func<bool> PadNaWierzchu;

        internal void WlaczPada()
        {
            if (!U.Pad) { padZ?.Stop(); ZamknijLitery(); DymekPada(null); padUzyty = padJest = false; return; }
            if (padZ == null)
            {
                padZ = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(300) }; padZ.Tick += Dziennik.Pewnie(TykPada); padCzas.Start(); PadNaWierzchu = PadNaWierzchu ?? (() => IsActive);
                void Inne() { if (!padUzyty) return; padUzyty = false; DymekPada(null); }
                PreviewKeyDown += (s, e) => { if (!padPisze) Inne(); }; PreviewMouseDown += (s, e) => Inne(); Closing += (s, e) => padZ.Stop();
            }
            padZ.Start();
        }
        void TykPada()
        {
            var alarm = Application.Current?.Windows.OfType<OknoAlarmu>().FirstOrDefault(x => x.IsActive); bool nasz = alarm != null || PadNaWierzchu() && WindowState != WindowState.Minimized; var st = Pad.Czytaj(); double t = padCzas.Elapsed.TotalSeconds;
            var co = TimeSpan.FromMilliseconds(st == null ? 1000 : nasz ? 16 : 200); if (padZ.Interval != co) padZ.Interval = co;
            if ((st != null) != padJest) { padJest = st != null; padByly = st?.Przyciski ?? 0; padWrocil = true; if (nasz) Powiedz(Tr(padJest ? "Kontroler połączony" : "Kontroler rozłączony")); if (w.T == Typ.Dostosuj) Rysuj(null, false); }
            if (st == null) { padKier = -1; padRazem = -1; return; }
            var s = st.Value; int teraz = s.Przyciski, nowe = teraz & ~padByly; padByly = s.Przyciski;
            if (!nasz) { padKier = -1; ZamknijLitery(); DymekPada(null); bool razem = U.PadPowrot && (teraz & (Pad.Menu | Pad.Widok)) == (Pad.Menu | Pad.Widok); if (!razem) { padRazem = -1; return; } if (padRazem < 0) padRazem = t; else if (t - padRazem >= 0.6 && !Przestrzen.CudzyPelnyEkran()) { padRazem = double.MaxValue; padWrocil = true; DoKregow(); } return; }
            padRazem = -1; if (padWrocil) { if (teraz != 0) return; padWrocil = false; }   // to, co było wciśnięte przy powrocie, nic tu nie naciska
            if (powitanie != null) { if (nowe != 0) pominPowitanie(); return; }

            // kierunek: krzyżak albo lewa gałka; przytrzymany idzie dalej sam
            double x = 0, y = 0; if ((teraz & 15) != 0) { x = ((teraz & Pad.Prawo) != 0 ? 1 : 0) - ((teraz & Pad.Lewo) != 0 ? 1 : 0); y = ((teraz & Pad.Dol) != 0 ? 1 : 0) - ((teraz & Pad.Gora) != 0 ? 1 : 0); }
            else { x = s.LX / 32767.0; y = -s.LY / 32767.0; if (Math.Sqrt(x * x + y * y) < (padKier < 0 ? 0.55 : 0.4)) x = y = 0; }
            if (x == 0 && y == 0) padKier = -1;
            else
            {
                int k = (int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) & 7; bool nowy = padKier < 0 || (((k - padKier) & 7) is int ró && ró != 0 && ró != 1 && ró != 7);   // drobne drgnięcie gałki to dalej ten sam ruch
                if (nowy || t >= padPowtorz) { padKier = k; padPowtorz = t + (nowy ? 0.38 : 0.13); padUzyty = true; IdzPadem(new Vector(x, y), alarm); }
            }
            if (nowe != 0) padUzyty = true;
            if (alarm != null) { if ((nowe & Pad.A) != 0) NacisnijPadem(Keyboard.FocusedElement as FrameworkElement); else if ((nowe & Pad.B) != 0) alarm.Close(); return; }
            if (litery != null) { LiteryPada(nowe, t, teraz); return; }

            if ((nowe & Pad.A) != 0) { var f = TuPad(this); if (f == null) SkupPada(); else NacisnijPadem(f); }
            else if ((nowe & Pad.B) != 0) { if (!Cofnij() && NrKroku(-1) >= 0) Kroczek(-1); }   // na głównym ekranie B wraca do poprzedniego okna
            else if ((nowe & Pad.X) != 0) MenuPadem(TuPad(this));
            else if ((nowe & Pad.Y) != 0) { ZamknijNakladke(); szukaj.Focus(); OtworzLitery(szukaj); }
            else if ((nowe & Pad.Menu) != 0) { if (nakladka.Visibility == Visibility.Visible) ZamknijNakladke(); else Przejdz(Srodek()); }
            else if ((nowe & Pad.Widok) != 0) { ZamknijNakladke(); PodReka(IntPtr.Zero); }
            else if ((nowe & Pad.L3) != 0) { ZamknijNakladke(); DoSrodka(); }
            else if ((nowe & Pad.R3) != 0) { ZamknijNakladke(); OstatnieMiejsca(); }
            if (Math.Max(s.LT, s.RT) > 100 && t >= padGlos) { padGlos = t + 0.12; padUzyty = true; GlosniejCiszej(s.RT >= s.LT ? 2 : -2); }
            int ob = (teraz & Pad.RB) != 0 ? 1 : (teraz & Pad.LB) != 0 ? -1 : Math.Abs((int)s.RY) > 16000 ? s.RY < 0 ? 1 : -1 : Math.Abs((int)s.RX) > 16000 ? s.RX > 0 ? 1 : -1 : 0;
            if (ob == 0) padObrot = 0; else if (t >= padObrot && nakladka.Visibility != Visibility.Visible) { padObrot = t + (padObrot == 0 ? 0.4 : 0.16); padUzyty = true; Obroc(ob, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)); }
            if (padUzyty) PilnujPada(t);
        }

        // ---------- po czym się poruszać ----------
        static void Cele(DependencyObject o, List<FrameworkElement> l)
        {
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++)
            {
                var d = VisualTreeHelper.GetChild(o, i); if (!(d is UIElement u) || !u.IsVisible || !u.IsHitTestVisible || !u.IsEnabled) continue;
                if (d is ButtonBase || d is TextBox || d is ListaPlikow) { if (u.Focusable) l.Add((FrameworkElement)d); continue; } Cele(d, l);
            }
        }
        FrameworkElement ObszarPada(Window okno) => okno is OknoAlarmu ? (FrameworkElement)okno.Content : nakladka.Visibility == Visibility.Visible ? nakladka : Ekran;
        // element pod kontrolerem: ten z klawiaturą, o ile jest tam, gdzie teraz można chodzić
        FrameworkElement TuPad(Window okno) => Keyboard.FocusedElement is FrameworkElement f && (f is ButtonBase || f is TextBox || f is ListaPlikow) && f.IsVisible && ObszarPada(okno).IsAncestorOf(f) ? f : null;
        static Rect Gdzie(FrameworkElement e, FrameworkElement wobec) => e is Kolo k && k.Parent is Canvas c ? new Rect(c.TranslatePoint(new Point(k.Srodek.X - k.D / 2, k.Srodek.Y - k.D / 2), wobec), new Size(k.D, k.D)) : new Rect(e.TranslatePoint(new Point(0, 0), wobec), new Size(e.ActualWidth, e.ActualHeight));
        static ScrollViewer Lista(DependencyObject e) { while (e != null && !(e is ScrollViewer)) e = VisualTreeHelper.GetParent(e); return e as ScrollViewer; }
        static Point Srodek(Rect r) => new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        // najbliższy cel w stronę wychylenia: liczy się odległość, a odchylenie od kierunku kosztuje dodatkowo
        static FrameworkElement Najblizszy(Rect skad, Vector dokad, IEnumerable<(FrameworkElement e, Rect r)> l)
        {
            dokad.Normalize(); var o = Srodek(skad); FrameworkElement naj = null; double ile = double.MaxValue;
            foreach (var (e, r) in l)
            {
                var d = Srodek(r) - o; double wzdluz = d * dokad; if (wzdluz < 6) continue; double bok = Math.Abs(d.X * dokad.Y - d.Y * dokad.X);
                // szerokie rzeczy (wiersze, przyciski): bok liczy się od ich krawędzi
                double pol = Math.Abs(dokad.Y) * (skad.Width + r.Width) / 2 * 0.6 + Math.Abs(dokad.X) * (skad.Height + r.Height) / 2 * 0.6, zaBok = Math.Max(0, bok - pol); if (zaBok > wzdluz * 2.2) continue;
                double x = wzdluz + bok * 0.6 + zaBok * 1.8; if (x < ile) { ile = x; naj = e; }
            }
            return naj;
        }
        void IdzPadem(Vector v, Window alarm)
        {
            if (litery != null) { PoLiterach(v); return; }
            var okno = alarm ?? this; var tu = TuPad(okno); var ob = ObszarPada(okno); if (tu == null) { SkupPada(okno); return; }
            bool bok = Math.Abs(v.X) > Math.Abs(v.Y); if (tu is ListaPlikow lp && !bok && lp.Krok(v.Y > 0 ? 1 : -1)) return;   // po liście w dół i w górę, z jej końca dalej
            if (bok && tu == naSrodkuK && nakladka.Visibility != Visibility.Visible) { Obroc(v.X > 0 ? 1 : -1, new Point(0, 0)); return; }   // karuzela
            var l = new List<FrameworkElement>(); Cele(ob, l); var moja = Lista(tu); var skad = Gdzie(tu, ob);
            var cele = l.Where(e => e != tu).Select(e => (e, r: Gdzie(e, ob))).Where(x => { var li = Lista(x.e); if (li == null || li == moja) return true; var g = Gdzie(li, ob); var c = Srodek(x.r); return c.Y > g.Top && c.Y < g.Bottom; }).ToList();
            FrameworkElement cel = null; if (moja != null && !bok) { cel = Najblizszy(skad, v, cele.Where(x => Lista(x.e) == moja)); if (cel == null && (v.Y > 0 ? moja.VerticalOffset < moja.ScrollableHeight - 1 : moja.VerticalOffset > 1)) { if (moja is Spis sp) sp.Przesun(v.Y > 0 ? 1 : -1); return; } }   // z listy wychodzi się dopiero na jej końcu
            cel = cel ?? Najblizszy(skad, v, cele); if (cel != null) Skup(cel);
        }
        void Skup(FrameworkElement e)
        {
            if (e is TextBox b) literyPo = b; if (e is ListaPlikow lp) { e = lp.Wejdz(); } e.Focus(); if (Lista(e) is ScrollViewer sv) { if (sv is Spis s) s.Odslon(e); else e.BringIntoView(); }
            DymekPada(null); padOstatni = e; padDymekOd = padCzas.Elapsed.TotalSeconds + 0.6; if (ObszarPada(this) != nakladka && KluczPada(e) is string k) padPamiec[WidokPada()] = k;
        }
        string WidokPada() => w.T + "|" + w.Id + "|" + w.Sciezka + "|" + w.Tytul;
        static string KluczPada(FrameworkElement e) => (e as Kolo)?.Klucz ?? (System.Windows.Automation.AutomationProperties.GetName(e) is string n && n != "" ? n : null);
        // nowy widok: to, na czym się tu było ostatnio, a pierwszy raz - rzecz najbliżej środka
        void SkupPada(Window okno = null)
        {
            var ob = ObszarPada(okno ?? this); var l = new List<FrameworkElement>(); Cele(ob, l); if (l.Count == 0) return; if (l.Any(e => !(e is TextBox))) l.RemoveAll(e => e is TextBox);
            if (ob == Ekran && padPamiec.TryGetValue(WidokPada(), out var k) && l.FirstOrDefault(e => KluczPada(e) == k) is FrameworkElement byl) { Skup(byl); return; }
            if (ob == Ekran && Alfabet && spis?.IsVisible == true && l.Where(e => Lista(e) == spis && Gdzie(e, spis).Top >= -1).OrderBy(e => Gdzie(e, spis).Top).FirstOrDefault() is FrameworkElement wiersz) { Skup(wiersz); return; }   // lista zaczyna się od góry
            var c = new Point(ob.ActualWidth / 2, ob.ActualHeight / 2); var planety = ob == Ekran ? l.Where(e => pole.IsAncestorOf(e)).ToList() : l; Skup((planety.Count > 0 ? planety : l).OrderBy(e => (Srodek(Gdzie(e, ob)) - c).Length + (e is Kolo || Lista(e) != null ? 0 : 10000)).First());
        }
        void PilnujPada(double t)
        {
            var wi = WidokPada(); bool nowy = wi != padWidok; padWidok = wi; var tu = TuPad(this); if (tu == null || nowy && nakladka.Visibility != Visibility.Visible && tu != naSrodkuK && !pole.IsAncestorOf(tu) && !(tu is TextBox)) { SkupPada(); return; }
            // okienko z polem do wpisania: litery otwierają się same
            if (tu is TextBox b && b != literyPo && nakladka.Visibility == Visibility.Visible) { OtworzLitery(b); return; }
            if (tu == padOstatni && padDymekOd > 0 && t >= padDymekOd) { padDymekOd = -1; DymekPada(tu); }
        }
        // opis pod kółkami bez podpisu, tak jak po najechaniu myszą
        void DymekPada(FrameworkElement e)
        {
            if (padDymek != null) { padDymek.IsOpen = false; padDymek = null; } if (!(e?.ToolTip is ToolTip d)) return; d.PlacementTarget = e; d.Placement = PlacementMode.Bottom; d.IsOpen = true; padDymek = d;
        }

        // ---------- przyciski ----------
        void NacisnijPadem(FrameworkElement e)
        {
            DymekPada(null); if (e is TextBox b) OtworzLitery(b); else if (e is ListaPlikow l) l.NacisnijA(); else if (e is ButtonBase p) p.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, p));
        }
        void MenuPadem(FrameworkElement e)
        {
            if (e == null || nakladka.Visibility == Visibility.Visible) return; DymekPada(null); if (e is ListaPlikow l) { l.NacisnijX(); return; } var c = Srodek(Gdzie(e, Ekran)); var k = e as Kolo ?? (e.Tag as Func<Kolo>)?.Invoke(); if (k != null && (k.R != null || k.Miejsce != null || k.H != IntPtr.Zero)) { Menu(k, c); return; }
            e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = Mouse.MouseUpEvent }); if (nakladka.Visibility != Visibility.Visible) Powiedz(Tr("Ta rzecz nie ma menu. Przycisk A ją otworzy"));
        }

        // ---------- ustawienia ----------
        bool DrugiPad(Action potem) { if (!Pad.DrugiProgram()) return false; Pytanie(Tr("W Gaming Machine kontroler działa też poza grami. Wyłącz tam „Poza grami”, inaczej jeden przycisk zrobi dwie rzeczy naraz."), Tr("Rozumiem"), potem, true); return true; }
        Punkt PunktPada() => new Punkt { Obraz = Kolo.Rysunek("kontroler"), T = Tr("Kontroler do gier: ") + Tr(U.Pad ? padJest ? "działa" : "włączony, nie widzę go" : "wyłączony"), A = p => UstawieniaPada() };
        void UstawieniaPada()
        {
            var l = new List<(string, Action)> { (Tr(U.Pad ? "Wyłącz kontroler" : "Włącz kontroler"), () => { U.Pad = !U.Pad; Zapisz(); WlaczPada(); Rysuj(null, false); if (!U.Pad) Powiedz(Tr("Kontroler nie steruje już Orbitem")); else if (!DrugiPad(PrzyciskiPada)) PrzyciskiPada(); }), (Tr("Co robi który przycisk"), PrzyciskiPada),
                (Tr("Powrót z programu: ") + Tr(U.PadPowrot ? "tak" : "nie"), () => { U.PadPowrot = !U.PadPowrot; Zapisz(); Powiedz(Tr(U.PadPowrot ? "Przytrzymaj razem Widok i Menu, żeby wrócić z programu do Orbita" : "Z programu wracasz myszą albo klawiaturą")); }) };
            Krag(Srodek(), Tr("Kontroler do gier"), l, true, "kontroler", "u-jak", "u-start");
        }
        void PrzyciskiPada()
        {
            var l = new[] { ("Otwórz", "pad-a"), ("Wróć", "pad-b"), ("Menu tej rzeczy", "pad-x"), ("Szukaj i pisz", "pad-y"), ("Chodzenie po planetach", "pad-galka"), ("Pokaż następne", "pad-lb"), ("Ciszej i głośniej", "pad-lt"), ("Dokąd przejść", "pad-menu"), ("Pod ręką", "pad-widok"), ("Wciśnięta lewa: początek", "pad-galka"), ("Wciśnięta prawa: ostatnie miejsca", "pad-prawa") };
            Krag(Srodek(), Tr("Co robi który przycisk"), l.Select(x => (Tr(x.Item1), (Action)(() => { }))).ToList(), true, l.Select(x => x.Item2).ToArray());
        }
    }
}
