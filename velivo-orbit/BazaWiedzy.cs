using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎲 losowa kolejka: najpierw to, co przyszło z internetu; nic nie wraca, zanim nie pokaże się reszta. Gdy lista z internetu się zmieni, pokazane zostają pokazane, a nowe trafiają do kolejki
    sealed class Talia<T>
    {
        static readonly Random los = new Random(); readonly Func<T, string> klucz; readonly Func<T, bool> nowe; List<T> kolej = new List<T>(); int nr = -1;
        internal Talia(Func<T, string> klucz, Func<T, bool> nowe) { this.klucz = klucz; this.nowe = nowe; }
        internal int Nr => nr + 1; internal int Ile => kolej.Count; internal T Teraz => kolej[Math.Max(0, nr)];
        // pokazane = co liczy się jako już widziane, gdy kolejka dopiero powstaje
        internal Talia<T> Ustaw(List<T> wszystkie, Func<T, bool> pokazane)
        {
            var ma = new Dictionary<string, T>(); foreach (var x in wszystkie) ma[klucz(x)] = x; if (kolej.Count == ma.Count && kolej.All(x => ma.ContainsKey(klucz(x)))) { for (int i = 0; i < kolej.Count; i++) kolej[i] = ma[klucz(kolej[i])]; return this; }
            var byly = kolej.Count == 0 ? ma.Values.Where(pokazane).ToList() : kolej.Take(nr + 1).Where(x => ma.ContainsKey(klucz(x))).Select(x => ma[klucz(x)]).ToList(); var k = new HashSet<string>(byly.Select(klucz)); nr = byly.Count - 1; kolej = byly.Concat(ma.Values.Where(x => !k.Contains(klucz(x))).OrderBy(x => nowe(x) ? 0 : 1).ThenBy(x => los.Next())).ToList(); return this;
        }
        internal bool Koniec => nr + 1 >= kolej.Count;
        internal T Nastepna()
        {
            if (!Koniec) return kolej[++nr]; var ost = nr >= 0 ? klucz(kolej[nr]) : null; kolej = kolej.OrderBy(x => los.Next()).ToList(); if (kolej.Count > 1 && klucz(kolej[0]) == ost) { var x = kolej[0]; kolej.RemoveAt(0); kolej.Add(x); } nr = 0; return kolej[0];
        }
        // ta będzie następna
        internal void Wybierz(string k) { int i = kolej.FindIndex(x => klucz(x) == k); if (i < 0) return; var z = kolej[i]; kolej.RemoveAt(i); if (i <= nr) nr--; kolej.Insert(nr + 1, z); }
    }

    // 📖 podręczna baza wiedzy (właściciel 2026-12-27): ciekawostki i zdjęcia wbudowane na stałe oraz dochodzące z tej samej listy co „Zdjęcie dnia”. Lista może też poprawić albo wycofać wbudowaną ciekawostkę, więc wiedza się nie starzeje bez nowej wersji Orbita
    static class BazaWiedzy
    {
        internal const string Wszechswiat = "Wszechświat";
        internal sealed class Fakt { internal string Klucz, Tekst; internal bool Siec; }
        internal sealed class Foto { internal string Plik, Opis, Autor, OZdjeciu; internal DzienKosmosu.Wpis W; internal string Klucz => W?.id ?? Plik; }
        static readonly Dictionary<string, Talia<Fakt>> fakty = new Dictionary<string, Talia<Fakt>>(); static readonly Dictionary<string, Talia<Foto>> zdjecia = new Dictionary<string, Talia<Foto>>(); static HashSet<string> czytane;
        internal static Func<bool> Wolno = () => true;   // „Nowości z kosmosu” wyłączone = tylko to, co wbudowane
        internal static string PlikCzytanych = Path.Combine(Dziennik.Folder, "przeczytane.txt");
        static DzienKosmosu.Spis Lista => Wolno() ? DzienKosmosu.Lista : null;

        // liczby i opisy świata też da się poprawić z listy (właściciel 2026-12-27: „ponad 270” księżyców Saturna zostało, choć ciekawostka obok miała już 293)
        static DzienKosmosu.Nowosc Poprawka(string swiat, string t) => Lista?.poprawki?.Find(x => x?.bylo == t && (x.swiat == null || x.swiat == swiat));
        internal static string Swieze(string swiat, string t) { var p = Poprawka(swiat, t); return string.IsNullOrWhiteSpace(p?.pl) || string.IsNullOrWhiteSpace(p.en) ? Tr(t) : En ? p.en : p.pl; }
        internal static List<Fakt> Wszystkie(string swiat)
        {
            var l = Lista; var w = new List<Fakt>(); foreach (var t in Ciekawostki.O[swiat]) { var p = Poprawka(swiat, t); if (p == null) w.Add(new Fakt { Klucz = t, Tekst = Tr(t) }); else if (!string.IsNullOrWhiteSpace(p.pl) && !string.IsNullOrWhiteSpace(p.en)) w.Add(new Fakt { Klucz = p.pl, Tekst = En ? p.en : p.pl, Siec = true }); }
            if (l == null) return w; foreach (var f in l.fakty ?? new List<DzienKosmosu.Nowosc>()) if (f.swiat == swiat) w.Add(new Fakt { Klucz = f.pl, Tekst = En ? f.en : f.pl, Siec = true });
            foreach (var z in l.zdjecia) if (z.swiat == swiat && !z.bezFaktu) w.Add(new Fakt { Klucz = z.id, Tekst = z.T[0] + ": " + z.T[2], Siec = true }); return w;
        }
        internal static Talia<Fakt> Fakty(string swiat)
        {
            if (czytane == null) { czytane = new HashSet<string>(); try { if (File.Exists(PlikCzytanych)) czytane = new HashSet<string>(File.ReadAllLines(PlikCzytanych)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "przeczytane"); } }
            if (fakty.TryGetValue(swiat, out var t)) return t.Ustaw(Wszystkie(swiat), null); fakty[swiat] = t = new Talia<Fakt>(x => x.Klucz, x => x.Siec); t.Ustaw(Wszystkie(swiat), x => czytane.Contains(Znak(x))); if (swiat == "_" && t.Nr == 0) t.Wybierz(Ciekawostki.O[swiat][0]); return t;
        }
        // przeczytane zostają także po zamknięciu Orbita; po ostatniej ciekawostce świat zaczyna się od nowa
        internal static Fakt Czytaj(string swiat, string wybrana = null)
        {
            var t = Fakty(swiat); if (wybrana != null) t.Wybierz(wybrana); if (t.Koniec) foreach (var x in Wszystkie(swiat)) czytane.Remove(Znak(x)); var f = t.Nastepna(); Przeczytana(f); return f;
        }
        static void Przeczytana(Fakt f) { if (!czytane.Add(Znak(f))) return; try { File.WriteAllLines(PlikCzytanych, czytane); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "przeczytane"); } }
        static string Znak(Fakt f) { uint h = 2166136261; foreach (var c in f.Klucz) h = unchecked((h ^ c) * 16777619); return h.ToString("x8"); }

        // zdjęcie bez własnego opisu nie wchodzi do losowania, żeby tekst obok nigdy nie dotyczył innego (właściciel 2026-12-27); tylkoGotowe = bez internetu: wbudowane i te, które już są na dysku
        internal static Talia<Foto> Zdjecia(string swiat, bool tylkoGotowe)
        {
            var sw = Swiat.O[swiat]; var w = sw.Zdjecia.Select(z => new Foto { Plik = z.plik, Opis = Tr(z.opis), Autor = z.autor, OZdjeciu = Tr(Swiat.OZdjeciu[z.plik]) }).ToList(); var l = Lista;
            if (l != null) foreach (var z in l.zdjecia.Concat(l.galeria)) if (z.swiat == swiat && !string.IsNullOrWhiteSpace(z.OZdjeciu) && (!tylkoGotowe || DzienKosmosu.Gotowe(z) != null)) w.Add(new Foto { W = z, Opis = z.T[0], Autor = z.autor, OZdjeciu = z.OZdjeciu });
            if (!zdjecia.TryGetValue(swiat, out var t)) zdjecia[swiat] = t = new Talia<Foto>(x => x.Klucz, x => x.W != null); return t.Ustaw(w, x => x.Plik == sw.Zdjecia[0].plik);
        }
        internal static IEnumerable<(string swiat, Fakt f)> Szukaj(Func<string, bool> pasuje) => Swiat.Kolej.SelectMany(s => Wszystkie(s).Where(f => pasuje(f.Tekst)).Select(f => (s, f)));
        static int bezSieci; static bool nieMa;
        internal static bool BrakSieci { get => !NetworkInterface.GetIsNetworkAvailable() || nieMa && unchecked(Environment.TickCount - bezSieci) < 60000; set { nieMa = value; bezSieci = Environment.TickCount; } }
    }

    sealed partial class Okno
    {
        const string ZnakKostki = "M4.5,7.5 L12,3.5 L19.5,7.5 V16.5 L12,20.5 L4.5,16.5 Z M4.5,7.5 L12,11.5 L19.5,7.5 M12,11.5 V20.5", ZnakSwiata = "M12,3 A9,9 0 1 1 11.99,3 M3,12 C7,8 17,8 21,12 M12,3 C8,7 8,17 12,21", ZnakOpisu = "M20,12 H5 M11,6 L5,12 L11,18";
        internal static readonly Dictionary<string, string> OCzym = new Dictionary<string, string> { ["Słońce"] = "O Słońcu", ["Wenus"] = "O Wenus", ["Ziemia"] = "O Ziemi", ["Księżyc"] = "O Księżycu", ["Mars"] = "O Marsie", ["Jowisz"] = "O Jowiszu", ["Saturn"] = "O Saturnie", ["Neptun"] = "O Neptunie", ["Czarna dziura"] = "O czarnej dziurze", [BazaWiedzy.Wszechswiat] = "O wszechświecie" };
        static string TytulCiekawostki(string swiat) { var o = Tr(OCzym[swiat]); return Tr("Ciekawostka ") + char.ToLowerInvariant(o[0]) + o.Substring(1); }
        const uint ZlotyZnak = 0xFFFFD36B, MietaZnak = 0xFF5FE3C0;
        static string KtoraZ(int nr, int ile, bool siec) => nr + Tr(" z ") + ile + " · " + Tr(siec ? "z internetu" : "wbudowane");

        // złota karta w miejscu opisu
        FrameworkElement KartaCiekawostki(string swiat, BazaWiedzy.Fakt f, double w, double h)
        {
            var g = new Grid { Margin = new Thickness(28, 20, 28, 18) }; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); var gora = new DockPanel(); var t = BazaWiedzy.Fakty(swiat); var ile = NapisOkna(KtoraZ(t.Nr, t.Ile, f.Siec), 14, false, Kolo.Szary, 0); ile.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ile, Dock.Right); gora.Children.Add(ile);
            var ty = new StackPanel { Orientation = Orientation.Horizontal }; ty.Children.Add(new Image { Source = PanelWindows.Obraz(swiat == BazaWiedzy.Wszechswiat ? ZnakSwiata : ZnakKostki, ZlotyZnak), Width = 21, Height = 21, Margin = new Thickness(0, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center }); ty.Children.Add(NapisOkna(TytulCiekawostki(swiat), 18, true, Zloty, 0)); gora.Children.Add(ty); g.Children.Add(gora);
            var n = NapisOkna(f.Tekst, 26, true, Kolo.Napis, w - 58); for (double pt = 26; ; pt--) { n.FontSize = pt; n.LineHeight = Math.Round(pt * 1.35); n.Measure(new Size(w - 58, double.PositiveInfinity)); if (n.DesiredSize.Height <= h - 84 || pt <= 14) break; } n.VerticalAlignment = VerticalAlignment.Center; Grid.SetRow(n, 1); g.Children.Add(n);
            var k = new Grid { Width = w, Height = h }; k.Children.Add(new Border { CornerRadius = new CornerRadius(31), Background = Kolo.Wiersz, BorderBrush = Zloty, BorderThickness = new Thickness(1.6), Effect = new DropShadowEffect { Color = Color.FromRgb(0xFF, 0xD3, 0x6B), BlurRadius = 24, ShadowDepth = 0, Opacity = 0.22 } }); k.Children.Add(g); System.Windows.Automation.AutomationProperties.SetName(k, f.Tekst); return k;
        }
    }
}
