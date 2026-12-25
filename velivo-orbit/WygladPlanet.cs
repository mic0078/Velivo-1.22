using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🪐 każda planeta i każdy księżyc mogą mieć swój wygląd (właściciel 2026-12-25): „Moje skróty” od razu są Księżycem, reszta zostaje kulą, dopóki ktoś nie wybierze inaczej. Światło, cień i połysk kładzie na obraz ta sama kula co zawsze (Kolo.cs).
    // Obrazy powstają w dokumentacja/planety-orbit.py; każdy czytany raz, dopiero gdy jest potrzebny
    static class WygladPlanet
    {
        internal const int Saturn = 10; internal static readonly string[] Nazwy = { "Zwykła kula", "Księżyc", "Mars", "Ziemia", "Jowisz", "Wenus", "Neptun", "Lawowa", "Lodowa", "Fioletowa", "Saturn", "Velora", "Nokturna", "Koralis", "Zefira" };
        static readonly Dictionary<string, ImageBrush> gotowe = new Dictionary<string, ImageBrush>(); static readonly HashSet<string> czytane = new HashSet<string>(); static readonly ImageSource[] male = new ImageSource[Nazwy.Length]; static bool maleJasne; static ImageSource pierscien;
        static BitmapImage Plik(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/VelivoOrbit;component/" + n); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        internal static ImageSource Pierscien => pierscien ?? (pierscien = Plik("planety/pierscien.png"));
        // null = zwykła kula albo własny obraz, który dopiero się czyta (wtedy na koniec: potem). Usunięty plik zostaje zwykłą kulą
        internal static Brush Pedzel(string jaki, Action potem)
        {
            if (string.IsNullOrEmpty(jaki) || jaki == "0") return null; if (gotowe.TryGetValue(jaki, out var p)) return p; ImageBrush Z(ImageSource o) { var b = new ImageBrush(o) { Stretch = Stretch.UniformToFill }; b.Freeze(); return b; }
            if (int.TryParse(jaki, out int i)) return i > 0 && i < Nazwy.Length ? gotowe[jaki] = Z(Plik("planety/" + i + ".jpg")) : null; if (!czytane.Add(jaki)) return null;
            var d = System.Windows.Threading.Dispatcher.CurrentDispatcher; ThreadPool.QueueUserWorkItem(_ => { ImageBrush b = null; try { b = Z(Okno.Zdjecie(jaki, 440)); } catch (Exception ex) { Dziennik.Blad(ex, "własna planeta"); } if (b != null) d.BeginInvoke(new Action(() => { gotowe[jaki] = b; potem(); })); }); return null;
        }
        // drugi zestaw obrazków na planetach (właściciel 2026-12-25): nieruchome modele 3D z dokumentacja/obrazki-orbit.html i .py; null = tego obrazka w nim nie ma
        static readonly HashSet<string> _realne = new HashSet<string> { "muzyka", "rozmowy", "internet", "kino", "komputer", "skroty", "pliki", "gry", "praca", "programy", "dyski", "zdrowie" }; static readonly Dictionary<string, ImageSource> obrazki = new Dictionary<string, ImageSource>();
        internal static ImageSource Obrazek(string n) => !_realne.Contains(n) ? null : obrazki.TryGetValue(n, out var o) ? o : obrazki[n] = Plik("obrazki/" + n + ".png");
        internal static void Zapomnij(string jaki) => czytane.Remove(jaki);
        // do menu: mała kula ze światłem
        internal static ImageSource Miniatura(int i)
        {
            if (maleJasne != Kolo.Jasny) { Array.Clear(male, 0, male.Length); maleJasne = Kolo.Jasny; } if (male[i] != null) return male[i]; var g = new DrawingGroup(); double s = i == Saturn ? 52 : 90; var c = new Point(100, 100); var k = new EllipseGeometry(c, s, s); void D(Brush b) { if (b != null) g.Children.Add(new GeometryDrawing(b, null, k)); } Brush R(string n) => Application.Current?.TryFindResource(n) as Brush;
            g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 200, 200)))); D(Pedzel(i.ToString(), null) ?? Kolo.TloMiejsce); D(R("KulaBrzeg")); D(R("KulaOdbicie")); D(R("KulaPolysk")); if (i == Saturn) g.Children.Add(new ImageDrawing(Pierscien, new Rect(100 - 2 * s, 100 - 2 * s, 4 * s, 4 * s))); g.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 200, 200)); var o = new DrawingImage(g); o.Freeze(); return male[i] = o;
        }
    }

    sealed partial class Okno
    {
        string WygladMiejsca(string m) => U.Wyglady.TryGetValue(m, out var x) ? x : m == "skroty" ? "1" : "0";
        void Ubierz(Kolo k) { var j = WygladMiejsca(k.Miejsce); k.Planeta(WygladPlanet.Pedzel(j, () => { if (!zamyka) Rysuj(null, false); }), j == WygladPlanet.Saturn.ToString(), NazwaWygladu(j)); }
        // tylko na głównym ekranie; zwykła kula i własny obraz nie mają nazwy
        string NazwaWygladu(string j) => U.NazwyPlanet && w.T == Typ.Srodek && int.TryParse(j, out int i) && i > 0 && i < WygladPlanet.Nazwy.Length ? Tr(WygladPlanet.Nazwy[i]) : null;
        void UstawWyglad(string m, string jaki) { U.Wyglady[m] = jaki; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }
        void ZmienWygladMiejsca(string m)
        {
            string teraz = WygladMiejsca(m); int nr = int.TryParse(teraz, out int t) ? t : WygladPlanet.Nazwy.Length; var l = WygladPlanet.Nazwy.Select((n, i) => (Tr(n), (Action)(() => UstawWyglad(m, i.ToString())))).ToList(); l.Add((Tr("Własny obraz"), () => WlasnaPlaneta(m)));
            Wybierz(U.Nazwa(m), nr, l, Enumerable.Range(0, WygladPlanet.Nazwy.Length).Select(i => "pl-" + i).Concat(new[] { "folder:0:foto" }).ToArray());
        }
        void WlasnaPlaneta(string m) => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Jaki obraz?"), Zdjecia = true, Wybor = r => { while (droga.Count > 0 && w.Wybor != null) w = droga.Pop(); WygladPlanet.Zapomnij(r.Otworz); UstawWyglad(m, r.Otworz); Powiedz(U.Nazwa(m) + ": " + r.Nazwa); } }, null);
        // jednym ruchem wszystkie: każda inna, dobrana do nazwy, albo z powrotem same kule
        static readonly Dictionary<string, int> _dobrane = new Dictionary<string, int> { ["skroty"] = 1, ["gry"] = 2, ["internet"] = 3, ["dyski"] = 4, ["praca"] = 5, ["programy"] = 6, ["kino"] = 7, ["komputer"] = 8, ["muzyka"] = 9, ["pliki"] = 10 };
        void RoznePlanety()
        {
            U.Wyglady.Clear(); var wolne = new Queue<int>(new[] { 11, 12, 13, 14 }.Concat(Enumerable.Range(2, 9))); foreach (var m in U.Kregi(Wszystko).Where(x => !Uklad.Kolko(x))) { if (!_dobrane.TryGetValue(m, out int i)) { i = wolne.Dequeue(); wolne.Enqueue(i); } U.Wyglady[m] = i.ToString(); }
            Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Powiedz(Tr("Każda planeta wygląda teraz inaczej. Pojedynczą zmienisz prawym przyciskiem"));
        }
        void WygladWszystkich() => Krag(Srodek(), Tr("Jak mają wyglądać planety?"), new List<(string, Action)> { (Tr("Każda inna"), RoznePlanety), (Tr("Zwykłe kule"), () => { U.Wyglady.Clear(); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }), (Tr("Wybiorę jedną"), () => Krag(Srodek(), Tr("Którą planetę zmienić?"), U.Kregi(Wszystko).Select(m => (U.Nazwa(m), (Action)(() => ZmienWygladMiejsca(m)))).ToList())), (Tr(U.NazwyPlanet ? "Schowaj nazwy" : "Pokaż nazwy"), () => { U.NazwyPlanet = !U.NazwyPlanet; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }), (Tr("Obrazki: ") + Tr(U.ObrazkiRealne ? "realistyczne" : "rysunkowe"), () => { U.ObrazkiRealne = !U.ObrazkiRealne; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }) }, true, "pl-10", "pl-0", "pl-1", "p-litery", U.ObrazkiRealne ? "ob-kino" : "kino");
    }
}
