using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Velivo;
using VelivoSaveVault;
using static VelivoSaveVault.K;

namespace VelivoRamDysk
{
    static class Program
    {
        sealed class Cichy : IEkran { public void Odswiez() { } public void Dziennik(string t, Waga w) { } }
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length == 3 && a[0] == "--dysk-utworz" && int.TryParse(a[1], out var gb)) return Ram.AdminUtworz(gb, a[2]);
            if (a.Length == 2 && a[0] == "--dysk-usun") return Ram.AdminUsun(a[1]);
            if (a.Length == 2 && a[0] == "--shadery-plan") return Shadery.AdminPlan(a[1]);
            if (a.Contains("--shadery-anuluj")) return Shadery.AdminAnuluj();
            if (a.Contains("--przywroc")) { new Ram(new Cichy()).Odinstaluj(); return 0; }   // deinstalator: przeglądarki i TEMP wracają na SSD, znika też dysk utworzony przez program
            using (var one = new Mutex(true, @"Local\Velivo.RamDysk", out bool first))
            {
                if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\Velivo.RamDysk.Pokaz")) ev.Set(); } catch (Exception) { } return 0; }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var o = new Okno(); bool ukryte = a.Contains("--zasobnik") && StartZWindows.Zminimalizowany(Okno.Pid);
                app.Startup += (s, e) => o.Start(ukryte); app.SessionEnding += (s, e) => o.Wylogowanie(); app.Run(); return 0;
            }
        }
    }

    // makieta: dokumentacja/makieta-ram-dysk.html (etap 1: pamięć podręczna przeglądarek i TEMP)
    sealed class Okno : IEkran
    {
        internal const string Pid = "VelivoRamDysk"; const string Nazwa = "Velivo Gaming Machine – RAM-dysk";
        const string IkRam = "M4,8 H20 V16 H4 Z M7,16 V19 M11,16 V19 M15,16 V19 M7,11 H9 M11,11 H13 M15,11 H17", IkGlob = "M12,3.5 A8.5,8.5 0 1 1 12,20.5 A8.5,8.5 0 1 1 12,3.5 M3.5,12 H20.5 M12,3.5 C15,6.5 15,17.5 12,20.5 M12,3.5 C9,6.5 9,17.5 12,20.5", IkTemp = "M6,3 H15 L19,7 V21 H6 Z M9,12 H16 M9,16 H14", IkUst = "M4,7 H13 M17,7 H20 M4,17 H7 M11,17 H20 M15,5 A2,2 0 1 1 15,9 A2,2 0 1 1 15,5 M9,15 A2,2 0 1 1 9,19 A2,2 0 1 1 9,15", IkLog = "M5,4 H19 V20 H5 Z M8,8 H16 M8,12 H16 M8,16 H13", IkShad = "M12,3 L20,7.5 V16.5 L12,21 L4,16.5 V7.5 Z M4,7.5 L12,12 L20,7.5 M12,12 V21", IkTarcza = "M12,3 L20,6 V12 C20,17 16.5,20 12,21 C7.5,20 4,17 4,12 V6 Z M8.5,12 L11,14.5 L15.5,9.5";
        static readonly Brush CPrz = Turkus, CTemp = B(0xFF, 0xC0, 0x4D), CInne = B(0x8F, 0x7B, 0xEA); static readonly Brush[] Kolory = { B(0x15, 0x80, 0x3D), B(0x03, 0x69, 0xA1), B(0xB4, 0x53, 0x09), B(0xB4, 0x45, 0x7A), B(0xA3, 0x30, 0x3F), B(0x7C, 0x3A, 0xED), B(0x0E, 0x74, 0x90), B(0xA1, 0x62, 0x07) };
        readonly Ram ram; Window win; System.Windows.Forms.NotifyIcon tray; Dispatcher watek; readonly Shadery shadery; public Okno() { ram = new Ram(this); shadery = new Shadery(this, ram.log); }

        internal void Start(bool ukryte)
        {
            watek = Dispatcher.CurrentDispatcher; Zbuduj(); var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Velivo.RamDysk.Pokaz"); new Thread(() => { while (true) { ev.WaitOne(); watek.BeginInvoke(new Action(Pokaz)); } }) { IsBackground = true, Name = "pokaz" }.Start();
            var m = new System.Windows.Forms.ContextMenuStrip { Renderer = new CiemneMenu(), ShowImageMargin = true };
            System.Windows.Forms.ToolStripMenuItem Poz(string t, Action a) { var x = new System.Windows.Forms.ToolStripMenuItem(t); x.Click += (o, e) => a(); m.Items.Add(x); return x; }
            void Linia() => m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var st = Poz("", () => { }); st.Enabled = false; Linia(); Poz(Tr("Otwórz"), Pokaz); var mD = Poz("", () => Okna.Folder(ram.Litera + "\\")); Linia();
            var mP = Poz(Tr("Przeglądarki: pamięć podręczna w RAM"), () => ram.UstawPrzegladarki(!ram.ZPrzegladarkami)); var mT = Poz(Tr("Pliki tymczasowe w RAM"), () => ram.UstawTemp(!ram.ZTemp)); var mZ = Poz(Tr("Zwolnij miejsce w RAM"), ram.Zwolnij); Linia();
            var mWin = Poz(Tr("Startuj z Windows"), () => { UstawStart(!StartZWindows.Wlaczony(Pid)); Odswiez(); }); var mMini = Poz(Tr("Uruchamiaj zminimalizowany"), () => { StartZWindows.UstawZminimalizowany(Pid, !StartZWindows.Zminimalizowany(Pid)); Odswiez(); }); Linia(); Poz(Tr("Zakończ"), Zakoncz);
            m.Opening += (s, e) => { st.Text = Stan().t; mD.Text = Tr("Otwórz dysk ") + ram.Litera; mD.Visible = ram.Litera != null; mP.Enabled = mT.Enabled = mZ.Enabled = ram.Wlaczony && !ram.StaryDziala; mP.Checked = ram.ZPrzegladarkami; mT.Checked = ram.ZTemp; mWin.Checked = StartZWindows.Wlaczony(Pid); mMini.Checked = StartZWindows.Zminimalizowany(Pid); mMini.Enabled = mWin.Checked; };
            tray = new System.Windows.Forms.NotifyIcon { Text = "Velivo RAM-dysk", ContextMenuStrip = m, Visible = true }; try { tray.Icon = new System.Drawing.Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ramdysk.ico")); } catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); }; CentrumZasobnik.Podlacz(tray); ram.Start(); SprawdzShadery(false); if (!ukryte) Pokaz();
        }
        static void UstawStart(bool on) => StartZWindows.Ustaw(Pid, on ? "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --zasobnik" : null);
        void Pokaz() { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); }
        void Zakoncz() { ram.Koniec(false); tray.Visible = false; Application.Current.Shutdown(); }
        internal void Wylogowanie() { ram.Koniec(StartZWindows.Wlaczony(Pid)); }
        int Pytaj(string tytul, string tekst, params (string t, int w, bool gl, bool us)[] b) => Okienko(win, Nazwa, tytul, Przewijane(Tekst(tekst)), 640, Wysokosc(tekst), b);
        void Komunikat(string tytul, string tekst) => Pytaj(tytul, tekst, ("OK", 0, true, false));

        // ---------- okno ----------
        readonly List<RadioButton> zakladki = new List<RadioButton>(); readonly List<UIElement> widoki = new List<UIElement>(), stopki = new List<UIElement>();
        void Zbuduj()
        {
            win = new Window { Title = Nazwa, Width = Math.Min(1120, SystemParameters.WorkArea.Width - 20), Height = Math.Min(630, SystemParameters.WorkArea.Height - 20), MinWidth = 800, MinHeight = 450, Background = Win, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ramdysk.ico"))); } catch (Exception) { }
            win.Closing += (s, e) => { e.Cancel = true; win.Hide(); }; win.IsVisibleChanged += (s, e) => { ram.Widac = win.IsVisible; if (win.IsVisible) Odswiez(); };
            var g = Siatka(62, -1, 72); g.Width = 1104; g.Height = 591; var head = new DockPanel { Margin = new Thickness(18, 0, 18, 0) }; var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(tabs, Dock.Right); head.Children.Add(tabs);
            head.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Grad, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "V", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            head.Children.Add(Dwa(Tr("RAM-dysk"), "Velivo Gaming Machine", 19, new Thickness(12, 0, 0, 0))); Dodaj(g, head, 0);
            Widok(tabs, g, Tr("RAM-dysk"), IkRam, WidokDysk(), StopkaDysk()); Widok(tabs, g, Tr("Shadery"), IkShad, WidokShad(), StopkaShad()); Widok(tabs, g, Tr("Ustawienia"), IkUst, WidokUst(), StopkaUst()); Widok(tabs, g, Tr("Dziennik"), IkLog, WidokLog(), StopkaLog());
            win.Content = new Viewbox { Stretch = Stretch.Uniform, Child = g }; VelivoTlo.Podpis(win); zakladki[0].IsChecked = true;
        }
        void Widok(Panel tabs, Grid g, string nazwa, string ikona, UIElement w, UIElement stopka)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal }; var ik = Ikona(ikona, 19); ik.Margin = new Thickness(0, 0, 9, 0); r.Children.Add(ik); r.Children.Add(T(nazwa, 15, Fg, FontWeights.SemiBold)); int n = widoki.Count;
            var b = new RadioButton { Content = r, GroupName = "zakladki", Cursor = Cursors.Hand, Margin = new Thickness(n == 0 ? 0 : 12, 0, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x40, 0xFF, 0xFF, 0xFF), Najechane, 12, new Thickness(16, 9, 16, 10), HorizontalAlignment.Center, Wybrane, Jasna) };
            b.Checked += (s, e) => { for (int i = 0; i < widoki.Count; i++) widoki[i].Visibility = stopki[i].Visibility = i == n ? Visibility.Visible : Visibility.Collapsed; Odswiez(); if (n == 1) SprawdzShadery(true); }; w.Visibility = stopka.Visibility = Visibility.Collapsed; widoki.Add(w); stopki.Add(stopka); zakladki.Add(b); tabs.Children.Add(b); Dodaj(g, w, 1); Dodaj(g, stopka, 2);
        }

        // ---------- 1. RAM-dysk: pierwsze uruchomienie i stan ----------
        Border pasek, kolo; TextBlock stanT, stanD; Button bStan; Action stanCzyn; Grid pusty, dziala; CheckBox pPrz, pTemp, cTemp; TextBlock ileT, zT, tempD; TextBlock[] leg = new TextBlock[4]; Border[] cz = new Border[3]; Border tor; StackPanel wiersze; RadioButton rNie, rTak; UIElement sPusta, sDziala; Button bWlacz; bool wczytuje;
        UIElement WidokDysk()
        {
            stanT = Linijka("", 16, Fg, FontWeights.SemiBold); stanD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(stanT); st.Children.Add(stanD); kolo = Kolo(IkRam, Turkus); bStan = WPrawo(Btn("", () => stanCzyn?.Invoke())); bStan.Margin = new Thickness(0);
            var pd = new DockPanel(); pd.Children.Add(bStan); pd.Children.Add(kolo); pd.Children.Add(st); pasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            // nic nie rusza bez wyboru
            Border Kaf(string ik, Brush k, string t, string o, UIElement dol) { var x = Siatka(50, 30, -1, 34); var c = Kolo(ik, k, 44); c.HorizontalAlignment = HorizontalAlignment.Left; Dodaj(x, c, 0); var tt = T(t, 17, Fg, FontWeights.SemiBold); tt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(x, tt, 1); var op = T(o, 14.5, Dim); op.Margin = new Thickness(0, 8, 0, 0); Dodaj(x, op, 2); if (dol != null) Dodaj(x, dol, 3); return Karta(x); }
            pPrz = Ptaszek(T(Tr("Przenieś do RAM"), 15, Fg, FontWeights.SemiBold), false, on => Odswiez()); pTemp = Ptaszek(T(Tr("Przenieś do RAM"), 15, Fg, FontWeights.SemiBold), false, on => Odswiez());
            pusty = Kolumny(Kaf(IkRam, B(0x7C, 0x3A, 0xED), Tr("Dysk w pamięci"), Tr("Część pamięci RAM działa jak bardzo szybki dysk. Programy zapisują na nim swoje śmieci, a SSD mniej się zużywa.\n\nWielkość i literę dysku wybierzesz w Ustawieniach."), null), Kaf(IkGlob, B(0x0E, 0x9F, 0xB5), Tr("Przeglądarki"), Tr("Pamięć podręczna Chrome, Edge, Firefox i innych.\n\nZakładki, hasła i karty zostają na SSD. Strony po ponownym uruchomieniu komputera wczytają się za pierwszym razem trochę wolniej."), pPrz), Kaf(IkTemp, B(0xCA, 0x8A, 0x04), Tr("Pliki tymczasowe"), Tr("Śmieci programów i Windows (TEMP).\n\nZnikają same po wyłączeniu komputera. Bardzo duże instalatory mogą potrzebować więcej miejsca, niż ma dysk w RAM."), pTemp));
            // stan
            ileT = T("", 38, Fg, FontWeights.Bold); zT = T("", 15, Dim); zT.VerticalAlignment = VerticalAlignment.Bottom; zT.Margin = new Thickness(8, 0, 0, 7); var ile = new StackPanel { Orientation = Orientation.Horizontal }; ile.Children.Add(ileT); ile.Children.Add(zT);
            var pas = new StackPanel { Orientation = Orientation.Horizontal }; var kol = new[] { CPrz, CTemp, CInne }; for (int i = 0; i < 3; i++) pas.Children.Add(cz[i] = new Border { Background = kol[i], Width = 0 }); tor = new Border { Height = 14, CornerRadius = new CornerRadius(5), Background = Line, Margin = new Thickness(0, 6, 0, 6), Child = pas, ClipToBounds = true };
            var lewa = new StackPanel(); lewa.Children.Add(Tytul(Tr("Miejsce w RAM"), IkRam, B(0x7C, 0x3A, 0xED))); lewa.Children.Add(ile); lewa.Children.Add(tor); var naz = new[] { Tr("Przeglądarki"), Tr("Pliki tymczasowe"), Tr("Inne pliki"), Tr("Wolne") };
            for (int i = 0; i < 4; i++) { var d = new DockPanel { Height = 26 }; leg[i] = WPrawo(T("", 14, Dim)); d.Children.Add(leg[i]); d.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(4), Background = i < 3 ? kol[i] : Line, Margin = new Thickness(0, 0, 9, 0) }); var t = T(naz[i], 14); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); lewa.Children.Add(d); }
            RadioButton Kafel(string t, string o, bool on) { var r = new RadioButton { Content = Dwa(t, o, 14.5), GroupName = "tryb", Cursor = Cursors.Hand, Height = 52, Margin = new Thickness(on ? 10 : 0, 0, 0, 0), Template = Szablon(typeof(RadioButton), Brushes.Transparent, VelivoTlo.K(0x3A, 0xFF, 0xFF, 0xFF), Najechane, 12, new Thickness(14, 0, 14, 0), HorizontalAlignment.Left, Wybrane, Jasna) }; r.Checked += (s, e) => { if (!wczytuje) ram.UstawPrzegladarki(on); }; return r; }
            rNie = Kafel(Tr("Wyłączone"), Tr("wszystko zostaje na SSD"), false); rTak = Kafel(Tr("Pamięć podręczna w RAM"), Tr("hasła i zakładki zostają na SSD"), true); var ry = new Grid(); ry.ColumnDefinitions.Add(new ColumnDefinition()); ry.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(ry, rNie, 0); Dodaj(ry, rTak, 0, 1);
            wiersze = new StackPanel(); var op2 = Dwa(Tr("Pliki tymczasowe (TEMP) w RAM"), " ", 14.5); tempD = (TextBlock)op2.Children[1]; cTemp = Ptaszek(op2, false, on => ram.UstawTemp(on)); var prawa = Siatka(38, 58, -1, 52); Dodaj(prawa, Tytul(Tr("Przeglądarki"), IkGlob, B(0x0E, 0x9F, 0xB5)), 0); Dodaj(prawa, ry, 1); Dodaj(prawa, Przewijane(wiersze), 2); Dodaj(prawa, new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = cTemp }, 3);
            dziala = new Grid { Margin = new Thickness(18, 0, 18, 0) }; dziala.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) }); dziala.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); dziala.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(dziala, Karta(lewa), 0); Dodaj(dziala, Karta(prawa), 0, 2);
            var g = Siatka(71, -1); Dodaj(g, pasek, 0); Dodaj(g, pusty, 1); Dodaj(g, dziala, 1); return g;
        }
        UIElement StopkaDysk()
        {
            var a = Stopka(); bWlacz = Btn(Tr("Włącz RAM-dysk"), Wlacz, true, true); bWlacz.VerticalAlignment = VerticalAlignment.Center; a.Children.Add(bWlacz); var t = T(Tr("W każdej chwili wyłączysz i wszystko wróci na SSD."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; a.Children.Add(t); sPusta = a;
            var d = Stopka(); var z = Btn(Tr("Zwolnij miejsce w RAM"), ram.Zwolnij, true, true); z.VerticalAlignment = VerticalAlignment.Center; z.ToolTip = Tr("Czyści pamięć podręczną zamkniętych przeglądarek."); d.Children.Add(z); var o = WPrawo(Btn(Tr("Otwórz dysk"), () => Okna.Folder(ram.Litera + "\\"))); o.Margin = new Thickness(0); d.Children.Add(o); var t2 = T(Tr("Gdy w RAM kończy się miejsce, pamięć podręczna zamkniętych przeglądarek czyści się sama."), 13, Dim); t2.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t2); sDziala = d;
            var g = new Grid(); g.Children.Add(a); g.Children.Add(d); return g;
        }
        void Wlacz()
        {
            if (ram.Litera == null) { zakladki[2].IsChecked = true; Komunikat(Tr("Najpierw dysk"), Tr("Na tym komputerze nie ma jeszcze dysku w pamięci RAM. Utwórz go tutaj, w Ustawieniach, i włącz RAM-dysk jeszcze raz.")); return; }
            if (pPrz.IsChecked != true && pTemp.IsChecked != true) { Komunikat(Tr("Wybierz, co przenieść"), Tr("Zaznacz przeglądarki, pliki tymczasowe albo jedno i drugie.")); return; }
            ram.Wlacz(pPrz.IsChecked == true, pTemp.IsChecked == true);
        }
        // stan słowami; kolor: 0 szary/turkus, 1 zielony, 2 pomarańczowy
        (string t, string d, int k, string b, Action a) Stan()
        {
            if (!ram.Gotowy) return (Tr("Sprawdzam…"), " ", 0, null, null);
            if (ram.StaryDziala) return (Tr("RAM-dysk prowadzi teraz stary Gaming Machine"), Tr("Wyłącz w nim moduł RAM-dysk, a ten program przejmie go sam."), 2, null, null);
            if (ram.Litera == null) return (ram.Wlaczony ? Tr("Nie ma dysku w RAM") : Tr("RAM-dysk jest wyłączony"), Tr("Na tym komputerze nie ma jeszcze dysku w pamięci RAM."), 2, Tr("Utwórz dysk…"), () => zakladki[2].IsChecked = true);
            if (!ram.Wlaczony) { var c = ram.Przegladarki.Where(x => x.Podlaczona).Select(x => x.Nazwa).ToList(); return c.Count > 0 ? (Tr("Wyłączam – zamknij: ") + string.Join(", ", c), Tr("Ich pamięć podręczna wróci na SSD zaraz po zamknięciu."), 2, null, null) : (Tr("RAM-dysk jest wyłączony"), Tr("Niczego nie przeniosłem. Wybierz, co ma trafić do RAM."), 2, (string)null, (Action)null); }
            var cz2 = ram.ZPrzegladarkami ? ram.Przegladarki.Where(x => x.Jest && x.Dziala && !x.Podlaczona && !x.Pomijana).Select(x => x.Nazwa).ToList() : new List<string>(); Action wyl = () => ram.Wylacz();
            if (ram.MaloMiejsca) return (Tr("W RAM kończy się miejsce"), Tr("Zamknij przeglądarkę albo zwolnij miejsce. Większy dysk ustawisz w Ustawieniach."), 2, Tr("Wyłącz"), wyl);
            if (cz2.Count > 0) return (Tr("Zamknij na chwilę: ") + string.Join(", ", cz2), Tr("Przejście do RAM zrobi się samo zaraz po zamknięciu. Niczego nie zamykam za Ciebie."), 2, Tr("Wyłącz"), wyl);
            var nie = ram.ZPrzegladarkami ? ram.Przegladarki.Where(x => x.Jest && !x.Podlaczona && x.Zajete > 0).Select(x => x.Nazwa).ToList() : new List<string>(); if (nie.Count > 0) return (Tr("Nie udało się przenieść: ") + string.Join(", ", nie), Tr("Ponawiam co minutę. Zostają na SSD i działają normalnie."), 2, Tr("Wyłącz"), wyl);
            return (Tr("RAM-dysk działa: ") + ram.Litera, Tr("Zajęte ") + Mb(ram.Razem - ram.Wolne) + Tr(" z ") + Mb(ram.Razem), 1, Tr("Wyłącz"), wyl);
        }
        public void Odswiez()
        {
            if (watek == null) return; if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Odswiez)); return; } if (win == null || !win.IsVisible || stopki.Count < 4) return;
            wczytuje = true; var s = Stan(); stanT.Text = s.t; Napis(stanD, s.d); bStan.Visibility = s.b == null ? Visibility.Collapsed : Visibility.Visible; if (s.b != null) ((TextBlock)bStan.Content).Text = s.b; stanCzyn = s.a;
            pasek.Background = s.k == 1 ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : s.k == 2 ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); pasek.BorderBrush = s.k == 1 ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : s.k == 2 ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4); kolo.Background = s.k == 1 ? B(0x15, 0xA0, 0x6B) : s.k == 2 ? B(0xB4, 0x7A, 0x12) : B(0x0E, 0x9F, 0xB5);
            bool wl = ram.Wlaczony; pusty.Visibility = sPusta.Visibility = wl ? Visibility.Collapsed : Visibility.Visible; dziala.Visibility = sDziala.Visibility = wl ? Visibility.Visible : Visibility.Collapsed; bWlacz.IsEnabled = !ram.StaryDziala && ram.Gotowy && !ram.Zajety;
            if (wl)
            {
                long r = Math.Max(1, ram.Razem), z = ram.Razem - ram.Wolne, p = ram.Przegladarki.Sum(x => x.WRam), t = ram.WTemp, i = Math.Max(0, z - p - t); if (ram.Litera == null) { z = p = t = i = 0; } var w = new[] { p, t, i, ram.Litera == null ? 0 : ram.Wolne };
                ileT.Text = Mb(z); zT.Text = Tr("z ") + (ram.Litera == null ? "–" : Mb(ram.Razem)); for (int k = 0; k < 4; k++) leg[k].Text = Mb(w[k]); for (int k = 0; k < 3; k++) cz[k].Width = tor.ActualWidth * Math.Min(1, w[k] / (double)r);
                (ram.ZPrzegladarkami ? rTak : rNie).IsChecked = true; Zaznacz(cTemp, ram.ZTemp); Napis(tempD, ram.ZTemp && ram.Litera != null ? ram.Litera + @"\Temp" + Tr(" · po wyłączeniu wraca poprzednie miejsce") : Tr("teraz na SSD")); RysujPrzegladarki();
            }
            OdswiezShad(); OdswiezUst(); wczytuje = false;
        }
        string znak;
        void RysujPrzegladarki()
        {
            var l = ram.Przegladarki.Where(x => x.Jest).ToList(); string S(Przegladarka b) => b.Pomijana ? Tr("cały profil w RAM ze starego programu") : !ram.ZPrzegladarkami ? (b.Podlaczona ? Tr("zamknij, żeby wróciła na SSD") : Tr("na SSD")) : !b.Podlaczona ? (b.Dziala ? Tr("czeka na zamknięcie") : b.Zajete > 0 ? Tr("na SSD") : Tr("przenoszę…")) : (b.Dziala ? Tr("działa · ") : Tr("zamknięta · ")) + Mb(b.WRam) + Tr(" w RAM");
            var n = string.Join("|", l.Select(b => b.Nazwa + S(b))); if (n == znak) return; znak = n; wiersze.Children.Clear();   // tylko przy zmianie
            if (l.Count == 0) wiersze.Children.Add(T(Tr("Nie znalazłem przeglądarek."), 14, Dim)); int k = 0;
            foreach (var b in l) { var d = new DockPanel { Height = 46 }; var t = WPrawo(T(S(b), 13.5, b.Podlaczona && b.Dziala ? Ok : b.Pomijana || (b.Dziala && ram.ZPrzegladarkami != b.Podlaczona) ? Warn : Dim)); d.Children.Add(t); d.Children.Add(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = Kolory[k++ % Kolory.Length], VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = b.Nazwa.Substring(0, 1), FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); d.Children.Add(Dwa(b.Nazwa, Tr("profile: ") + b.Profile.Length, 15, new Thickness(12, 0, 10, 0))); wiersze.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = d }); }
        }

        // ---------- 2. shadery ----------
        TextBlock shT, shD, shF; Border shPasek; Button bFolder, bRestart, bPrzenies, bAnuluj; StackPanel shWiersze; readonly HashSet<string> shWybor = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string shZnak; int shTrwa;
        UIElement WidokShad()
        {
            shT = Linijka("", 16, Fg, FontWeights.SemiBold); shD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(shT); st.Children.Add(shD); bRestart = WPrawo(Btn(Tr("Uruchom ponownie…"), Restart)); bRestart.Margin = new Thickness(0);
            var pd = new DockPanel(); pd.Children.Add(bRestart); pd.Children.Add(Kolo(IkShad, Turkus)); pd.Children.Add(st); shPasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            TextBlock Op(string t) { var x = T(t, 14.5, Dim); x.Margin = new Thickness(0, 8, 0, 0); return x; }
            var l = new StackPanel(); l.Children.Add(Tytul(Tr("Nowe miejsce"), IkShad, B(0x7C, 0x3A, 0xED))); shF = T("", 15, Fg, FontWeights.SemiBold); shF.Margin = new Thickness(0, 6, 0, 0); l.Children.Add(shF); bFolder = Btn(Tr("Wybierz folder…"), WybierzFolder); bFolder.Margin = new Thickness(0, 12, 0, 4); l.Children.Add(bFolder);
            l.Children.Add(Op(Tr("Shadery to gotowe efekty, które gra zapisuje, żeby się nie zacinać. Potrafią zająć wiele GB na dysku systemowym."))); l.Children.Add(Op(Tr("Podczas pracy komputera trzyma je sterownik karty, dlatego przeniosą się przy ponownym uruchomieniu.")));
            shWiersze = new StackPanel(); var p = Siatka(42, -1); Dodaj(p, Tytul(Tr("Shadery na tym komputerze"), IkShad, B(0x0E, 0x9F, 0xB5)), 0); Dodaj(p, Przewijane(shWiersze), 1);
            var d = new Grid { Margin = new Thickness(18, 0, 18, 0) }; d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) }); d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); d.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(d, Karta(l), 0); Dodaj(d, Karta(p), 0, 2); var g = Siatka(71, -1); Dodaj(g, shPasek, 0); Dodaj(g, d, 1); return g;
        }
        UIElement StopkaShad()
        {
            var d = Stopka(); bPrzenies = Btn(Tr("Przenieś przy ponownym uruchomieniu"), Zaplanuj, true, true); bPrzenies.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(bPrzenies); bAnuluj = WPrawo(Btn(Tr("Anuluj przenoszenie"), () => Shad(shadery.Anuluj))); bAnuluj.Margin = new Thickness(0); d.Children.Add(bAnuluj);
            var t = T(Tr("Gry działają jak dotąd. W każdej chwili przywrócisz shadery na dawne miejsce."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return d;
        }
        void SprawdzShadery(bool rozmiary) => Task.Run(() => { if (Interlocked.Exchange(ref shTrwa, 1) == 1) return; try { shadery.Sprawdz(rozmiary); } catch (Exception ex) { shadery.Praca = null; Dziennik(Tr("Błąd: ") + ex.Message, Waga.Blad); } finally { shTrwa = 0; } });
        // czynność w tle; komunikat tylko, gdy się nie udała
        void Shad(Func<string> f) => Task.Run(() => { string b; try { b = f(); } catch (Exception ex) { b = ex.Message; } try { shadery.Sprawdz(true); } catch (Exception ex) { b = b ?? ex.Message; } watek.BeginInvoke(new Action(() => { shZnak = null; Odswiez(); if (b != null) Komunikat(Tr("Shadery"), b); })); });
        void WybierzFolder()
        {
            using (var o = new System.Windows.Forms.FolderBrowserDialog { Description = Tr("Gdzie trzymać shadery?"), SelectedPath = shadery.Folder ?? "" }) { if (o.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string b; try { b = shadery.UstawFolder(o.SelectedPath, ram.Litera); } catch (Exception ex) { b = ex.Message; } Odswiez(); if (b != null) Komunikat(Tr("Shadery"), b); }
        }
        void Zaplanuj()
        {
            var co = shadery.Lista.Where(c => !c.Przeniesiony && shWybor.Contains(c.Sciezka)).ToList(); if (co.Count == 0) { Komunikat(Tr("Shadery"), Tr("Zaznacz na liście, co przenieść.")); return; } if (shadery.Folder == null) { Komunikat(Tr("Shadery"), Tr("Najpierw wybierz folder, w którym chcesz trzymać shadery.")); return; }
            var l = ram.Litera; Shad(() => shadery.Zaplanuj(co, l));
        }
        void Restart() { if (Pytaj(Tr("Uruchomić komputer ponownie?"), Tr("Zapisz najpierw swoją pracę w innych programach. Zwykłe „Zamknij” nie wystarczy, potrzebne jest „Uruchom ponownie”."), (Tr("Nie teraz"), 0, false, false), (Tr("Uruchom ponownie"), 1, true, false)) == 1) Okna.Cicho("shutdown.exe", "/r /t 0", 3000); }
        void OdswiezShad()
        {
            var l = shadery.Lista; int plan = l.Count(c => c.Zaplanowany), ok = l.Count(c => c.Przeniesiony), brak = l.Count(c => c.BrakCelu); var pr = shadery.Praca; int k;
            if (pr != null) { shT.Text = pr; Napis(shD, Tr("Możesz normalnie pracować.")); k = 0; }
            else if (!shadery.Gotowe) { shT.Text = Tr("Sprawdzam…"); Napis(shD, " "); k = 0; }
            else if (plan > 0) { shT.Text = Tr("Uruchom komputer ponownie, żeby przenieść shadery"); Napis(shD, Tr("Windows zamieni foldery, zanim zajmie je sterownik karty. Potem otwórz ten program, a przeniesie zawartość. Wybrane: ") + plan); k = 2; }
            else if (brak > 0) { shT.Text = Tr("Nie ma dysku, na którym są shadery"); Napis(shD, Tr("Podłącz go albo kliknij „Przywróć” na liście. Gry działają, ale nie zapisują shaderów.")); k = 2; }
            else if (ok > 0) { shT.Text = Tr("Shadery są na wybranym miejscu"); Napis(shD, Tr("Przeniesione: ") + ok); k = 1; }
            else { shT.Text = l.Length == 0 ? Tr("Nie znalazłem shaderów na tym komputerze") : Tr("Shadery są na zwykłym miejscu"); Napis(shD, l.Length == 0 ? " " : Tr("Wybierz folder, zaznacz, co przenieść, i potwierdź.")); k = 0; }
            shPasek.Background = k == 1 ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : k == 2 ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); shPasek.BorderBrush = k == 1 ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : k == 2 ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4);
            bRestart.Visibility = bAnuluj.Visibility = plan > 0 && pr == null ? Visibility.Visible : Visibility.Collapsed; bPrzenies.IsEnabled = pr == null && plan == 0 && l.Any(c => !c.Przeniesiony); bFolder.IsEnabled = pr == null && plan == 0; Napis(shF, shadery.Folder ?? Tr("Jeszcze nie wybrane"));
            var n = pr + string.Join("|", l.Select(c => c.Sciezka + c.Rozmiar + c.Przeniesiony + c.Zaplanowany + c.BrakCelu)); if (n == shZnak) return; shZnak = n; shWiersze.Children.Clear();
            foreach (var c in l)
            {
                var d = new DockPanel { Height = 50 }; UIElement prawo;
                if (c.Przeniesiony) { var b = WPrawo(Btn(Tr("Przywróć"), () => Shad(() => shadery.Przywroc(c)))); b.Margin = new Thickness(0); b.IsEnabled = pr == null; prawo = b; } else prawo = WPrawo(T(Mb(c.Rozmiar), 13.5, Dim)); d.Children.Add(prawo);
                var op = Dwa(Tr(c.Nazwa), c.BrakCelu ? Tr("nie ma dysku docelowego") : c.Przeniesiony ? Mb(c.Rozmiar) + " · " + (c.Cel ?? "") : c.Zaplanowany ? Tr("czeka na ponowne uruchomienie") : c.Sciezka, 14.5); op.ToolTip = c.Sciezka;
                if (c.Przeniesiony) d.Children.Add(op); else { var p = Ptaszek(op, shWybor.Contains(c.Sciezka) || c.Zaplanowany, on => { if (on) shWybor.Add(c.Sciezka); else shWybor.Remove(c.Sciezka); }); p.IsEnabled = pr == null && plan == 0; d.Children.Add(p); }
                shWiersze.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = d });
            }
        }

        // ---------- 3. ustawienia ----------
        TextBlock dyskT; Button bUtworz, bUsun, bPobierz, lGB, lLit; StackPanel wybor; int gb = 8; string lit = "Z"; CheckBox cWin, cMini;
        UIElement WidokUst()
        {
            StackPanel Sp(UIElement t, params UIElement[] e) { var s = new StackPanel(); s.Children.Add(t); foreach (var x in e) s.Children.Add(x); return s; }
            TextBlock Op(string t) { var x = T(t, 14.5, Dim); x.Margin = new Thickness(0, 6, 0, 0); return x; }
            int r = Ram.RamGB; var gbs = new[] { 2, 4, 8, 16, 32, 64 }.Where(x => x <= Math.Max(2, r / 2)).ToArray(); gb = gbs.LastOrDefault(x => x <= 8 && x <= Math.Max(2, r / 4)); if (gb == 0) gb = gbs[0]; var lits = "ZYXWVURQ".Select(c => c.ToString()).Where(c => !Directory.Exists(c + ":\\")).ToArray(); if (lits.Length > 0) lit = lits[0];
            UIElement Wiersz(string t, Button b) { var d = new DockPanel { Height = 38 }; b.Margin = new Thickness(0); d.Children.Add(WPrawo(b)); var x = T(t, 14.5); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); return d; }
            lGB = Lista(gbs.Select(x => x + " GB").ToArray(), Array.IndexOf(gbs, gb), i => gb = gbs[i]); lLit = Lista(lits.Length == 0 ? new[] { "–" } : lits.Select(x => x + ":").ToArray(), 0, i => { if (lits.Length > 0) lit = lits[i]; });
            wybor = new StackPanel(); wybor.Children.Add(Wiersz(Tr("Wielkość"), lGB)); wybor.Children.Add(Wiersz(Tr("Litera"), lLit)); wybor.Children.Add(Op(Tr("Ten komputer ma RAM: ") + r + " GB. " + Tr("Zostaw dość pamięci dla gier i programów.")));
            dyskT = Op(""); bUtworz = Btn(Tr("Utwórz dysk"), Utworz, false, true); bUsun = Btn(Tr("Usuń dysk…"), Usun); bPobierz = Btn(Tr("Strona AIM Toolkit"), () => Okna.Otworz("https://sourceforge.net/projects/aim-toolkit/")); foreach (var b in new[] { bUtworz, bUsun, bPobierz }) b.Margin = new Thickness(0, 12, 0, 0);
            return Kolumny(Karta(Sp(Tytul(Tr("Dysk"), IkRam, B(0x7C, 0x3A, 0xED)), dyskT, wybor, bUtworz, bUsun, bPobierz)), Karta(Sp(Tytul(Tr("Co trafia do RAM"), IkGlob, B(0x0E, 0x9F, 0xB5)), Op(Tr("Tylko to, co przeglądarki i programy i tak wyrzucają: pamięć podręczna i pliki tymczasowe.")), Op(Tr("Hasła, zakładki, historia, karty i rozszerzenia zostają na SSD.")), Op(Tr("Program nigdy nie zamyka przeglądarki. Gdy działa, czeka, aż zamkniesz ją sam.")))),
                Karta(Sp(Tytul(Tr("Bezpieczeństwo"), IkTarcza, B(0x15, 0xA0, 0x6B)), Op(Tr("Zawartość dysku w RAM znika po wyłączeniu komputera albo braku prądu. Tutaj to same śmieci, więc nic ważnego nie ginie.")), Op(Tr("Wyłączenie, zamknięcie albo odinstalowanie programu przywraca foldery przeglądarek i poprzednie miejsce plików tymczasowych.")), Op(Tr("Gdy dysk się nie pojawi, wszystko samo wraca na SSD.")))));
        }
        UIElement StopkaUst()
        {
            var d = Stopka(); d.LastChildFill = false; cWin = Ptaszek(T(Tr("Startuj z Windows"), 15, Fg, FontWeights.SemiBold), false, on => { UstawStart(on); Odswiez(); }); cMini = Ptaszek(T(Tr("Uruchamiaj zminimalizowany"), 15, Fg, FontWeights.SemiBold), true, on => StartZWindows.UstawZminimalizowany(Pid, on)); cMini.ToolTip = Tr("Przy starcie Windows program czeka przy zegarze, bez okna.");
            d.Children.Add(WPrawo(T(Tr("Bez startu z Windows przeglądarki wracają na SSD przy wyłączaniu komputera"), 13, Dim))); foreach (var c in new[] { cWin, cMini }) { c.Height = 32; c.Margin = new Thickness(0, 0, 18, 0); d.Children.Add(c); } return d;
        }
        bool trwaDysk;
        void OdswiezUst()
        {
            bool jest = ram.Litera != null, moj = Ram.MojeZadanie(), im = Ram.MaImDisk; Napis(dyskT, trwaDysk ? Tr("Czekam na Windows…") : jest ? Tr("Dysk w RAM: ") + ram.Litera + " · " + Mb(ram.Razem) + (moj ? "" : Tr("\nUtworzył go inny program (np. AIM Toolkit), więc wielkość zmienisz w nim.")) : im ? Tr("Dysk powstanie przy każdym starcie Windows. Windows raz zapyta o zgodę administratora.") : Tr("Dysk w RAM utworzysz bezpłatnym programem AIM Toolkit (nowa wersja ImDisk). Zaznacz w nim „Utwórz folder TEMP”, a ten program znajdzie dysk sam."));
            wybor.Visibility = bUtworz.Visibility = !jest && im && !trwaDysk ? Visibility.Visible : Visibility.Collapsed; bUsun.Visibility = jest && moj && !trwaDysk ? Visibility.Visible : Visibility.Collapsed; bPobierz.Visibility = !jest && !im ? Visibility.Visible : Visibility.Collapsed;
            Zaznacz(cWin, StartZWindows.Wlaczony(Pid)); Zaznacz(cMini, StartZWindows.Zminimalizowany(Pid)); cMini.IsEnabled = cWin.IsChecked == true;
        }
        void Dysk(Func<string> f, string dobrze) { trwaDysk = true; Odswiez(); Task.Run(f).ContinueWith(t => watek.BeginInvoke(new Action(() => { trwaDysk = false; Odswiez(); Komunikat(Tr("Dysk w RAM"), t.IsFaulted ? t.Exception.GetBaseException().Message : t.Result ?? dobrze); }))); }
        void Utworz() { int g = gb; string l = lit; Dysk(() => ram.DyskUtworz(g, l), Tr("Dysk jest gotowy. Teraz wybierz, co przenieść do RAM.")); }
        void Usun() { if (Pytaj(Tr("Usunąć dysk w RAM?"), Tr("Zniknie wszystko, co na nim leży. Windows zapyta o zgodę administratora."), (Tr("Anuluj"), 0, false, false), (Tr("Usuń dysk"), 1, false, true)) == 1) Dysk(ram.DyskUsun, Tr("Dysk usunięty.")); }

        // ---------- 4. dziennik ----------
        StackPanel logRows; ScrollViewer logSv;
        UIElement WidokLog() { logRows = new StackPanel(); logSv = Przewijane(logRows); var k = Karta(logSv); k.Margin = new Thickness(18, 0, 18, 0); return k; }
        UIElement StopkaLog() { var d = Stopka(); d.LastChildFill = false; var b = Btn(Tr("Otwórz plik dziennika"), () => Okna.Otworz(Ram.DziennikPlik)); b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b); var c = WPrawo(Btn(Tr("Wyczyść okno"), () => logRows.Children.Clear())); c.Margin = new Thickness(0); d.Children.Add(c); return d; }
        public void Dziennik(string t, Waga w)
        {
            if (watek == null) return; if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(() => Dziennik(t, w))); return; } if (logRows == null) return;
            var d = new DockPanel { Margin = new Thickness(0, 1, 6, 1) }; var g = T(DateTime.Now.ToString("HH:mm:ss"), 13, Dim); g.Width = 66; d.Children.Add(g); d.Children.Add(T(t, 13.5, w == Waga.Blad ? Hot : w == Waga.Uwaga ? Warn : w == Waga.Dobrze ? Ok : w == Waga.Cicho ? Dim : Fg)); logRows.Children.Add(d); if (logRows.Children.Count > 500) logRows.Children.RemoveAt(0); logSv.ScrollToEnd();
        }
    }
}
