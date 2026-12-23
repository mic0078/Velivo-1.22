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
        static int Main(string[] a) { var k = Polecenie(a); if (k == null) Rama.Uruchom(a, "Velivo.RamDysk", Okno.Pid, ukryte => new Okno().Start(ukryte)); return k ?? 0; }
        // uruchomienia pomocnicze bez okna (zgoda administratora, deinstalator); null = zwykłe uruchomienie programu
        internal static int? Polecenie(string[] a)
        {
            if (a.Length == 3 && a[0] == "--dysk-utworz" && int.TryParse(a[1], out var gb)) return Ram.AdminUtworz(gb, a[2]);
            if (a.Length == 5 && a[0] == "--dysk-zmien" && int.TryParse(a[1], out var gz)) return Ram.AdminZmien(gz, a[2], a[3], a[4] == "moj");
            if (a.Length == 2 && a[0] == "--dysk-usun") return Ram.AdminUsun(a[1]);
            if (a.Length == 2 && a[0] == "--shadery-plan") return Shadery.AdminPlan(a[1]);
            if (a.Contains("--shadery-anuluj")) return Shadery.AdminAnuluj();
            if (a.Contains("--przywroc")) { new Ram(new Cichy()).Odinstaluj(); return 0; }   // deinstalator: przeglądarki i TEMP wracają na SSD, znika też dysk utworzony przez program
            return null;
        }
    }

    // makieta: dokumentacja/makieta-ram-dysk.html (etap 1: pamięć podręczna przeglądarek i TEMP)
    sealed class Okno : IEkran
    {
        internal const string Pid = "VelivoRamDysk"; string Nazwa => rama.Nazwa;
        const string IkRam = "M4,8 H20 V16 H4 Z M7,16 V19 M11,16 V19 M15,16 V19 M7,11 H9 M11,11 H13 M15,11 H17", IkGlob = "M12,3.5 A8.5,8.5 0 1 1 12,20.5 A8.5,8.5 0 1 1 12,3.5 M3.5,12 H20.5 M12,3.5 C15,6.5 15,17.5 12,20.5 M12,3.5 C9,6.5 9,17.5 12,20.5", IkTemp = "M6,3 H15 L19,7 V21 H6 Z M9,12 H16 M9,16 H14", IkUst = Rama.IkUst, IkShad = "M12,3 L20,7.5 V16.5 L12,21 L4,16.5 V7.5 Z M4,7.5 L12,12 L20,7.5 M12,12 V21", IkTarcza = "M12,3 L20,6 V12 C20,17 16.5,20 12,21 C7.5,20 4,17 4,12 V6 Z M8.5,12 L11,14.5 L15.5,9.5";
        static readonly Brush CPrz = Turkus, CTemp = B(0xFF, 0xC0, 0x4D), CInne = B(0x8F, 0x7B, 0xEA); static readonly Brush[] Kolory = { B(0x15, 0x80, 0x3D), B(0x03, 0x69, 0xA1), B(0xB4, 0x53, 0x09), B(0xB4, 0x45, 0x7A), B(0xA3, 0x30, 0x3F), B(0x7C, 0x3A, 0xED), B(0x0E, 0x74, 0x90), B(0xA1, 0x62, 0x07) };
        readonly Ram ram; Rama rama; Window win; Dispatcher watek; Zakladka zDysk, zShad, zUst; readonly Shadery shadery; public Okno() { ram = new Ram(this); shadery = new Shadery(this, ram.log); }

        internal Rama Start(bool ukryte) { var r = new Rama(Pid, "Velivo Game Cache", "Game Cache", "Velivo Labs", "ramdysk.ico"); Podlacz(r); r.Gotowe(ukryte); return r; }
        // zakładki i menu ikony tej części w podanej ramie (własnej albo wspólnej z Save Vault)
        internal void Podlacz(Rama r)
        {
            rama = r; win = r.Win; watek = r.Watek; zDysk = r.Zakladka(Tr("RAM-dysk"), IkRam, WidokDysk(), StopkaDysk(), Odswiez); zShad = r.Zakladka(Tr("Shadery"), IkShad, WidokShad(), StopkaShad(), () => { Odswiez(); SprawdzShadery(true); }); zUst = r.Zakladka(Tr("Ustawienia"), IkUst, WidokUst(), StopkaUst(), Odswiez, true); r.PrzyciskDziennika(Tr("Otwórz plik dziennika"), () => Okna.Otworz(Ram.DziennikPlik));
            var m = r.MenuCzesci(); System.Windows.Forms.ToolStripMenuItem Poz(string t, Action a) => Rama.Pozycja(m, t, a);
            var st = Poz("", null); st.Enabled = false; Rama.Linia(m); Poz(Tr("Otwórz"), () => { r.Pokaz(); zDysk.Pokaz(); }); var mD = Poz("", () => Okna.Folder(ram.Litera + "\\")); Rama.Linia(m);
            var mP = Poz(Tr("Przeglądarki: pamięć podręczna w RAM"), () => ram.UstawPrzegladarki(!ram.ZPrzegladarkami)); var mT = Poz(Tr("Pliki tymczasowe w RAM"), () => ram.UstawTemp(!ram.ZTemp)); var mZ = Poz(Tr("Zwolnij miejsce w RAM"), ram.Zwolnij); Poz(Tr("Shadery"), () => { r.Pokaz(); zShad.Pokaz(); });
            r.OtwieraMenu += () => { st.Text = Stan().t; mD.Text = Tr("Otwórz dysk ") + ram.Litera; mD.Visible = ram.Litera != null; mP.Enabled = mT.Enabled = mZ.Enabled = ram.Wlaczony && !ram.StaryDziala; mP.Checked = ram.ZPrzegladarkami; mT.Checked = ram.ZTemp; };
            win.IsVisibleChanged += (s, e) => { ram.Widac = win.IsVisible; if (win.IsVisible) Odswiez(); }; r.Rusza += () => { ram.Start(); SprawdzShadery(false); }; r.Konczy += z => shadery.ProbaKoniecProgramu(); r.Konczy += ram.Koniec;
        }
        int Pytaj(string tytul, string tekst, params (string t, int w, bool gl, bool us)[] b) => Okienko(win, Nazwa, tytul, Przewijane(Tekst(tekst)), 640, Wysokosc(tekst), b);
        void Komunikat(string tytul, string tekst) => Pytaj(tytul, tekst, ("OK", 0, true, false));

        // ---------- 1. RAM-dysk: pierwsze uruchomienie i stan ----------
        KoloStanu kolo, shKolo; Border pasek; TextBlock stanT, stanD; Button bStan; Action stanCzyn; Grid pusty, dziala; CheckBox pPrz, pTemp, cTemp; TextBlock ileT, zT, tempD; TextBlock[] leg = new TextBlock[4]; Border[] cz = new Border[3]; Border tor; StackPanel wiersze; UIElement sPusta, sDziala; Button bWlacz;
        UIElement WidokDysk()
        {
            stanT = Linijka("", 16, Fg, FontWeights.SemiBold); stanD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(stanT); st.Children.Add(stanD); kolo = new KoloStanu(IkRam); bStan = WPrawo(Btn("", () => stanCzyn?.Invoke())); bStan.Margin = new Thickness(0);
            var pd = new DockPanel(); pd.Children.Add(bStan); pd.Children.Add(kolo); pd.Children.Add(st); pasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            // nic nie rusza bez wyboru
            Border Kaf(string ik, Brush k, string t, string o, UIElement dol) { var x = Siatka(50, 30, -1, 34); var c = Kolo(ik, k, 44); c.HorizontalAlignment = HorizontalAlignment.Left; Dodaj(x, c, 0); var tt = T(t, 17, Fg, FontWeights.SemiBold); tt.VerticalAlignment = VerticalAlignment.Bottom; Dodaj(x, tt, 1); var op = T(o, 14.5, Dim); op.Margin = new Thickness(0, 8, 0, 0); Dodaj(x, op, 2); if (dol != null) Dodaj(x, dol, 3); return Karta(x); }
            pPrz = Ptaszek(T(Tr("Przenieś do RAM"), 15, Fg, FontWeights.SemiBold), false, on => Odswiez()); pTemp = Ptaszek(T(Tr("Przenieś do RAM"), 15, Fg, FontWeights.SemiBold), false, on => Odswiez());
            pusty = Kolumny(Kaf(IkRam, B(0x7C, 0x3A, 0xED), Tr("Dysk w pamięci"), Tr("Część pamięci RAM działa jak bardzo szybki dysk. Programy zapisują na nim swoje śmieci, a SSD mniej się zużywa.\n\nWielkość i literę dysku wybierzesz w Ustawieniach."), null), Kaf(IkGlob, B(0x0E, 0x9F, 0xB5), Tr("Przeglądarki"), Tr("Pamięć podręczna Chrome, Edge, Firefox i innych.\n\nZakładki, hasła i karty zostają na SSD. Strony po ponownym uruchomieniu komputera wczytają się za pierwszym razem trochę wolniej."), pPrz), Kaf(IkTemp, B(0xCA, 0x8A, 0x04), Tr("Pliki tymczasowe"), Tr("Śmieci programów i Windows (TEMP).\n\nZnikają same po wyłączeniu komputera. Bardzo duże instalatory mogą potrzebować więcej miejsca, niż ma dysk w RAM."), pTemp));
            // stan
            ileT = T("", 38, Fg, FontWeights.Bold); zT = T("", 15, Dim); zT.VerticalAlignment = VerticalAlignment.Bottom; zT.Margin = new Thickness(8, 0, 0, 7); var ile = new StackPanel { Orientation = Orientation.Horizontal }; ile.Children.Add(ileT); ile.Children.Add(zT);
            var pas = new StackPanel { Orientation = Orientation.Horizontal }; var kol = new[] { CPrz, CTemp, CInne }; for (int i = 0; i < 3; i++) pas.Children.Add(cz[i] = new Border { Background = kol[i], Width = 0 }); tor = new Border { Height = 14, CornerRadius = new CornerRadius(5), Background = Line, Margin = new Thickness(0, 6, 0, 6), Child = pas, ClipToBounds = true };
            var lewa = new StackPanel(); lewa.Children.Add(Tytul(Tr("Dysk w RAM"), IkRam, B(0x7C, 0x3A, 0xED))); lewa.Children.Add(ile); lewa.Children.Add(tor); var naz = new[] { Tr("Przeglądarki"), Tr("Pliki tymczasowe"), Tr("Inne pliki"), Tr("Wolne") };
            var legenda = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 5) }; lewa.Children.Add(legenda);
            for (int i = 0; i < 4; i++) { var d = new DockPanel { Height = 24, Margin = new Thickness(0, 0, i % 2 == 0 ? 16 : 0, 0) }; leg[i] = WPrawo(T("", 13, Dim)); leg[i].Margin = new Thickness(4, 0, 0, 0); d.Children.Add(leg[i]); d.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(4), Background = i < 3 ? kol[i] : Line, Margin = new Thickness(0, 0, 9, 0) }); var t = T(naz[i], 13); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); legenda.Children.Add(d); }
            // wielkość i litera: zmiana dopiero po „Zastosuj”
            UIElement Wiersz(string t, Button b) { var d = new DockPanel { Height = 38 }; b.Margin = new Thickness(0); d.Children.Add(WPrawo(b)); var x = T(t, 14.5); x.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(x); return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = d }; }
            var gbs = new[] { 2, 4, 6, 8, 10, 12, 16, 20, 24, 32, 48, 64 }.Where(x => x <= Math.Max(2, Ram.RamGB / 2)).ToArray(); var lits = "ZYXWVURQ".Select(c => c.ToString()).ToArray(); zGB = Lista(gbs.Select(x => x + " GB").ToArray(), 0, i => { nowyGB = gbs[i]; Zmiany(); }); zLit = Lista(lits.Select(x => x + ":").ToArray(), 0, i => { nowaLit = lits[i]; Zmiany(); });
            lewa.Children.Add(Wiersz(Tr("Wielkość"), zGB)); lewa.Children.Add(Wiersz(Tr("Litera"), zLit)); zOpis = T("", 13, Dim); zOpis.VerticalAlignment = VerticalAlignment.Center; bZast = WPrawo(Btn(Tr("Zastosuj"), Zastosuj, false, true)); bAim = WPrawo(Btn(Tr("Otwórz AIM Toolkit"), () => { var f = Ram.Aim(); if (f != null) Okna.Otworz(System.IO.Path.Combine(f, "RamDiskUI.exe")); })); var dz = new DockPanel { MinHeight = 52 }; dz.Children.Add(bZast); dz.Children.Add(bAim); dz.Children.Add(zOpis); lewa.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 6, 0, 0), Child = dz });
            // co trzymać w RAM: jeden ptaszek na jedną rzecz
            wiersze = new StackPanel(); var op2 = Dwa(Tr("Pliki tymczasowe programów"), " ", 14.5); tempD = (TextBlock)op2.Children[1]; cTemp = Ptaszek(op2, false, on => ram.UstawTemp(on)); var op3 = Dwa(Tr("Czyść sam, gdy kończy się miejsce"), Tr("tylko pamięć podręczną zamkniętych przeglądarek"), 14.5); cCzysc = Ptaszek(op3, true, on => ram.UstawCzyszczenie(on));
            Border Kreska(UIElement e) => new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = e }; var prawa = Siatka(38, 50, -1, 50); Dodaj(prawa, Tytul(Tr("Co trzymać w RAM"), IkGlob, B(0x0E, 0x9F, 0xB5)), 0); Dodaj(prawa, Kreska(cTemp), 1); Dodaj(prawa, Przewijane(wiersze), 2); Dodaj(prawa, Kreska(cCzysc), 3);
            dziala = new Grid { Margin = new Thickness(18, 0, 18, 0) }; dziala.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) }); dziala.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); dziala.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(dziala, Karta(lewa), 0); Dodaj(dziala, Karta(prawa), 0, 2);
            var g = Siatka(71, -1); Dodaj(g, pasek, 0); Dodaj(g, pusty, 1); Dodaj(g, dziala, 1); return g;
        }
        UIElement StopkaDysk()
        {
            var a = Stopka(); bWlacz = Btn(Tr("Włącz RAM-dysk"), Wlacz, true, true); bWlacz.VerticalAlignment = VerticalAlignment.Center; a.Children.Add(bWlacz); var t = T(Tr("W każdej chwili wyłączysz i wszystko wróci na SSD."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; a.Children.Add(t); sPusta = a;
            var d = Stopka(); var z = Btn(Tr("Zwolnij miejsce w RAM"), ram.Zwolnij, true, true); z.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(z); var o = WPrawo(Btn(Tr("Otwórz dysk"), () => Okna.Folder(ram.Litera + "\\"))); o.Margin = new Thickness(0); d.Children.Add(o); var t2 = T(Tr("Czyści pamięć podręczną zamkniętych przeglądarek."), 13, Dim); t2.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t2); sDziala = d;
            var g = new Grid(); g.Children.Add(a); g.Children.Add(d); return g;
        }
        void Wlacz()
        {
            if (ram.Litera == null) { zUst.Pokaz(); Komunikat(Tr("Najpierw dysk"), Tr("Na tym komputerze nie ma jeszcze dysku w pamięci RAM. Utwórz go tutaj, w Ustawieniach, i włącz RAM-dysk jeszcze raz.")); return; }
            if (pPrz.IsChecked != true && pTemp.IsChecked != true) { Komunikat(Tr("Wybierz, co przenieść"), Tr("Zaznacz przeglądarki, pliki tymczasowe albo jedno i drugie.")); return; }
            ram.Wlacz(pPrz.IsChecked == true, pTemp.IsChecked == true);
        }
        // stan słowami; kolor: 0 szary/turkus, 1 zielony, 2 pomarańczowy
        (string t, string d, int k, string b, Action a) Stan()
        {
            if (!ram.Gotowy) return (Tr("Sprawdzam…"), " ", 0, null, null);
            if (ram.StaryDziala) return (Tr("RAM-dysk prowadzi teraz stary Gaming Machine"), Tr("Wyłącz w nim moduł RAM-dysk, a ten program przejmie go sam."), 2, null, null);
            if (ram.Litera == null) return (ram.Wlaczony ? Tr("Nie ma dysku w RAM") : Tr("RAM-dysk jest wyłączony"), Tr("Na tym komputerze nie ma jeszcze dysku w pamięci RAM."), 2, Tr("Utwórz dysk…"), () => zUst.Pokaz());
            if (!ram.Wlaczony) { var c = ram.Przegladarki.Where(x => x.Podlaczona).Select(x => x.Nazwa).ToList(); return c.Count > 0 ? (Tr("Wyłączam – zamknij: ") + string.Join(", ", c), Tr("Ich pamięć podręczna wróci na SSD zaraz po zamknięciu."), 2, null, null) : (Tr("RAM-dysk jest wyłączony"), Tr("Niczego nie przeniosłem. Wybierz, co ma trafić do RAM."), 2, (string)null, (Action)null); }
            var cz2 = ram.Przegladarki.Where(x => ram.Wybrana(x) && x.Jest && x.Dziala && !x.Podlaczona && !x.Pomijana).Select(x => x.Nazwa).ToList(); Action wyl = () => ram.Wylacz();
            if (ram.MaloMiejsca) return (Tr("W RAM kończy się miejsce"), Tr("Zamknij przeglądarkę albo zwolnij miejsce. Większy dysk ustawisz w Ustawieniach."), 2, Tr("Wyłącz"), wyl);
            if (cz2.Count > 0) return (Tr("Zamknij na chwilę: ") + string.Join(", ", cz2), Tr("Przejście do RAM zrobi się samo zaraz po zamknięciu. Niczego nie zamykam za Ciebie."), 2, Tr("Wyłącz"), wyl);
            var nie = ram.Przegladarki.Where(x => ram.Wybrana(x) && x.Jest && !x.Podlaczona && x.Zajete > 0).Select(x => x.Nazwa).ToList(); if (nie.Count > 0) return (Tr("Nie udało się przenieść: ") + string.Join(", ", nie), Tr("Ponawiam co minutę. Zostają na SSD i działają normalnie."), 2, Tr("Wyłącz"), wyl);
            return (Tr("RAM-dysk działa: ") + ram.Litera, Tr("Zajęte ") + Mb(ram.Razem - ram.Wolne) + Tr(" z ") + Mb(ram.Razem), 1, Tr("Wyłącz"), wyl);
        }
        public void Odswiez()
        {
            if (watek == null) return; if (!watek.CheckAccess()) { watek.BeginInvoke(new Action(Odswiez)); return; } if (win == null || !win.IsVisible || zUst == null) return;
            var s = Stan(); stanT.Text = s.t; Napis(stanD, s.d); bStan.Visibility = s.b == null ? Visibility.Collapsed : Visibility.Visible; if (s.b != null) ((TextBlock)bStan.Content).Text = s.b; stanCzyn = s.a;
            pasek.Background = s.k == 1 ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : s.k == 2 ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); pasek.BorderBrush = s.k == 1 ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : s.k == 2 ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4); bool praca = !ram.Gotowy || ram.Zajety || trwaDysk; zDysk.Pracuje = praca; if (praca) kolo.Pracuje(); else kolo.Ustaw(IkRam, s.k == 1 ? B(0x15, 0xA0, 0x6B) : s.k == 2 ? B(0xB4, 0x7A, 0x12) : B(0x0E, 0x9F, 0xB5));
            bool wl = ram.Wlaczony; pusty.Visibility = sPusta.Visibility = wl ? Visibility.Collapsed : Visibility.Visible; dziala.Visibility = sDziala.Visibility = wl ? Visibility.Visible : Visibility.Collapsed; bWlacz.IsEnabled = !ram.StaryDziala && ram.Gotowy && !ram.Zajety;
            if (wl)
            {
                long r = Math.Max(1, ram.Razem), z = ram.Razem - ram.Wolne, p = ram.Przegladarki.Sum(x => x.WRam), t = ram.WTemp, i = Math.Max(0, z - p - t); if (ram.Litera == null) { z = p = t = i = 0; } var w = new[] { p, t, i, ram.Litera == null ? 0 : ram.Wolne };
                ileT.Text = Mb(z); zT.Text = Tr("z ") + (ram.Litera == null ? "–" : Mb(ram.Razem)); for (int k = 0; k < 4; k++) leg[k].Text = Mb(w[k]); for (int k = 0; k < 3; k++) cz[k].Width = tor.ActualWidth * Math.Min(1, w[k] / (double)r);
                Zaznacz(cCzysc, ram.SamCzysc); cCzysc.IsEnabled = ram.ZPrzegladarkami; Zmiany(); Zaznacz(cTemp, ram.ZTemp); Napis(tempD, ram.ZTemp && ram.Litera != null ? ram.Litera + @"\Temp" + Tr(" · po wyłączeniu wraca poprzednie miejsce") : Tr("teraz na SSD")); RysujPrzegladarki();
            }
            OdswiezShad(); OdswiezUst();
        }
        // ---------- wielkość i litera dysku ----------
        Button zGB, zLit, bZast, bAim; TextBlock zOpis; CheckBox cCzysc; int nowyGB; string nowaLit;
        void Zmiany()
        {
            if (ram.Litera == null) { zGB.IsEnabled = zLit.IsEnabled = bZast.IsEnabled = false; bAim.Visibility = Visibility.Collapsed; zOpis.Text = ""; return; }
            int gbT = (int)Math.Round(ram.Razem / 1073741824.0); string litT = ram.Litera.Substring(0, 1); if (nowyGB == gbT) nowyGB = 0; if (nowaLit == litT) nowaLit = null; ((TextBlock)zGB.Content).Text = (nowyGB > 0 ? nowyGB : gbT) + " GB ▾"; ((TextBlock)zLit.Content).Text = (nowaLit ?? litT) + ": ▾";
            bool moj = Ram.MojeZadanie(), aim = !moj && Ram.AimMoj(ram.Litera), da = (moj || aim) && !trwaDysk, zmiana = nowyGB > 0 || nowaLit != null; zGB.IsEnabled = zLit.IsEnabled = da; bZast.Visibility = da ? Visibility.Visible : Visibility.Collapsed; bZast.IsEnabled = zmiana; bAim.Visibility = !moj && !aim && Ram.Aim() != null ? Visibility.Visible : Visibility.Collapsed;
            zOpis.Text = trwaDysk ? Tr("Czekam na Windows…") : !da ? Tr("Ten dysk utworzył inny program, więc wielkość zmienisz w nim.") : zmiana ? Tr("Windows raz zapyta o zgodę, a dysk powstanie na nowo i pusty.") : aim ? Tr("Dysk uruchamia AIM Toolkit. Zmieniam w nim tylko wielkość i literę.") : Tr("Dysk powstaje przy każdym starcie Windows.");
        }
        void Zastosuj()
        {
            int g = nowyGB > 0 ? nowyGB : (int)Math.Round(ram.Razem / 1073741824.0); string stara = ram.Litera.Substring(0, 1), l = nowaLit ?? stara; if (l != stara && Directory.Exists(l + ":\\")) { Komunikat(Tr("Dysk w RAM"), Tr("Ta litera jest już zajęta: ") + l + ":"); return; }
            if (shadery.Proba) { Komunikat(Tr("Dysk w RAM"), Tr("Trwa próba shaderów. Zmień dysk po jej zakończeniu.")); return; } var sh = l == stara ? new List<string>() : shadery.Lista.Where(c => WRam(c.Cel)).Select(c => Tr(c.Nazwa)).ToList(); if (sh.Count > 0) { Komunikat(Tr("Dysk w RAM"), Tr("Na tym dysku są shadery, więc przed zmianą litery przenieś je albo przywróć: ") + string.Join(", ", sh)); return; }
            if (Pytaj(Tr("Zmienić dysk w RAM?"), g + " GB · " + l + ":\n\n" + Tr("Zniknie wszystko, co teraz na nim leży, także pliki tymczasowe otwartych programów. Zapisz pracę i zamknij programy, które z niego korzystają."), (Tr("Anuluj"), 0, false, false), (Tr("Zmień"), 1, true, false)) != 1) return;
            nowyGB = 0; nowaLit = null; Dysk(() => ram.DyskZmien(g, l), Tr("Dysk jest gotowy: ") + l + ": · " + g + " GB");
        }
        string znak;
        void RysujPrzegladarki()
        {
            var l = ram.Przegladarki.Where(x => x.Jest).ToList(); string S(Przegladarka b) => b.Pomijana ? Tr("cały profil w RAM ze starego programu") : !ram.Wybrana(b) ? (b.Podlaczona ? Tr("zamknij, żeby wróciła na SSD") : Tr("na SSD")) : !b.Podlaczona ? (b.Dziala ? Tr("czeka na zamknięcie") : b.Zajete > 0 ? Tr("na SSD") : Tr("przenoszę…")) : (b.Dziala ? Tr("działa · ") : Tr("zamknięta · ")) + Mb(b.WRam) + Tr(" w RAM");
            var n = string.Join("|", l.Select(b => b.Nazwa + S(b) + ram.Wybrana(b))); if (n == znak) return; znak = n; wiersze.Children.Clear();   // tylko przy zmianie
            if (l.Count == 0) wiersze.Children.Add(T(Tr("Nie znalazłem przeglądarek."), 14, Dim)); int k = 0;
            foreach (var x in l)
            {
                var b = x; var d = new DockPanel(); d.Children.Add(WPrawo(T(S(b), 13.5, b.Podlaczona && b.Dziala ? Ok : b.Pomijana || (b.Dziala && ram.Wybrana(b) != b.Podlaczona) ? Warn : Dim))); d.Children.Add(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = Kolory[k++ % Kolory.Length], VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = b.Nazwa.Substring(0, 1), FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); d.Children.Add(Dwa(b.Nazwa, Tr("hasła i zakładki zostają na SSD"), 15, new Thickness(12, 0, 10, 0)));
                var c = Ptaszek(d, ram.Wybrana(b), on => ram.UstawPrzegladarki(on, b.Nazwa)); c.Height = 48; c.IsEnabled = !b.Pomijana; c.HorizontalContentAlignment = HorizontalAlignment.Stretch; wiersze.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = c });
            }
        }

        // ---------- 2. shadery ----------
        TextBlock shT, shD, shF; Border shPasek; Button bFolder, bRestart, bPrzenies, bAnuluj; StackPanel shWiersze; readonly HashSet<string> shWybor = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string shZnak; int shTrwa;
        UIElement WidokShad()
        {
            shT = Linijka("", 16, Fg, FontWeights.SemiBold); shD = Linijka("", 12.5, Dim); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }; st.Children.Add(shT); st.Children.Add(shD); bRestart = WPrawo(Btn(Tr("Uruchom ponownie…"), Restart)); bRestart.Margin = new Thickness(0);
            var pd = new DockPanel(); pd.Children.Add(bRestart); pd.Children.Add(shKolo = new KoloStanu(IkShad)); pd.Children.Add(st); shPasek = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(15, 1, 15, 2), Margin = new Thickness(18, 0, 18, 11), Child = pd };
            TextBlock Op(string t) { var x = T(t, 14.5, Dim); x.Margin = new Thickness(0, 8, 0, 0); return x; }
            var l = new StackPanel(); l.Children.Add(Tytul(Tr("Nowe miejsce"), IkShad, B(0x7C, 0x3A, 0xED))); shF = T("", 15, Fg, FontWeights.SemiBold); shF.Margin = new Thickness(0, 6, 0, 0); l.Children.Add(shF); bFolder = Btn(Tr("Wybierz folder…"), WybierzFolder); bFolder.Margin = new Thickness(0, 12, 0, 4); l.Children.Add(bFolder);
            l.Children.Add(Op(Tr("Shadery to gotowe efekty, które gra zapisuje, żeby się nie zacinać. Potrafią zająć wiele GB na dysku systemowym."))); l.Children.Add(Op(Tr("Podczas pracy komputera trzyma je sterownik karty, dlatego przeniosą się przy ponownym uruchomieniu."))); bProba = Btn("", ProbaShaderow); bProba.Margin = new Thickness(0, 14, 0, 0); bProba.ToolTip = Tr("Gra zbuduje shadery od zera w RAM albo na dysku, a program zmierzy, ile to trwa."); l.Children.Add(bProba);
            shWiersze = new StackPanel(); var p = Siatka(42, -1); Dodaj(p, Tytul(Tr("Shadery na tym komputerze"), IkShad, B(0x0E, 0x9F, 0xB5)), 0); Dodaj(p, Przewijane(shWiersze), 1);
            var d = new Grid { Margin = new Thickness(18, 0, 18, 0) }; d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) }); d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); d.ColumnDefinitions.Add(new ColumnDefinition()); Dodaj(d, Karta(l), 0); Dodaj(d, Karta(p), 0, 2); var g = Siatka(71, -1); Dodaj(g, shPasek, 0); Dodaj(g, d, 1); return g;
        }
        UIElement StopkaShad()
        {
            var d = Stopka(); bPrzenies = Btn(Tr("Przenieś przy ponownym uruchomieniu"), Zaplanuj, true, true); bPrzenies.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(bPrzenies); bAnuluj = WPrawo(Btn(Tr("Anuluj przenoszenie"), () => Shad(shadery.Anuluj))); bAnuluj.Margin = new Thickness(0); d.Children.Add(bAnuluj);
            var t = T(Tr("Gry działają jak dotąd. W każdej chwili przywrócisz shadery na dawne miejsce."), 13, Dim); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return d;
        }
        // 🧪 próba: ta sama gra raz w RAM, raz na dysku; wynik w oknie i w dzienniku
        Button bProba;
        async void ProbaShaderow()
        {
            if (shadery.Proba) { shadery.ProbaStop(); return; } var powod = shadery.ProbaPowod(); if (powod != null) { Komunikat(Tr("Próba: budowanie shaderów"), powod); return; }
            try
            {
                bool wRam = true; var sp = new StackPanel(); var o = T(Tr("Wskaż grę. Program włączy ją z pustą pamięcią shaderów i zmierzy budowanie. Poczekaj, aż gra skończy je przygotowywać, wejdź do menu i wyjdź. Potem wszystko wraca na miejsce, a nowe shadery zostają."), 14, Dim); o.Margin = new Thickness(4, 0, 0, 8); sp.Children.Add(o);
                var a = Kropka("proba-shaderow", Tr("W pamięci RAM"), ram.Litera == null ? Tr("Nie ma dysku w RAM") : Tr("dysk ") + ram.Litera, () => wRam = true); a.MinHeight = 46; a.IsEnabled = ram.Litera != null; sp.Children.Add(a); var b = Kropka("proba-shaderow", Tr("Na dysku, dla porównania"), Tr("tak samo od zera, w pustym folderze"), () => wRam = false); b.MinHeight = 46; sp.Children.Add(b); (ram.Litera != null ? a : b).IsChecked = true;
                if (Okienko(win, Nazwa, Tr("Próba: budowanie shaderów"), Przewijane(sp), 680, 370, (Tr("Anuluj"), 0, false, false), (Tr("Wskaż grę…"), 1, true, false)) != 1) return;
                var d = new Microsoft.Win32.OpenFileDialog { Title = Tr("Wskaż plik .exe gry"), Filter = Tr("Programy") + "|*.exe" }; if (d.ShowDialog(win) != true) return; var exe = d.FileName; var lit = ram.Litera; string wynik = null;
                var blad = await Task.Run(() => shadery.ProbaStart(exe, wRam, lit, out wynik)); shZnak = null; SprawdzShadery(true);
                if (blad != null) { Komunikat(Tr("Próba: budowanie shaderów"), blad); return; }
                foreach (var w in wynik.Split('\n')) Dziennik(w, Waga.Info); if (!Shadery.Zmierzone(wynik)) { Komunikat(Tr("Próba: budowanie shaderów"), wynik); return; }
                var drugi = Shadery.ZapiszWynik(wynik, wRam); Komunikat(Tr("Próba: budowanie shaderów"), wynik + "\n\n" + (drugi != null ? Tr("Poprzednio:") + "\n" + drugi : wRam ? Tr("Teraz zrób to samo na dysku, żeby porównać.") : Tr("Teraz zrób to samo w RAM, żeby porównać.")));
            }
            catch (Exception ex) { Dziennik(Tr("Błąd: ") + ex.Message, Waga.Blad); }
        }
        void SprawdzShadery(bool rozmiary) => Task.Run(() => { if (Interlocked.Exchange(ref shTrwa, 1) == 1) return; try { shadery.Sprawdz(rozmiary); } catch (Exception ex) { shadery.Praca = null; Dziennik(Tr("Błąd: ") + ex.Message, Waga.Blad); } finally { shTrwa = 0; } });
        // czynność w tle; komunikat tylko, gdy się nie udała
        void Shad(Func<string> f) => Task.Run(() => { string b; try { b = f(); } catch (Exception ex) { b = ex.Message; } try { shadery.Sprawdz(true); } catch (Exception ex) { b = b ?? ex.Message; } watek.BeginInvoke(new Action(() => { shZnak = null; Odswiez(); if (b != null) Komunikat(Tr("Shadery"), b); })); });
        void WybierzFolder()
        {
            using (var o = new System.Windows.Forms.FolderBrowserDialog { Description = Tr("Gdzie trzymać shadery?"), SelectedPath = shadery.Folder ?? "" }) { if (o.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; string b; bool usb = false; try { usb = o.SelectedPath.Length > 1 && o.SelectedPath[1] == ':' && DyskModel.Usb(o.SelectedPath); } catch (Exception) { }
                if (usb && Pytaj(Tr("To dysk na USB"), Tr("Podłączaj go zawsze przed włączeniem gry i do tego samego gniazda, żeby miał tę samą literę. Bez niego gry działają, ale nie zapisują shaderów i mogą się przycinać. Na wolnym pendrivie wczytają je wolniej."), (Tr("Wybierz inny"), 0, false, false), (Tr("Użyj tego dysku"), 1, true, false)) != 1) return;
                try { b = shadery.UstawFolder(o.SelectedPath, ram.Litera); if (b == null) foreach (var c in shadery.Lista) if (c.Przeniesiony && c.Osiagalny && !shadery.NaMiejscu(c)) shWybor.Add(c.Sciezka); } catch (Exception ex) { b = ex.Message; } Odswiez(); if (b != null) Komunikat(Tr("Shadery"), b); }
        }
        void Zaplanuj()
        {
            var co = shadery.Lista.Where(c => !shadery.NaMiejscu(c) && c.Osiagalny && shWybor.Contains(c.Sciezka)).ToList(); if (co.Count == 0) { Komunikat(Tr("Shadery"), Tr("Zaznacz na liście, co przenieść.")); return; } if (shadery.Folder == null) { Komunikat(Tr("Shadery"), Tr("Najpierw wybierz folder, w którym chcesz trzymać shadery.")); return; }
            var l = ram.Litera; Shad(() => shadery.Zaplanuj(co, l));
        }
        void Restart() { if (Pytaj(Tr("Uruchomić komputer ponownie?"), Tr("Zapisz najpierw swoją pracę w innych programach. Zwykłe „Zamknij” nie wystarczy, potrzebne jest „Uruchom ponownie”."), (Tr("Nie teraz"), 0, false, false), (Tr("Uruchom ponownie"), 1, true, false)) == 1) Okna.Cicho("shutdown.exe", "/r /t 0", 3000); }
        bool WRam(string cel) => cel != null && ram.Litera != null && cel.StartsWith(ram.Litera, StringComparison.OrdinalIgnoreCase);
        void OdswiezShad()
        {
            var l = shadery.Lista; int plan = l.Count(c => c.Zaplanowany), ok = l.Count(c => c.Przeniesiony), brak = l.Count(c => c.BrakCelu), inne = l.Count(c => c.Przeniesiony && !shadery.NaMiejscu(c) && shadery.Nasze(c)); var pr = shadery.Praca; int k;
            if (pr != null) { shT.Text = pr; Napis(shD, Tr("Możesz normalnie pracować.")); k = 0; }
            else if (!shadery.Gotowe) { shT.Text = Tr("Sprawdzam…"); Napis(shD, " "); k = 0; }
            else if (plan > 0) { shT.Text = Tr("Uruchom komputer ponownie, żeby przenieść shadery"); Napis(shD, Tr("Windows zamieni foldery, zanim zajmie je sterownik karty. Potem otwórz ten program, a przeniesie zawartość. Wybrane: ") + plan); k = 2; }
            else if (brak > 0) { shT.Text = Tr("Nie ma dysku, na którym są shadery"); Napis(shD, Tr("Podłącz go albo kliknij „Przywróć” na liście. Gry działają, ale nie zapisują shaderów.")); k = 2; }
            else if (inne > 0) { shT.Text = Tr("Wybrane nowe miejsce na shadery"); Napis(shD, Tr("Zaznacz, co tam przenieść, i potwierdź. Do tego czasu zostają na dotychczasowym miejscu.")); k = 0; }
            else if (ok > 0)
            {   // tylko te naprawdę w wybranym folderze; reszta z nazwy (np. Steam przeniesiony kiedyś do RAM)
                var tu = l.Where(shadery.NaMiejscu).ToList(); var gdzie = l.Where(c => !tu.Contains(c)).Select(c => Tr(c.Nazwa)).ToList(); shT.Text = tu.Count > 0 ? Tr("Shadery są na wybranym miejscu") : Tr("Shadery są w innym miejscu"); Napis(shD, Tr("Na wybranym miejscu: ") + tu.Count + Tr(" z ") + l.Length + " · " + Mb(tu.Sum(c => c.Rozmiar)) + (gdzie.Count > 0 ? " · " + Tr("gdzie indziej: ") + string.Join(", ", gdzie) : "")); k = gdzie.Count == 0 ? 1 : 0;
            }
            else { shT.Text = l.Length == 0 ? Tr("Nie znalazłem shaderów na tym komputerze") : Tr("Shadery są na zwykłym miejscu"); Napis(shD, l.Length == 0 ? " " : Tr("Wybierz folder, zaznacz, co przenieść, i potwierdź.")); k = 0; }
            bool praca = pr != null || !shadery.Gotowe; zShad.Pracuje = praca; if (praca) shKolo.Pracuje(); else shKolo.Ustaw(k == 1 ? IkOk : IkShad, k == 1 ? B(0x15, 0xA0, 0x6B) : k == 2 ? B(0xB4, 0x7A, 0x12) : Turkus);
            shPasek.Background = k == 1 ? VelivoTlo.K(0xB0, 0x0F, 0x3D, 0x33) : k == 2 ? VelivoTlo.K(0xB0, 0x4A, 0x36, 0x12) : VelivoTlo.K(0xB0, 0x0D, 0x3A, 0x55); shPasek.BorderBrush = k == 1 ? VelivoTlo.K(0x80, 0x3E, 0xCF, 0x8E) : k == 2 ? VelivoTlo.K(0x90, 0xFF, 0xC0, 0x4D) : VelivoTlo.K(0x90, 0x2D, 0xD4, 0xE4);
            ((TextBlock)bProba.Content).Text = shadery.Proba ? Tr("Przerwij próbę") : Tr("Próba: budowanie w RAM…");
            bRestart.Visibility = bAnuluj.Visibility = plan > 0 && pr == null ? Visibility.Visible : Visibility.Collapsed; bPrzenies.IsEnabled = pr == null && plan == 0 && l.Any(c => !shadery.NaMiejscu(c) && c.Osiagalny); bFolder.IsEnabled = pr == null && plan == 0; Napis(shF, shadery.Folder ?? Tr("Jeszcze nie wybrane")); ((TextBlock)bFolder.Content).Text = shadery.Folder == null ? Tr("Wybierz folder…") : Tr("Zmień miejsce…");
            var n = pr + shadery.Folder + ram.Litera + string.Join("|", l.Select(c => c.Sciezka + c.Rozmiar + c.Przeniesiony + c.Zaplanowany + c.BrakCelu)); if (n == shZnak) return; shZnak = n; shWiersze.Children.Clear();
            foreach (var c in l)
            {
                var d = new DockPanel { Height = 50 }; UIElement prawo;
                if (c.Przeniesiony && !c.Zaplanowany) { var b = WPrawo(Btn(Tr("Przywróć"), () => Shad(() => shadery.Przywroc(c)))); b.Margin = new Thickness(0); b.IsEnabled = pr == null; prawo = b; } else prawo = WPrawo(T(Mb(c.Rozmiar), 13.5, Dim)); d.Children.Add(prawo);
                var op = Dwa(Tr(c.Nazwa), c.BrakCelu ? Tr("nie ma dysku docelowego") : c.Zaplanowany ? Tr("czeka na ponowne uruchomienie") : c.Przeniesiony ? Mb(c.Rozmiar) + " · " + (c.Cel ?? "") + (WRam(c.Cel) ? Tr(" · w RAM, znika po wyłączeniu") : "") : c.Sciezka, 14.5); op.ToolTip = c.Sciezka;
                if (!c.Zaplanowany && (shadery.NaMiejscu(c) || !c.Osiagalny)) d.Children.Add(op); else { var p = Ptaszek(op, shWybor.Contains(c.Sciezka) || c.Zaplanowany, on => { if (on) shWybor.Add(c.Sciezka); else shWybor.Remove(c.Sciezka); }); p.IsEnabled = pr == null && plan == 0; d.Children.Add(p); }
                shWiersze.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = d });
            }
        }

        // ---------- 3. ustawienia ----------
        TextBlock dyskT; Button bUtworz, bUsun, bPobierz, lGB, lLit; StackPanel wybor; int gb = 8; string lit = "Z"; 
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
            var d = Stopka(); d.LastChildFill = false;
            d.Children.Add(WPrawo(T(Tr("Bez startu z Windows przeglądarki wracają na SSD przy wyłączaniu komputera"), 13, Dim))); d.Children.Add(rama.StartWindows()); return d;
        }
        bool trwaDysk;
        void OdswiezUst()
        {
            bool jest = ram.Litera != null, moj = Ram.MojeZadanie(), im = Ram.MaSterownik; Napis(dyskT, trwaDysk ? Tr("Czekam na Windows…") : jest ? Tr("Dysk w RAM: ") + ram.Litera + " · " + Mb(ram.Razem) + "\n" + Tr("Wielkość i literę zmienisz w zakładce RAM-dysk.") : im ? Tr("Dysk powstanie przy każdym starcie Windows. Windows raz zapyta o zgodę administratora.") : Tr("Dysk w RAM utworzysz bezpłatnym programem AIM Toolkit (nowa wersja ImDisk). Zaznacz w nim „Utwórz folder TEMP”, a ten program znajdzie dysk sam."));
            wybor.Visibility = bUtworz.Visibility = !jest && im && !trwaDysk ? Visibility.Visible : Visibility.Collapsed; bUsun.Visibility = jest && moj && !trwaDysk ? Visibility.Visible : Visibility.Collapsed; bPobierz.Visibility = !jest && !im ? Visibility.Visible : Visibility.Collapsed;
            rama.OdswiezStart();
        }
        void Dysk(Func<string> f, string dobrze) { trwaDysk = true; Odswiez(); Task.Run(f).ContinueWith(t => watek.BeginInvoke(new Action(() => { trwaDysk = false; Odswiez(); Komunikat(Tr("Dysk w RAM"), t.IsFaulted ? t.Exception.GetBaseException().Message : t.Result ?? dobrze); }))); }
        void Utworz() { int g = gb; string l = lit; Dysk(() => ram.DyskUtworz(g, l), Tr("Dysk jest gotowy. Teraz wybierz, co przenieść do RAM.")); }
        void Usun() { if (shadery.Proba) { Komunikat(Tr("Dysk w RAM"), Tr("Trwa próba shaderów. Zmień dysk po jej zakończeniu.")); return; } if (Pytaj(Tr("Usunąć dysk w RAM?"), Tr("Zniknie wszystko, co na nim leży. Windows zapyta o zgodę administratora."), (Tr("Anuluj"), 0, false, false), (Tr("Usuń dysk"), 1, false, true)) == 1) Dysk(ram.DyskUsun, Tr("Dysk usunięty.")); }

        public void Dziennik(string t, Waga w) => rama?.Dziennik(t, w == Waga.Blad ? Hot : w == Waga.Uwaga ? Warn : w == Waga.Dobrze ? Ok : w == Waga.Cicho ? Dim : Fg);
    }
}
