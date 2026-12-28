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
        static readonly string[] _podstawy = { "Otwórz", "Kopiuj", "Wytnij", "Wklej tutaj", "Kopiuj do…", "Przenieś do…", "Zmień nazwę", "Rozpakuj", "Spakuj", "Do kosza" };
        // czasowniki Windows: obrazek i to, że należą do pliku, a nie do innego programu
        static readonly Dictionary<string, string> _windows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["runas"] = "bezpieczenstwo", ["runasuser"] = "p-konto", ["copyaspath"] = "o-kopiuj", ["properties"] = "o-info", ["pintohomefile"] = "o-gwiazda", ["edit"] = "o-olowek", ["print"] = "p-drukarka", ["previousversions"] = "u-odnowa", ["Windows.ModernShare"] = "o-przenies-do", ["extract"] = "o-paczka" };
        static readonly HashSet<string> _swoje = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "opencontaining" };   // „Gdzie leży”

        void WiecejOpcji(List<string> l, string nazwa, List<(string t, Action a)> czynnosci, string cel)
        {
            Process pr = null; List<MenuWindows.Pozycja> spis = null; bool gotowe = false, zamkniete = false; var droga1 = new Stack<(string t, List<Opcja> l)>(); double przewin = 0;
            Dzwiek.Graj("menu"); Nakladka(); poZamknieciu = () => { zamkniete = true; if (pr != null) MenuWindows.Koniec(pr); }; Rysuj1();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Process p = null; List<MenuWindows.Pozycja> x = null; try { p = MenuWindows.Pytaj(l, out x); } catch (Exception ex) { Dziennik.Blad(ex, "menu Windows"); }
                Dispatcher.BeginInvoke(new Action(() => { if (zamkniete) { if (p != null) MenuWindows.Koniec(p); return; } pr = p; spis = p == null ? null : x; gotowe = true; Rysuj1(); }));
            });
            void Zrob(Action a) { ZamknijNakladke(); a(); }
            Opcja O(MenuWindows.Pozycja x, string t = null) => new Opcja { T = t ?? x.T, Obraz = ObrazekMenu(x) ?? (x.C != null && _windows.ContainsKey(x.C) ? null : IkonaZNazwy(x.T)), Rys = x.C != null && _windows.TryGetValue(x.C, out var r) ? r : x.P != null && OtworzZa(x.T) ? "programy" : x.P != null && WyslijDo(x.T) ? "o-kopiuj-do" : _znaki1.FirstOrDefault(z => z.s.Split('|').Any(q => x.T.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).rys ?? "o-wiecej", Dalej = x.P != null, A = () => { if (x.P != null) { droga1.Push((x.T, x.P.Select(q => O(q)).ToList())); przewin = 0; Rysuj1(); return; } var te = pr; pr = null; ZamknijNakladke(); MenuWindows.Wykonaj(te, x.Id); } };   // wybranego procesu zamknięcie okna już nie kończy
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
                const double W = 980, Hn = 940, RzW = 70; var kule = droga1.Count > 0 ? new List<(string t, Action a)>() : _podstawy.Select(n => czynnosci.FirstOrDefault(c => c.t == Tr(n))).Where(c => c.a != null).ToList(); var grupy = (droga1.Count > 0 ? new List<(string t, List<Opcja> l)> { ("", droga1.Peek().l) } : Grupy()).Where(g => g.l.Count > 0).ToList();
                double wysL = grupy.Sum(g => (g.t == "" ? 6 : 44) + (g.l.Count + 1) / 2 * RzW) + (!gotowe || spis == null || spis.Count == 0 ? 44 : 0), gora = kule.Count > 0 ? 218 : 104, naj = Hn - gora - 96, H = gora + Math.Min(naj, wysL) + 96, wid = Math.Min(naj, wysL);
                nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H)); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double x, double y, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
                var ty = NapisOkna(droga1.Count > 0 ? droga1.Peek().t : Tr("Więcej opcji"), 33, true, Kolo.Mieta, 0); ty.TextWrapping = TextWrapping.NoWrap; ty.Measure(new Size(620, 100)); Na(new Przewijany(ty, 620), 42, 28); double za = Math.Min(620, ty.DesiredSize.Width) + 60; Na(new Przewijany(NapisOkna(nazwa, 18, false, Kolo.Szary, 0), W - za - 110), za, 44); var zam = ZamknijOkno(); Na(zam, 36, 28, true);
                Button pierwszy = null; if (kule.Count > 0)
                {
                    double kol = (W - 60) / Math.Max(8, kule.Count), x0 = 30 + (W - 60 - kol * kule.Count) / 2, d = 74; for (int i = 0; i < kule.Count; i++) { var (t, a) = kule[i]; bool kosz = t == Tr("Do kosza"); var k = new Kolo(d, Kolo.TloProgram, kosz ? Kolo.B(0xFFFF8F6B) : Kolo.Linia); k.Sama(Kolo.Rysunek(kosz ? RysunekKosza : Obrazki(new List<(string, Action)> { (t, a) })[0]), t, d * 0.58); k.Click += (s, e) => Zrob(a); double xs = x0 + (i + 0.5) * kol; k.Postaw(c, new Point(xs, 104 + d / 2)); pierwszy = pierwszy ?? k; var n = Kolo.T(t, 15); n.TextWrapping = TextWrapping.NoWrap; var p = new Przewijany(n, kol - 8) { IsHitTestVisible = false }; p.Measure(new Size(kol - 8, 40)); Na(p, xs - p.DesiredSize.Width / 2, 104 + d + 7); }
                }
                var lista = new Canvas { Width = W - 60, Height = wysL }; double y = 0; Button Wiersz1(Opcja o)
                {
                    var b = Przycisk("", 18, o.A, false); b.Width = 440; b.Height = 58; b.Padding = new Thickness(14, 0, 18, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; var sp = new StackPanel { Orientation = Orientation.Horizontal, Width = 404 }; var i = new Image { Source = o.Obraz ?? Kolo.Rysunek(o.Rys), Width = 36, Height = 36, Margin = new Thickness(0, 0, 14, 0) }; if (o.Obraz is BitmapSource z && z.PixelWidth < 28) { i.Width = i.Height = 26; i.Margin = new Thickness(5, 0, 19, 0); } RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); sp.Children.Add(i);
                    var n = Kolo.T(o.T, 18); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(new Przewijany(n, o.Dalej ? 322 : 350) { VerticalAlignment = VerticalAlignment.Center }); if (o.Dalej) { var s = Kolo.T("›", 24, FontWeights.Bold, Kolo.Mieta); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(10, 0, 0, 4); sp.Children.Add(s); } b.Content = sp; System.Windows.Automation.AutomationProperties.SetName(b, o.T); return b;
                }
                foreach (var (t, op) in grupy)
                {
                    if (t == "") y += 6; else { var n = NapisOkna(t, 18, true, Kolo.Szary, 0); var ik = t == Tr("Plik") || t == Tr("Inne programy") ? null : IkonaZNazwy(t); if (ik != null) { var im = new Image { Source = ik, Width = 26, Height = 26 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Canvas.SetLeft(im, 18); Canvas.SetTop(im, y + 10); lista.Children.Add(im); } Canvas.SetLeft(n, ik != null ? 54 : 18); Canvas.SetTop(n, y + 10); lista.Children.Add(n); y += 44; }
                    for (int i = 0; i < op.Count; i++) { var b = Wiersz1(op[i]); Canvas.SetLeft(b, 12 + i % 2 * 454); Canvas.SetTop(b, y + i / 2 * RzW + 2); lista.Children.Add(b); pierwszy = pierwszy ?? b; } y += (op.Count + 1) / 2 * RzW;
                }
                if (droga1.Count == 0 && (!gotowe || spis == null || spis.Count == 0)) { var n = NapisOkna(Tr(gotowe ? "Inne programy nic tu nie dodają" : "Sprawdzam, co dodają inne programy…"), 17, false, Kolo.Szary, 0); Canvas.SetLeft(n, 18); Canvas.SetTop(n, y + 10); lista.Children.Add(n); }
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
