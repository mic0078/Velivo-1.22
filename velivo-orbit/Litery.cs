using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ⌨ litery do pisania kontrolerem: kółka w rzędach. Pisanie zostaje w polu, więc wyniki szukania pojawiają się na bieżąco; mysz też działa
    sealed partial class Okno
    {
        Border litery; TextBox literyPole, literyPo; readonly List<(Kolo k, Action a)> literyL = new List<(Kolo, Action)>(); int litera; double literyKasuj; bool padPisze;
        static readonly string[] _rzedy = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm-.", "ąćęłńóśźż" };

        void OtworzLitery(TextBox b)
        {
            ZamknijLitery(); literyPole = literyPo = b; b.Focus(); if (b.SelectionLength == 0) b.CaretIndex = b.Text.Length; double W = Ekran.ActualWidth, H = Ekran.ActualHeight, d = Math.Max(30, Math.Min(56, Math.Min((W - 60) / 10.9, H * 0.075))); var sp = new StackPanel();
            foreach (var rz in Velivo.Jezyk.En ? _rzedy.Take(4) : _rzedy) { var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; foreach (var z in rz) { var s = z.ToString(); Klawisz1(r, d, s, () => Dopisz(s)); } sp.Children.Add(r); }
            var o = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; void P(string t, Action a) { var x = new Kolo(d * 1.5, Kolo.TloMenu, Kolo.Linia) { Focusable = false, Margin = new Thickness(d * 0.14, 3, d * 0.14, 0) }; x.Sam(t, d * 0.3); int nr = literyL.Count; x.Click += (s, e) => { Zaznacz(nr); a(); }; literyL.Add((x, a)); o.Children.Add(x); }
            P(Tr("Odstęp"), () => Dopisz(" ")); P(Tr("Zetrzyj"), Zetrzyj); P(Tr("Gotowe"), GotoweLitery); sp.Children.Add(o);
            litery = new Border { CornerRadius = new CornerRadius(d * 0.9), BorderThickness = new Thickness(1), Padding = new Thickness(d * 0.3), Child = sp, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; Z(litery, Border.BackgroundProperty, "TloDymka"); Z(litery, Border.BorderBrushProperty, "Mieta");
            var g = (Grid)nakladka.Parent; Grid.SetRowSpan(litery, 3); Panel.SetZIndex(litery, 60); litery.Measure(new Size(W, H)); double sz = litery.DesiredSize.Width, wy = litery.DesiredSize.Height; var p = Gdzie(b, Ekran); double x0, y0;
            // przy szukaniu na dole zostaje miejsce na wyniki z lewej; gdzie indziej litery stoją pod polem albo nad nim
            if (b == szukaj) { x0 = W - sz - 20; y0 = H - Pasek.Wys - wy - 10; } else { x0 = p.X + p.Width / 2 - sz / 2; y0 = p.Bottom + 18; if (y0 + wy > H - 8) y0 = p.Top - 18 - wy >= 8 ? p.Top - 18 - wy : H - wy - 8; }
            litery.Margin = new Thickness(Math.Max(8, Math.Min(W - sz - 8, x0)), Math.Max(8, y0), 0, 0); g.Children.Add(litery); g.UpdateLayout(); UstawMiniatury(); Zaznacz(14);
        }
        void Klawisz1(Panel r, double d, string s, Action a) { var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Focusable = false, Margin = new Thickness(d * 0.04, d * 0.03, d * 0.04, d * 0.03) }; k.Content = Kolo.T(s, d * 0.44); System.Windows.Automation.AutomationProperties.SetName(k, s); int nr = literyL.Count; k.Click += (q, e) => { Zaznacz(nr); a(); }; literyL.Add((k, a)); r.Children.Add(k); }
        void ZamknijLitery() { if (litery == null) return; ((Grid)litery.Parent).Children.Remove(litery); litery = null; literyL.Clear(); literyPole = null; UstawMiniatury(); }
        void Zaznacz(int i) { if (litera < literyL.Count) { literyL[litera].k.BorderBrush = Kolo.Linia; literyL[litera].k.Tag = 1.0; } litera = i; literyL[i].k.BorderBrush = Kolo.Mieta; literyL[i].k.Tag = 4.0; }
        void PoLiterach(Vector v) { var c = Najblizszy(Gdzie(literyL[litera].k, litery), v, literyL.Where((x, i) => i != litera).Select(x => ((FrameworkElement)x.k, Gdzie(x.k, litery)))); if (c != null) Zaznacz(literyL.FindIndex(x => x.k == c)); }
        void LiteryPada(int nowe, double t, int teraz)
        {
            if (!literyPole.IsVisible) { ZamknijLitery(); return; }
            if ((nowe & Pad.A) != 0) literyL[litera].a(); else if ((nowe & Pad.B) != 0) ZamknijLitery(); else if ((nowe & Pad.Menu) != 0) GotoweLitery(); else if ((nowe & Pad.Y) != 0) Dopisz(" ");
            if ((teraz & Pad.X) == 0) literyKasuj = 0; else if (t >= literyKasuj) { literyKasuj = t + (literyKasuj == 0 ? 0.4 : 0.09); Zetrzyj(); }
        }
        // w nazwach pierwsza litera jest wielka; przy szukaniu wielkość nie ma znaczenia
        void Dopisz(string s)
        {
            var b = literyPole; if (b == null) return; int i = b.SelectionStart; var t = b.Text.Remove(i, b.SelectionLength); if (b.MaxLength > 0 && t.Length + s.Length > b.MaxLength) return; if (b != szukaj && b != szukajTu && i == 0) s = s.ToUpper();
            b.Text = t.Insert(i, s); b.CaretIndex = i + s.Length;
        }
        void Zetrzyj() { var b = literyPole; if (b == null) return; int i = b.SelectionStart, n = b.SelectionLength; if (n == 0) { if (i == 0) return; i--; n = 1; } b.Text = b.Text.Remove(i, n); b.CaretIndex = i; }
        // „Gotowe”: przy szukaniu przechodzi do pierwszego wyniku, w okienku robi to samo co Enter
        void GotoweLitery()
        {
            var b = literyPole; ZamknijLitery(); if (b == szukaj) { if (wyniki.Children.Count > 0) Skup((Button)wyniki.Children[0]); return; } if (b == szukajTu) { SkupPada(); return; }
            var zr = PresentationSource.FromVisual(b); if (zr == null) return; padPisze = true; try { b.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, zr, Environment.TickCount, Key.Enter) { RoutedEvent = PreviewKeyDownEvent }); } finally { padPisze = false; }
        }
    }
}
