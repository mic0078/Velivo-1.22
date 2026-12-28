using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🧩 „Więcej opcji” dla pliku (makieta właściciela 2026-12-28: „Buduj panel”; wcześniej koło z wielkich kul uciętych napisów). U góry podstawowe czynności na pliku jako kule, niżej to, co dają Windows i inne programy: jedna opcja - jeden przycisk z obrazkiem i napisem, pogrupowane po programach.
    // Podstawy i to, co Orbit wie sam, widać od razu; opcje innych programów dochodzą, gdy Windows je zbierze
    sealed partial class Okno
    {
        sealed class Opcja { internal string T, Rys; internal ImageSource Obraz; internal Action A; internal bool Dalej; }
        Action poZamknieciu;
        static readonly string[] _podstawy = { "Otwórz", "Kopiuj", "Wytnij", "Wklej tutaj", "Kopiuj do…", "Przenieś do…", "Zmień nazwę", "Rozpakuj", "Spakuj", "Do kosza", "Odinstaluj" };
        // czasowniki Windows: obrazek i to, że należą do pliku, a nie do innego programu
        static readonly Dictionary<string, string> _windows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["runas"] = "bezpieczenstwo", ["runasuser"] = "p-konto", ["copyaspath"] = "o-kopiuj", ["properties"] = "o-info", ["pintohomefile"] = "o-gwiazda", ["edit"] = "o-olowek", ["print"] = "p-drukarka", ["previousversions"] = "u-odnowa", ["Windows.ModernShare"] = "o-przenies-do", ["extract"] = "o-paczka" };
        static readonly HashSet<string> _swoje = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "opencontaining" };   // „Gdzie leży”

        void WiecejOpcji(List<string> l, string nazwa, List<(string t, Action a)> czynnosci, string cel, Rzecz r = null)
        {
            Process pr = null; var klucze = PamiecMenu.Klucze(l); List<MenuWindows.Pozycja> spis = PamiecMenu.Daj(klucze), swiezy = null; bool gotowe = false, zamkniete = false, pierwszy1 = spis == null; (List<string> droga, string c, string t)? czeka = null; var droga1 = new Stack<(string t, List<Opcja> l)>(); double przewin = 0;
            // kula „Odinstaluj” tylko przy programie, który Windows ma w swoim spisie
            var prog = r?.Program == true ? r : cel != null && cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Wszystko.FirstOrDefault(x => x.Program && x.Cel.Equals(cel, StringComparison.OrdinalIgnoreCase)) : null; var odin = prog == null ? null : Odinstalowanie.ZPamieci(prog); var bezOdin = czynnosci; void UstawOdin() => czynnosci = odin == null ? bezOdin : bezOdin.Concat(new[] { (Tr("Odinstaluj"), (Action)(() => PytajOdinstaluj(prog, odin))) }).ToList(); UstawOdin();
            Dzwiek.Graj("menu"); Nakladka(); poZamknieciu = () => { zamkniete = true; if (pr != null) MenuWindows.Koniec(pr); }; Rysuj1();
            if (prog != null) ThreadPool.QueueUserWorkItem(_ => { Odinstalowanie.Wpis x = null; try { x = Odinstalowanie.Swiezo(prog); } catch (Exception ex) { Dziennik.Blad(ex, "spis programów"); return; } Dispatcher.BeginInvoke(new Action(() => { if (zamkniete || x?.Klucz == odin?.Klucz) return; odin = x; UstawOdin(); Rysuj1(); })); });
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Process p = null; List<MenuWindows.Pozycja> x = null; try { p = MenuWindows.Pytaj(l, out x); } catch (Exception ex) { Dziennik.Blad(ex, "menu Windows"); } bool inny = p != null && x != null && PamiecMenu.Slad(x) != PamiecMenu.Slad(spis); if (p != null && x != null && (inny || pierwszy1 || klucze.Count > 1)) PamiecMenu.Zapamietaj(klucze, x);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    swiezy = p == null ? null : x; if (czeka is var (dr, cz, te)) { var o = swiezy == null ? null : PamiecMenu.Znajdz(swiezy, dr, cz); if (o != null) { MenuWindows.Wykonaj(p, o.Id); return; } if (p != null) MenuWindows.Koniec(p); if (!zamyka) Melduj(Meldunki.Blad, Tr("Nie udało się: ") + te, Tr("Windows nie ma już tej opcji dla tego pliku")); return; }
                    if (zamkniete) { if (p != null) MenuWindows.Koniec(p); return; } pr = p; gotowe = true; if (inny || spis == null) { if (inny) spis = x; Rysuj1(); }   // to samo co w pamięci: nic nie mruga
                }));
            });
            // opcja z pamięci działa od razu, także zanim Windows skończy spis: wykona się, gdy tylko będzie gotowy
            void WykonajOpcje(List<string> dr, string c, string te)
            {
                if (swiezy != null) { var o = PamiecMenu.Znajdz(swiezy, dr, c); var q = pr; pr = null; ZamknijNakladke(); if (o != null) MenuWindows.Wykonaj(q, o.Id); else { MenuWindows.Koniec(q); Melduj(Meldunki.Blad, Tr("Nie udało się: ") + te, Tr("Windows nie ma już tej opcji dla tego pliku")); } return; }
                if (gotowe) { ZamknijNakladke(); Melduj(Meldunki.Blad, Tr("Nie udało się: ") + te, Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz")); return; } czeka = (dr, c, te); ZamknijNakladke(); Powiedz(Tr("Otwieram: ") + te);
            }
            void Zrob(Action a) { ZamknijNakladke(); a(); }
            Opcja O(MenuWindows.Pozycja x, string t = null, List<string> nad = null) => new Opcja { T = t ?? x.T, Obraz = ObrazekMenu(x) ?? (x.C != null && _windows.ContainsKey(x.C) ? null : IkonaZNazwy(x.T)), Rys = x.C != null && _windows.TryGetValue(x.C, out var r) ? r : x.P != null && OtworzZa(x.T) ? "programy" : x.P != null && WyslijDo(x.T) ? "o-kopiuj-do" : _znaki1.FirstOrDefault(z => z.s.Split('|').Any(q => x.T.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).rys ?? "o-wiecej", Dalej = x.P != null, A = () => { if (x.P != null) { droga1.Push((x.T, x.P.Select(q => O(q, null, (nad ?? new List<string>()).Concat(new[] { x.T }).ToList())).ToList())); przewin = 0; Rysuj1(); return; } WykonajOpcje((nad ?? new List<string>()).Concat(new[] { x.T }).ToList(), x.C, x.T); } };
            List<(string t, List<Opcja> l)> Grupy()
            {
                var plik = new List<Opcja>(); var g = new List<(string, List<Opcja>)> { (Tr("Plik"), plik) }; string f = null; try { f = cel == null ? null : Path.GetDirectoryName(cel); } catch (ArgumentException) { } if (f != null) plik.Add(new Opcja { T = Tr("Gdzie leży"), Rys = "o-lupa", A = () => Zrob(() => DoFolderu(f, cel)) }); if (spis == null) return g;
                var inne = new List<Opcja>(); var reszta = new List<MenuWindows.Pozycja>(); foreach (var x in spis) { if (x.C != null && _swoje.Contains(x.C)) continue; if (x.C != null && _windows.ContainsKey(x.C) || x.P != null && (OtworzZa(x.T) || WyslijDo(x.T))) plik.Add(O(x)); else reszta.Add(x); }
                // „Velivo Schowek: wyślij do…”, „Velivo Schowek: kopiuj…” - nazwa programu raz, nad jego opcjami
                foreach (var p in reszta.GroupBy(x => Przed(x.T))) { if (p.Key == "" || p.Count() < 2) { inne.AddRange(p.Select(x => O(x))); continue; } g.Add((p.Key, p.Select(x => { var t = x.T.Substring(p.Key.Length + 1).Trim(); return O(x, t == "" ? x.T : char.ToUpper(t[0], Ku) + t.Substring(1)); }).ToList())); }
                if (inne.Count > 0) g.Add((Tr("Inne programy"), inne)); return g;
            }
            void Rysuj1()
            {
                const double W = 980, Hn = 940, RzW = 49, Szw = 292; const int Kol = 3; var kule = droga1.Count > 0 ? new List<(string t, Action a)>() : _podstawy.Select(n => czynnosci.FirstOrDefault(c => c.t == Tr(n))).Where(c => c.a != null).ToList(); var grupy = (droga1.Count > 0 ? new List<(string t, List<Opcja> l)> { ("", droga1.Peek().l) } : Grupy()).Where(g => g.l.Count > 0).ToList();
                double wysL = grupy.Sum(g => (g.t == "" ? 6 : 36) + (g.l.Count + Kol - 1) / Kol * RzW) + (spis == null || spis.Count == 0 ? 44 : 0), gora = kule.Count > 0 ? 204 : 104, naj = Hn - gora - 96, H = gora + Math.Min(naj, wysL) + 96, wid = Math.Min(naj, wysL);
                if (pierwszy1 && droga1.Count == 0) { wysL = Math.Max(wysL, 8 * RzW + 2 * 36); wid = Math.Min(naj, wysL); H = gora + wid + 96; }   // pierwszy raz, zanim jest co pamiętać: okno od razu w zwykłej wielkości, żeby nie skoczyło
                nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H), true); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double x, double y, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
                var ty = NapisOkna(droga1.Count > 0 ? droga1.Peek().t : Tr("Więcej opcji"), 33, true, Kolo.Mieta, 0); ty.TextWrapping = TextWrapping.NoWrap; ty.Measure(new Size(620, 100)); Na(new Przewijany(ty, 620), 42, 28); double za = Math.Min(620, ty.DesiredSize.Width) + 60; Na(new Przewijany(NapisOkna(nazwa, 18, false, Kolo.Szary, 0), W - za - 110), za, 44); var zam = ZamknijOkno(); Na(zam, 36, 28, true);
                Button pierwszy = null; if (kule.Count > 0)
                {
                    double kol = (W - 60) / Math.Max(8, kule.Count), x0 = 30 + (W - 60 - kol * kule.Count) / 2, d = 68; for (int i = 0; i < kule.Count; i++) { var (t, a) = kule[i]; bool kosz = t == Tr("Do kosza"), odin = t == Tr("Odinstaluj"); var k = new Kolo(d, Kolo.TloProgram, kosz ? Kolo.B(0xFFFF8F6B) : odin ? PanelWindows.Barwa(0xFFFF6B81) : Kolo.Linia, odin ? 2 : 1); k.Sama(Kolo.Rysunek(kosz ? RysunekKosza : Obrazki(new List<(string, Action)> { (t, a) })[0]), t, d * 0.58); k.Click += (s, e) => Zrob(a); double xs = x0 + (i + 0.5) * kol; k.Postaw(c, new Point(xs, 104 + d / 2)); pierwszy = pierwszy ?? k; var n = Kolo.T(t, 14.5); n.TextWrapping = TextWrapping.NoWrap; var p = new Przewijany(n, kol - 8) { IsHitTestVisible = false }; p.Measure(new Size(kol - 8, 40)); Na(p, xs - p.DesiredSize.Width / 2, 104 + d + 7); }
                }
                var lista = new Canvas { Width = W - 60, Height = wysL }; double y = 0; Button Wiersz1(Opcja o)
                {
                    var b = Przycisk("", 18, o.A, false); b.Width = Szw; b.Height = 42; b.Padding = new Thickness(10, 0, 14, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; var sp = new StackPanel { Orientation = Orientation.Horizontal, Width = Szw - 26 }; var i = new Image { Source = o.Obraz ?? Kolo.Rysunek(o.Rys), Width = 25, Height = 25, Margin = new Thickness(0, 0, 10, 0) }; if (o.Obraz is BitmapSource z && z.PixelWidth < 28) { i.Width = i.Height = 20; i.Margin = new Thickness(2.5, 0, 12.5, 0); } RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); sp.Children.Add(i);
                    var n = Kolo.T(o.T, 15); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(new Przewijany(n, o.Dalej ? Szw - 80 : Szw - 62) { VerticalAlignment = VerticalAlignment.Center }); if (o.Dalej) { var s = Kolo.T("›", 19, FontWeights.Bold, Kolo.Mieta); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(7, 0, 0, 3); sp.Children.Add(s); } b.Content = sp; System.Windows.Automation.AutomationProperties.SetName(b, o.T); return b;
                }
                foreach (var (t, op) in grupy)
                {
                    if (t == "") y += 6; else { var n = NapisOkna(t, 15, true, Kolo.Szary, 0); var ik = t == Tr("Plik") || t == Tr("Inne programy") ? null : IkonaZNazwy(t); if (ik != null) { var im = new Image { Source = ik, Width = 20, Height = 20 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Canvas.SetLeft(im, 18); Canvas.SetTop(im, y + 10); lista.Children.Add(im); } Canvas.SetLeft(n, ik != null ? 46 : 18); Canvas.SetTop(n, y + 9); lista.Children.Add(n); y += 36; }
                    for (int i = 0; i < op.Count; i++) { var b = Wiersz1(op[i]); Canvas.SetLeft(b, 12 + i % Kol * (Szw + 10)); Canvas.SetTop(b, y + i / Kol * RzW + 2); lista.Children.Add(b); pierwszy = pierwszy ?? b; } y += (op.Count + Kol - 1) / Kol * RzW;
                }
                if (droga1.Count == 0 && (spis == null || spis.Count == 0)) { var n = NapisOkna(Tr(gotowe ? "Inne programy nic tu nie dodają" : "Sprawdzam, co dodają inne programy…"), 17, false, Kolo.Szary, 0); Canvas.SetLeft(n, 18); Canvas.SetTop(n, y + 10); lista.Children.Add(n); }
                var sv = new ScrollViewer { Width = W - 60, Height = wid, Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; sv.ScrollChanged += (s, e) => { if (droga1.Count == 0) przewin = sv.VerticalOffset; }; if (droga1.Count == 0 && przewin > 0) { double na = przewin; sv.Loaded += (s, e) => sv.ScrollToVerticalOffset(na); } Na(sv, 30, gora);
                var wroc = Przycisk(Tr("Wróć"), 18, () => { if (droga1.Count > 0) { droga1.Pop(); Rysuj1(); } else ZamknijNakladke(); }, true); wroc.Height = 48; wroc.MinWidth = 116; Na(wroc, 42, H - 72, true); if (wysL > wid + 1) { var wy = Przycisk(Tr("Wyżej"), 18, () => sv.ScrollToVerticalOffset(sv.VerticalOffset - wid * 0.8), false); var ni = Przycisk(Tr("Niżej"), 18, () => sv.ScrollToVerticalOffset(sv.VerticalOffset + wid * 0.8), false); foreach (var b in new[] { wy, ni }) { b.Height = 48; b.MinWidth = 116; } Na(ni, 42, H - 72); Na(wy, 172, H - 72); void St() { ni.Czynny(sv.VerticalOffset < sv.ScrollableHeight - 1); wy.Czynny(sv.VerticalOffset > 1); } sv.ScrollChanged += (s, e) => St(); }
                NaSrodek(kap, W, H); (pierwszy ?? wroc).Focus();
            }
        }
        // program, o którym mówi opcja, jeśli jest na tym komputerze: jego własna ikona (najdłuższa pasująca nazwa)
        ImageSource IkonaZNazwy(string t) => Wszystko.Where(r => r.Program && r.Ikona != null && r.Nazwa.Length > 3 && (" " + t).IndexOf(" " + Krotka(r.Nazwa), StringComparison.CurrentCultureIgnoreCase) >= 0).OrderByDescending(r => r.Nazwa.Length).FirstOrDefault()?.Ikona;
        static readonly (string s, string rys)[] _znaki1 = { ("sejf|zaszyfruj|encrypt|vault", "p-klodka"), ("skanuj|scan |defender|wirus|virus", "p-tarcza"), ("wirtualn|zamontuj|mount|virtual", "dysk"), ("archiw|rozpakuj|wypakuj|kompresuj|archive|extract|compress", "o-paczka"), ("udostępnij|wyślij|share|send", "o-przenies-do"), ("zgodności|compatib|wersj|version", "u-odnowa"), ("usuń|delete|uninstall|odinstaluj", "o-zdejmij"), ("przypnij|pin to", "przypiete"), ("drukuj|print", "p-drukarka"), ("odtw|play", "muz-graj") };
        static bool OtworzZa(string t) => t.StartsWith("Otwórz za pomocą", StringComparison.CurrentCultureIgnoreCase) || t.StartsWith("Open with", StringComparison.OrdinalIgnoreCase);
        static bool WyslijDo(string t) => t.StartsWith("Wyślij do", StringComparison.CurrentCultureIgnoreCase) || t.StartsWith("Send to", StringComparison.OrdinalIgnoreCase);
        static string Przed(string t) { int i = t.IndexOf(": ", StringComparison.Ordinal); return i > 1 && i < 30 ? t.Substring(0, i) : ""; }
        static ImageSource ObrazekMenu(MenuWindows.Pozycja x) { if (string.IsNullOrEmpty(x.O)) return null; var d = Convert.FromBase64String(x.O); if (x.B < 1 || d.Length != x.B * x.B * 4) return null; var b = BitmapSource.Create(x.B, x.B, 96, 96, PixelFormats.Pbgra32, null, d, x.B * 4); b.Freeze(); return b; }
    }
}
