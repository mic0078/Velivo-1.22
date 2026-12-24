using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ⏭ poprzedni i następny dźwięk w tle oraz następne tło jednym kliknięciem (właściciel 2026-12-24): prawy górny róg Kosmosu, pod przyciskami. Gdy planety zajmują to miejsce (małe okno), rząd się chowa - to samo jest w Ustawieniach
    sealed partial class Okno
    {
        readonly StackPanel szybka = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 14, 20, 0), Visibility = Visibility.Collapsed };
        const double SzybkaD = 54; const string Pauza = "M7,5 H10 V19 H7 Z M14,5 H17 V19 H14 Z", Graj = "M7,5 L18,12 L7,19 Z", Poprz = "M17,5 L9,12 L17,19 Z M6,5 H8 V19 H6 Z", Nast = "M7,5 L15,12 L7,19 Z M16,5 H18 V19 H16 Z";

        static int Kolejny(int teraz, int ile, int o) => ((teraz + o) % ile + ile) % ile;
        // muzyka: 1-6 nasze, 7 własny plik, gdy jest; z wyłączonej strzałka włącza pierwszy albo ostatni
        int DzwiekObok(int o) { int ile = U.PodkladPlik != "" ? Podklad.Wlasny : Podklad.Wlasny - 1; return U.Podklad == Podklad.Bez ? o > 0 ? 1 : ile : Kolejny(U.Podklad - 1, ile, o) + 1; }
        int TloObok() => Kolejny(U.Tlo, U.TloPlik != "" ? TloKosmosu.Wlasne + 1 : TloKosmosu.Wlasne, 1);
        static string NazwaDzwieku(int i, string plik) => i == Podklad.Wlasny ? System.IO.Path.GetFileNameWithoutExtension(plik) : Tr(Podklad.Nazwy[i]);

        // dwa osobne zatrzymania (właściciel 2026-12-24); wybrany dźwięk i efekty zostają zapamiętane
        void ZatrzymajMuzyke(bool stoj) { U.PodkladStoi = stoj; if (U.Podklad == Podklad.Bez) U.Podklad = Podklad.Synth; Zapisz(); WlaczPodklad(); Rysuj(null, false); Powiedz(stoj ? Tr("Muzyka zatrzymana") : Tr("Muzyka w tle: ") + NazwaDzwieku(U.Podklad, U.PodkladPlik)); }
        void ZatrzymajRuch(bool stoj) { U.RuchStoi = BlaskPrzyciskow.Stoi = stoj; KursorOrbita.Zywe = Anim && !stoj; Zapisz(); dolny.Buduj(); Rysuj(null, false); Powiedz(Tr(stoj ? "Wszystko stoi. Ten sam przycisk włączy ruch" : "Animacje znowu działają")); }
        void RysujSzybka()
        {
            szybka.Children.Clear(); if (w.T != Typ.Srodek) { szybka.Visibility = Visibility.Collapsed; return; }
            void K(ImageSource obraz, double ile, string opis, Action a) { var k = new Kolo(SzybkaD, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(10, 0, 0, 0) }; k.Sama(obraz, opis, SzybkaD * ile); k.ToolTip = Listwa.Dymek(opis); k.Click += (s, e) => a(); szybka.Children.Add(k); }
            void InnyDzwiek(int o) { UstawPodklad(DzwiekObok(o)); Powiedz(Tr("Muzyka w tle: ") + NazwaDzwieku(U.Podklad, U.PodkladPlik)); }
            K(PanelWindows.Obraz(Poprz, Fiol), 0.5, Tr("Poprzedni dźwięk: ") + NazwaDzwieku(DzwiekObok(-1), U.PodkladPlik), () => InnyDzwiek(-1)); bool gra = U.Podklad != Podklad.Bez && !U.PodkladStoi; K(PanelWindows.Obraz(gra ? Pauza : Graj, gra ? Fiol : Ziel), 0.5, Tr(gra ? "Zatrzymaj muzykę" : "Włącz muzykę"), () => ZatrzymajMuzyke(gra)); K(PanelWindows.Obraz(Nast, Fiol), 0.5, Tr("Następny dźwięk: ") + NazwaDzwieku(DzwiekObok(1), U.PodkladPlik), () => InnyDzwiek(1));
            K(Kolo.Rysunek(U.RuchStoi ? "ruch-graj" : "ruch-stoj"), 0.74, Tr(U.RuchStoi ? "Włącz animacje" : "Zatrzymaj wszystkie animacje"), () => ZatrzymajRuch(!U.RuchStoi));
            int t = TloObok(); K(Kolo.Rysunek("t-" + t), 0.74, Tr("Następne tło: ") + Tr(TloKosmosu.Nazwy[t]), () => { if (t == TloKosmosu.Wlasne && !TloKosmosu.Wczytaj(U.TloPlik)) { U.Tlo = 0; t = 0; } UstawWybraneTlo(t); Powiedz(Tr("Tło: ") + Tr(TloKosmosu.Nazwy[t])); });
            var r = new Rect(pole.ActualWidth - szybka.Margin.Right - 5 * (SzybkaD + 10), szybka.Margin.Top, 5 * (SzybkaD + 10), SzybkaD); szybka.Visibility = pole.Children.OfType<Kolo>().Any(k => { double dx = k.Srodek.X - Math.Max(r.Left, Math.Min(r.Right, k.Srodek.X)), dy = k.Srodek.Y - Math.Max(r.Top, Math.Min(r.Bottom, k.Srodek.Y)); return dx * dx + dy * dy < (k.D / 2 + 8) * (k.D / 2 + 8); }) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
