using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎛 te same przyciski co w ramce okna, także w Kosmosie, po lewej u góry (właściciel 2026-12-27: „te przyciski też powinny być na głównym pulpicie orbita”): głośność całego Windows, aparat (zdjęcie albo nagranie ekranu) i skrzynka z narzędziami.
    // Pinezka nie ma tu czego przypinać. Na wąskim ekranie zostają te, które się zmieszczą, najpierw skrzynka i głośność
    sealed partial class Okno
    {
        // na połowie ekranu dokładnie ta sama wielkość, wysokość i odstępy co w rzędzie nad programem z drugiego pulpitu (właściciel 2026-12-29: „wszystko musi być jednolite”)
        double GornyD => polowa < 0 ? 36 : Oprawa.PrzyciskPolowy; double GornyW => GornyD + 8;
        void GoraPolowy()
        {
            bool cale = polowa < 0; double d = Oprawa.PrzyciskPolowy; gora1.Margin = cale ? new Thickness(20, 14, 20, 0) : new Thickness(polowa == 0 ? 32 : 28, Oprawa.RzadPolowy - Oprawa.WysNaglowka, polowa == 0 ? 28 : 32, 0); tytulW.Margin = new Thickness(0, gora1.Margin.Top, 0, 0);
            foreach (var b in gorne) { b.Height = cale ? 44 : d; b.Margin = new Thickness(cale ? 10 : 8, 0, 0, 0); b.Padding = cale ? new Thickness(18, 4, 18, 5) : new Thickness(13, 0, 13, 1); Napis(b).FontSize = cale ? 15 : 14; } PrzyciskiKosmosu();
        }
        readonly StackPanel kosmosP = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; Kolo kosGlos, kosFoto, kosNarz; Popup kosOkienko; Kolo kosPrzy; DispatcherTimer kosZ; Pokretlo kosPokretlo;

        void PrzyciskiKosmosu()
        {
            ZamknijKosmos(); kosmosP.Children.Clear();
            Kolo K(string opis, string dymek, string znak, uint barwa, Action a) { var k = new Kolo(GornyD, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, GornyW - GornyD, 0) }; k.Sama(PanelWindows.Obraz(znak, barwa), opis, GornyD * 0.6); k.ToolTip = Listwa.Dymek(opis + (dymek == "" ? "" : "\n" + dymek)); k.Click += (s, e) => a(); kosmosP.Children.Add(k); return k; }
            kosGlos = K(Tr("Głośność komputera"), Oprawa.OpisGlosu(false), Oprawa.ZnakGlosu, 0xFF5FE3C0, CiszaKosmosu);
            void Jaka(Action<int, bool> a) => Sterowanie.JakaGlosnosc((v, c) => Dispatcher.BeginInvoke(new Action(() => a(v, c)))); var kg = kosGlos; Jaka((v, c) => StanGlosu(c)); kosGlos.MouseEnter += (s, e) => Jaka((v, c) => StanGlosu(c)); Oprawa.PoNajechaniu(kosGlos, () => kosPrzy != kg, () => Jaka((v, c) => { if (kg.IsMouseOver && kosPrzy != kg && v >= 0) PokazGlosnosc(v, c); }));
            kosGlos.MouseWheel += (s, e) => { e.Handled = true; int o1 = e.Delta > 0 ? 5 : -5; if (kosPokretlo != null) { kosPokretlo.Ustaw(kosPokretlo.Wartosc + o1, true); return; } Sterowanie.GlosnoscO(o1, v => Dispatcher.BeginInvoke(new Action(() => { StanGlosu(false); PokazGlosnosc(v, false); }))); };
            kosFoto = Nagrywa ? K(Tr("Zakończ nagrywanie"), "", ZnakStop, 0xFFFF6B6B, PrzelaczNagrywanie) : K(Tr("Zdjęcie albo nagranie"), "", Oprawa.ZnakFoto, 0xFF5FE3C0, OtworzAparat); if (Nagrywa) { kosFoto.BorderBrush = Kolo.B(0xFFFF6B6B); kosFoto.Tag = 2.5; }
            kosNarz = K(Tr("Narzędzia pokładowe i ulubione"), "", Oprawa.Skrzynka, 0xFFFFD36B, OtworzSkrzynke); UlozPrzyciskiKosmosu(); if (widokP.Children.Count > 0) { PrzyciskiWidoku(); goraBylo = null; }
        }
        // ile się mieści między lewym brzegiem a błyskawicą lub prawymi przyciskami; zwraca zajętą szerokość
        double UlozPrzyciskiKosmosu(double wolne = double.PositiveInfinity)
        {
            if (kosNarz == null) return 0; int ile = (int)Math.Max(0, Math.Min(3, wolne / GornyW)), nr = 0; foreach (var k in new[] { kosNarz, kosGlos, kosFoto }) k.Visibility = nr++ < ile ? Visibility.Visible : Visibility.Collapsed; kosmosP.Margin = new Thickness(0, 0, ile > 0 ? 10 : 0, 0); return ile * GornyW + (ile > 0 ? 10 : 0);
        }

        // ---------- okienko pod przyciskiem ----------
        void ZamknijKosmos() { kosZ?.Stop(); kosPrzy = null; kosPokretlo = null; if (kosOkienko == null) return; kosOkienko.IsOpen = false; kosOkienko.Child = null; kosOkienko = null; }
        void OkienkoKosmosu(Kolo k, FrameworkElement t, double wBok, Func<bool> trzyma)
        {
            kosPrzy = k; (kosOkienko, kosZ) = Oprawa.NoweOkienko(t, k, trzyma, z => { if (z == kosZ) ZamknijKosmos(); }); kosOkienko.PlacementTarget = k; kosOkienko.Placement = PlacementMode.Bottom; kosOkienko.HorizontalOffset = wBok; kosOkienko.VerticalOffset = 4; kosOkienko.IsOpen = true;
        }
        void StanGlosu(bool c) { Oprawa.Znak(kosGlos, c); kosGlos.ToolTip = Listwa.Dymek(Tr("Głośność komputera") + "\n" + Oprawa.OpisGlosu(c)); if (kosPokretlo != null) kosPokretlo.Cicho = c; }
        void CiszaKosmosu() => Sterowanie.PrzelaczCisze(c => Dispatcher.BeginInvoke(new Action(() => { if (!(c is bool b)) { PokazGlosnosc(-1, false); return; } StanGlosu(b); if (kosPokretlo == null) Sterowanie.JakaGlosnosc((v, c1) => Dispatcher.BeginInvoke(new Action(() => PokazGlosnosc(v, c1)))); })));
        void PokazGlosnosc(int v, bool cisza)
        {
            if (v < 0) { Powiedz(Tr("Nie widzę głośników. Sprawdź, czy są podłączone i włączone")); return; } dolny.Glosnosc(v); if (!kosGlos.IsVisible) return; if (kosPokretlo != null) { kosPokretlo.Cicho = cisza; kosPokretlo.Ustaw(v, false); return; } ZamknijKosmos(); var g = new Pokretlo(170, 100, 5, v, Kolo.Mieta, PanelWindows.Obraz(Oprawa.ZnakGlosu, 0xFF5FE3C0), Tr("Głośność"), x => x + " %", true, null);
            g.Zmiana += (x, koniec) => { Sterowanie.Glosnosc(x); dolny.Glosnosc(x); if (x > 0) Oprawa.Znak(kosGlos, false); if (koniec) Dzwiek.Graj("wiecej", x / 21); }; OkienkoKosmosu(kosGlos, g, GornyD / 2 - g.Width / 2, () => g.Kreci); kosPokretlo = g; g.Cicho = cisza; g.Glosniczek(CiszaKosmosu); if (kosGlos.ToolTip is ToolTip d) d.IsOpen = false;
        }
        void OtworzAparat()
        {
            if (kosPrzy == kosFoto) { ZamknijKosmos(); return; } ZamknijKosmos(); Dzwiek.Graj("menu"); if (kosFoto.ToolTip is ToolTip d) d.IsOpen = false; var pl = WyborAparatu(ZamknijKosmos); double lewy = kosFoto.TranslatePoint(new Point(), this).X;
            OkienkoKosmosu(kosFoto, pl, Math.Max(0, Math.Min(ActualWidth - pl.Width, lewy + GornyD / 2 - pl.Width / 2)) - lewy, () => false);
        }
        const string Rogi4 = "M4,9 V4 H9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15";
        void OtworzSkrzynke()
        {
            if (kosPrzy == kosNarz) { ZamknijKosmos(); return; } ZamknijKosmos(); Dzwiek.Graj("menu"); double miejsce = ActualWidth - 24, lewy = kosNarz.TranslatePoint(new Point(), this).X, x = Math.Max(0, Math.Min(ActualWidth - SzerokoscOkienka(miejsce), lewy - 24)); var pl = new Canvas(); bool uklada1 = false;
            RysujNarzedzia(pl, miejsce, new Point(lewy + GornyD / 2 - x, 0), ZamknijKosmos, t => uklada1 = t); OkienkoKosmosu(kosNarz, pl, x - lewy, () => uklada1);
        }

        // ---------- nagrywanie ----------
        // drugie kliknięcie kończy: tutaj albo w Sterach, gdzie przez cały czas widać, ile już trwa - także nad programem
        internal const string ZnakStop = "M7,7 H17 V17 H7 Z", ZnakFilm = "M3,7.5 A1.5,1.5 0 0 1 4.5,6 H14 A1.5,1.5 0 0 1 15.5,7.5 V16.5 A1.5,1.5 0 0 1 14,18 H4.5 A1.5,1.5 0 0 1 3,16.5 Z M15.5,10.5 L21,7.5 V16.5 L15.5,13.5"; Nagranie nagranie; DispatcherTimer nagranieZ; internal bool Nagrywa => nagranie != null || odlicz != null; Odliczanie odlicz; RamkaNagrania ramkaN; WyborFragmentu wyborF;   // odliczanie to już nagrywanie: przyciski są stopem
        internal string CzasNagrania => odlicz != null ? odlicz.Zostalo == 0 ? "GO!!" : odlicz.Zostalo + "…" : nagranie == null ? "" : nagranie.Czas.TotalHours >= 1 ? nagranie.Czas.ToString(@"h\:mm\:ss") : nagranie.Czas.ToString(@"m\:ss");
        internal void PrzelaczNagrywanie()
        {
            if (nagranie != null) { if (nagranie.Trwa) { Dzwiek.Graj("odlozenie"); Powiedz(Tr("Kończę nagranie…")); nagranie.Zatrzymaj(); } return; }
            if (odlicz != null) odlicz.Przerwij(); else Odlicz(Przestrzen.EkranMyszy(), false);
        }
        void NagrajFragment() => Wskaz(true, (r, _) => Odlicz(r, true));
        void Odlicz(Przestrzen.Prostokat o, bool fragment)
        {
            if (Nagrywa || o.W < 64 || o.H < 64) return; string plik; try { var f = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); System.IO.Directory.CreateDirectory(f); foreach (var x in System.IO.Directory.GetFiles(f, "Orbit *.mp4")) if (new System.IO.FileInfo(x).Length == 0) ZapisMp4.Sprzatnij(x); plik = System.IO.Path.Combine(f, "Orbit " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".mp4"); } catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { Dziennik.Blad(ex, "nagrywanie"); Melduj(Meldunki.Blad, Tr("Nagranie nieudane"), ex.Message); return; }
            if (Nagranie.MaloMiejsca(plik)) { Melduj(Meldunki.Blad, Tr("Nagranie nieudane"), Tr("Za mało miejsca na dysku")); return; } ZamknijKosmos(); ZamknijPodgladKadru(); if (kosFoto.ToolTip is ToolTip d) d.IsOpen = false;
            odlicz = new Odliczanie(Odliczanie.Srodek(o, PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1), _ => TykNagrania(null, null), tak =>
            {
                odlicz = null; if (!tak || zamyka) { PoNagraniu(); if (!zamyka) Powiedz(Tr("Nagrywanie odwołane")); return; } Pozniej(140, () => Nagrywaj(o, plik, fragment));   // odliczanie zdąży zniknąć z ekranu, zanim ruszy film
            }); odlicz.Show(); PoNagraniu();
        }
        void Nagrywaj(Przestrzen.Prostokat o, string plik, bool fragment)
        {
            if (nagranie != null || zamyka) return; Nagranie.Wybrane = U.DzwiekNagrania; Nagranie.ZKursorem = U.KursorNagrania; Nagranie n = null; n = nagranie = NoweNagranie(o, plik, blad => Dispatcher.BeginInvoke(new Action(() => KoniecNagrania(n, blad))));
            nagranieZ = nagranieZ ?? new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; nagranieZ.Tick -= TykNagrania; nagranieZ.Tick += TykNagrania; nagranieZ.Start(); if (fragment) { ramkaN = new RamkaNagrania(o); ramkaN.Show(); } PoNagraniu();
        }
        internal static Func<Przestrzen.Prostokat, string, Action<string>, Nagranie> NoweNagranie = (o, p, k) => new Nagranie(o, p, k);
        void TykNagrania(object s, EventArgs e) { dolny.TykNagrania(); listwa?.TykNagrania(); }
        void PoNagraniu() { PrzyciskiKosmosu(); RysujSzybka(); OdswiezStery(); listwa?.Opraw(); foreach (var e in ekrany) e.Opraw(); UstawPrzypiete(); }
        void KoniecNagrania(Nagranie n, string blad)
        {
            if (n != nagranie) return; var czas = CzasNagrania; nagranie = null; nagranieZ.Stop(); ramkaN?.Zamknij(); ramkaN = null; PoNagraniu(); if (blad != null) { ZapisMp4.Sprzatnij(n.Plik); Melduj(Meldunki.Blad, Tr("Nagranie nieudane"), blad); return; }
            PokazPodglad(n.Plik, null, czas + " · " + Tr(n.Dzwieki == 2 ? "bez dźwięku" : n.Dzwieki == 0 ? "z dźwiękiem" : n.BezMikrofonu ? "z dźwiękiem, ale bez mikrofonu" : "z dźwiękiem i mikrofonem") + " · " + Tr("zapisane w Wideo") + (n.Pelny ? " · " + Tr("kończyło się miejsce na dysku") : ""));
        }
        // zamykany Orbit kończy plik, żeby dał się odtworzyć
        void DokonczNagranie() { ZamknijPodgladKadru(); wyborF?.Zamknij(); odlicz?.Zamknij(); ramkaN?.Zamknij(); if (nagranie == null) return; nagranie.Zatrzymaj(); nagranie.Poczekaj(6000); }

        // ---------- zdjęcie całego ekranu ----------
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint co);
        void Pozniej(int ms, Action a) { var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); a(); }); z.Start(); }
        void PoChowaniu(Action a) { if (kosFoto.ToolTip is ToolTip d) d.IsOpen = false; ZamknijKosmos(); ZamknijPodgladKadru(); dymek.Visibility = Visibility.Collapsed; Pozniej(260, a); }   // dymek i wybór zdążą zniknąć
        void ZdjecieEkranu(bool fragment)
        {
            if (fragment) { Wskaz(false, (r, b) => { var ek = wskazany; ZrobZdjecie(() => { var c = new CroppedBitmap(b, new Int32Rect(r.L - ek.L, r.T - ek.T, r.W, r.H)); c.Freeze(); return c; }, "Orbit", ""); }); return; }
            var o = Przestrzen.EkranMyszy(); PoChowaniu(() => ZrobZdjecie(() => ZlapEkran(o), "Orbit", Tr("Windows nie dał obrazu ekranu. Spróbuj jeszcze raz")));
        }
        // zatrzymany obraz ekranu, na którym jest mysz, i prostokąt wskazany przez użytkownika
        Przestrzen.Prostokat wskazany;
        void Wskaz(bool film, Action<Przestrzen.Prostokat, BitmapSource> dalej)
        {
            if (wyborF != null) return; var o = wskazany = Przestrzen.EkranMyszy(); PoChowaniu(() =>
            {
                if (wyborF != null || zamyka) return; var b = ZlapEkran(o); if (b == null) { Melduj(Meldunki.Blad, Tr("Zdjęcie nieudane"), Tr("Windows nie dał obrazu ekranu. Spróbuj jeszcze raz")); return; } wyborF = new WyborFragmentu(b, o, film, r => { wyborF = null; if (r != null && !zamyka) dalej(r.Value, b); }); wyborF.Show();
            });
        }
        static BitmapSource ZlapEkran(Przestrzen.Prostokat o)
        {
            if (o.W < 1 || o.H < 1) return null; var ek = GetDC(IntPtr.Zero); if (ek == IntPtr.Zero) return null;
            try { using (var pl = new Rogi.Plotno()) { if (!pl.Ustaw(o.W, o.H) || !BitBlt(pl.Dc, 0, 0, o.W, o.H, ek, o.L, o.T, 0x40CC0020)) return null; var p = new int[o.W * o.H]; Marshal.Copy(pl.Bity, p, 0, p.Length); var b = BitmapSource.Create(o.W, o.H, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, p, o.W * 4); b.Freeze(); return b; } } finally { ReleaseDC(IntPtr.Zero, ek); }   // razem z oknami przezroczystymi (0x40000000)
        }
    }
}
