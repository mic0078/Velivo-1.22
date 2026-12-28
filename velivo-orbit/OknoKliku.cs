using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖱 dźwięk kliknięcia z testerem (właściciel 2026-12-28: „aby użytkownik mógł sobie usłyszeć najpierw”): kulę klika się lewym i prawym przyciskiem, żeby posłuchać, a ustawia dopiero podpisanym przyciskiem, osobno dla lewego i prawego
    sealed partial class Okno
    {
        static readonly string[] _opisyKlikow = { "", "Miękkie, ciepłe muśnięcie", "Mała kropla wody", "Stuknięcie w szkło, z blaskiem", "Suche, naturalne puknięcie", "Okrągłe i lekkie", "Jak dotknięcie papieru", "Czysty ton z krótkim ogonem", "Podwójny: wciśnięcie i puszczenie" };
        static string PlikKliku(bool prawy) => prawy ? Dzwiek.KlikPrawy : Dzwiek.KlikLewy;
        string NazwaKliku(bool prawy) => Dzwiek.Wlasny(PlikKliku(prawy)) ? Tr("Twój") : Tr(Dzwiek.Kliki[prawy ? U.KlikPrawy : U.KlikLewy]);
        int seriaNr;
        // tak brzmi szybkie klikanie: dwa lewe, przerwa, prawy, lewy
        void SeriaKliku(int i) { int nr = ++seriaNr; foreach (var (ms, prawy) in new[] { (1, false), (220, false), (430, false), (900, true), (1450, false) }) Potem(ms, () => { if (nr == seriaNr && nakladka.Visibility == Visibility.Visible) Dzwiek.Klik(prawy, i, true, true); }); }
        void OtworzKlik() { Dzwiek.Graj("menu"); Nakladka(); poZamknieciu = () => { seriaNr++; PoPowrocie(() => { if (w.T == Typ.Dzwieki) Rysuj(null, false); }); }; RysujKlik(); PierwszyRaz("klik", true); }
        void RysujKlik()
        {
            const double W = 1240, H = 860, Kw = 280, Kh = 316, D = 134; const string Opis = "Kliknij kulę lewym albo prawym przyciskiem myszy, żeby posłuchać. Zmieni się dopiero, gdy go ustawisz."; OknoElipsy we = null; Action<FrameworkElement, double, double, bool> Na; if (WElipsie) { we = new OknoElipsy(this); we.Tytul(Tr("Dźwięk kliknięcia"), Tr(Opis), Kolo.Rysunek("p-mysz")); Na = we.Plaskie(W, 132, 608, -0.635, 0.68); } else PanelSieci(W, H, Tr("Dźwięk kliknięcia"), Tr(Opis), Kolo.Rysunek("p-mysz"), ZamknijNakladke, out Na, Ekran.ActualHeight > 900 ? 0.92 : 1);
            Button Ust(bool prawy, int i)
            {
                bool tu = i == (Dzwiek.Wlasny(PlikKliku(prawy)) ? -1 : prawy ? U.KlikPrawy : U.KlikLewy); var b = LadB(Tr(tu ? prawy ? "Prawy" : "Lewy" : prawy ? "Na prawy" : "Na lewy"), tu ? PtaszekL : null, () => UstawKlik(prawy, i), tu, 38, 14.5); b.Padding = new Thickness(13, 0, 13, 2); if (tu) b.BorderThickness = new Thickness(2.5); b.ToolTip = Listwa.Dymek(Tr(prawy ? "Ustaw ten dźwięk na prawy przycisk myszy" : "Ustaw ten dźwięk na lewy przycisk myszy")); AutomationProperties.SetName(b, Tr(Dzwiek.Kliki[i]) + ", " + Tr(prawy ? "Na prawy" : "Na lewy") + (tu ? ", " + Tr("wybrany") : "")); return b;
            }
            for (int n = 1; n < Dzwiek.Kliki.Length; n++)
            {
                int i = n; double x = (W - 4 * Kw) / 2 + (n - 1) % 4 * Kw, y = 136 + (n - 1) / 4 * Kh; var c = new Canvas { Width = Kw, Height = Kh }; Na(c, x, y, false); void N(FrameworkElement e, double cy) { double sz = Szer(e); Canvas.SetLeft(e, (Kw - sz) / 2); Canvas.SetTop(e, cy); c.Children.Add(e); }
                var k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Posłuchaj: lewy albo prawy przycisk myszy")) }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(Kolo.T(n.ToString(), 30, null, Kolo.Mieta)); sp.Children.Add(Kolo.T(Tr(Dzwiek.Kliki[n]), 16)); k.Content = sp; AutomationProperties.SetName(k, Tr("Posłuchaj") + ": " + Tr(Dzwiek.Kliki[n])); k.Click += (s, e) => { seriaNr++; Dzwiek.Klik(false, i, true, true); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; seriaNr++; Dzwiek.Klik(true, i, true, true); }; Canvas.SetLeft(k, (Kw - D) / 2); c.Children.Add(k); if (n == 1) k.Loaded += (s, e) => k.Focus();
                N(new Przewijany(Lad(Tr(_opisyKlikow[n]), 15, false, Kolo.Szary), Kw - 20), D + 8); var rz = new StackPanel { Orientation = Orientation.Horizontal }; rz.Children.Add(Ust(false, i)); var pr = Ust(true, i); pr.Margin = new Thickness(8, 0, 0, 0); rz.Children.Add(pr); N(rz, D + 40); var se = Przycisk(Tr("Posłuchaj serii"), 14, () => SeriaKliku(i), false); se.Height = 34; se.Padding = new Thickness(13, 0, 13, 2); AutomationProperties.SetName(se, Tr("Posłuchaj serii") + ": " + Tr(Dzwiek.Kliki[n])); N(se, D + 86);
            }
            // cisza i własny plik na dole, osobno dla każdego przycisku myszy
            var dolE = new List<(string t, string rys, bool on, Action a, bool guzik, string opis)>(); double dx = 48; foreach (var prawy in new[] { false, true })
            {
                bool cisza = !Dzwiek.Wlasny(PlikKliku(prawy)) && (prawy ? U.KlikPrawy : U.KlikLewy) == 0, swoj = Dzwiek.Wlasny(PlikKliku(prawy)); if (we != null) dolE.Add((Tr(prawy ? "Prawy:" : "Lewy:"), null, false, null, false, null)); var t = Lad(Tr(prawy ? "Prawy:" : "Lewy:"), 16, true); if (we == null) Na(t, dx, H - 71, false); dx += Szer(t) + 10;
                foreach (var (nazwa, on, a) in new (string, bool, Action)[] { ("Bez dźwięku", cisza, () => UstawKlik(prawy, 0)), ("Wgraj swój", swoj, () => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Skąd wziąć dźwięk?"), Wybor = r => WgrajDzwiek(PlikKliku(prawy), Tr("Dźwięk kliknięcia"), r) }, null)) }) { if (we != null) { dolE.Add((Tr(nazwa), on ? PtaszekL : null, on, a, true, Tr(prawy ? "Prawy:" : "Lewy:") + " " + Tr(nazwa))); continue; } var b = LadB(Tr(nazwa), on ? PtaszekL : null, a, on, 44, 15); if (on) b.BorderThickness = new Thickness(2.5); AutomationProperties.SetName(b, Tr(prawy ? "Prawy:" : "Lewy:") + " " + Tr(nazwa)); Na(b, dx, H - 80, false); dx += Szer(b) + 8; } dx += 22;
            }
            if (we == null) return; double Dl((string t, string rys, bool on, Action a, bool guzik, string opis) q) => q.guzik ? we.Szer(q.t, q.rys != null) + we.Odstep : NapisLuku.Szer(q.t, we.F(17), true) + 28 * we.S; double x0 = -dolE.Sum(Dl) / 2; foreach (var q in dolE) { double dl = Dl(q); if (q.guzik) AutomationProperties.SetName(we.Rzad(0.745, x0, (q.t, q.rys, q.on, 0, q.a))[0], q.opis); else we.Napis(q.t, 0.745, x0 + 16 * we.S, -1, 17, true, Kolo.Napis); x0 += dl; } we.Rzad(0.88, -we.Szer(Tr("Wróć")) / 2, (Tr("Wróć"), null, true, 0, ZamknijNakladke));
        }
        void UstawKlik(bool prawy, int i)
        {
            var z = PlikKliku(prawy); if (Dzwiek.Wlasny(z)) try { Dzwiek.Przywroc(z); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, z); Powiedz(Tr("Nie udało się zmienić dźwięku. Poczekaj, aż przestanie grać, i spróbuj jeszcze raz")); return; }
            if (prawy) U.KlikPrawy = i; else U.KlikLewy = i; Zapisz(); seriaNr++; Dzwiek.Klik(prawy, i, true); RysujKlik(); Zrobione(Tr(prawy ? "Prawy przycisk myszy" : "Lewy przycisk myszy"), Tr(Dzwiek.Kliki[i]));
        }
        // puszczenie przycisku w dowolnym oknie Orbita; dźwięk dopiero po obsłużeniu kliknięcia, bo wejście na planetę, menu i reszta mają swoje
        void KlikMyszy(object s, PreProcessInputEventArgs e)
        {
            if (!(e.StagingItem.Input is MouseButtonEventArgs m) || m.RoutedEvent != Mouse.PreviewMouseUpEvent || m.ChangedButton != MouseButton.Left && m.ChangedButton != MouseButton.Right) return; bool prawy = m.ChangedButton == MouseButton.Right; int nr = Dzwiek.Nr; Dispatcher.BeginInvoke(new Action(() => { if (!zamyka && Dzwiek.Nr == nr) Dzwiek.Klik(prawy, prawy ? U.KlikPrawy : U.KlikLewy); }), DispatcherPriority.Input);
        }
    }
}
