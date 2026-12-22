using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 🎙 nauka Twojego głosu bez klikania: Asystent mówi „Powiedz: cukier”, Ty powtarzasz, sam przechodzi dalej; przerwaną naukę zaczyna od miejsca, w którym stanęła
    partial class App
    {
        bool uczySie; int nieznaneProb;

        void NaukaGlosu(bool velivoOdNowa, Sluch.Zdanie jedno = null)
        {
            if (uczySie) return; Glos.Stop(); Mowa.Stop(); pytanie = null;
            var vel = new List<float[][]>(); bool velivo = jedno == null && (velivoOdNowa || !Slowo.Gotowe);
            var zd = jedno != null ? new List<Sluch.Zdanie> { jedno } : velivoOdNowa ? new List<Sluch.Zdanie>() : Sluch.Zdania.Where(z => z.Wz.Wzory.Count == 0).ToList();
            int razem = (velivo ? 5 : 0) + zd.Count, zrob = 0; if (razem == 0) { Dymek(T("Znam już wszystkie zdania. Nowe dodasz w Ustawieniach."), false, true); return; }
            var o = new Window { Title = T("Nauka Twojego głosu"), Owner = win, Width = 1024, Height = 576, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
            var sp = new StackPanel { Margin = new Thickness(36, 28, 36, 20) };
            sp.Children.Add(new TextBlock { Text = T("Mów tak, jak mówisz na co dzień. Powtarzaj po mnie – sam przechodzę dalej."), FontSize = 20, Opacity = 0.9, TextWrapping = TextWrapping.Wrap });
            var slowo = new TextBlock { FontSize = 60, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 60, 0, 16), MinHeight = 90 };
            var stan = new TextBlock { FontSize = 24, TextAlignment = TextAlignment.Center, Foreground = Velivo.VelivoTlo.K(0xFF, 0x2E, 0xD3, 0xC6) };
            var ile = new TextBlock { FontSize = 18, TextAlignment = TextAlignment.Center, Opacity = 0.8, Margin = new Thickness(0, 8, 0, 40) };
            sp.Children.Add(slowo); sp.Children.Add(stan); sp.Children.Add(ile);
            var rzad = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; sp.Children.Add(rzad);
            bool koniec = false; int krok = 0; string Teraz() => velivo && vel.Count < 5 ? "Velivo" : zd.Count > 0 ? zd[0].Tekst : null;

            async void Dalej()
            {
                try
                {
                    int moj = ++krok; Mowa.Stop(); var t = Teraz();
                    if (t == null) { o.Close(); Dymek(T("Gotowe. Znam teraz tyle zdań: ") + Sluch.Znane + ". " + T("Powiedz „Velivo”, a potem polecenie."), false, true); return; }
                    slowo.Text = "„" + t + "”"; stan.Text = T("Posłuchaj…"); ile.Text = (zrob + 1) + " / " + razem;
                    Powiedz(velivo && vel.Count > 0 && vel.Count < 5 ? T("Jeszcze raz: ") + t : T("Powiedz: ") + t);
                    await System.Threading.Tasks.Task.Delay(400); for (int i = 0; i < 80 && Mowi && moj == krok; i++) await System.Threading.Tasks.Task.Delay(100);
                    await System.Threading.Tasks.Task.Delay(250); if (koniec || moj != krok) return;   // własny głos nie trafia do nagrania
                    stan.Text = "🎤 " + T("Teraz Ty"); System.Media.SystemSounds.Asterisk.Play(); await System.Threading.Tasks.Task.Delay(350); if (koniec || moj != krok) return; Mowa.Ucz();
                }
                catch (Exception ex) { Mowa.Dziennik("nauka głosu: " + ex.Message); }
            }
            void Pomin() { if (velivo && vel.Count < 5) return; if (zd.Count > 0) zd.RemoveAt(0); zrob++; Dalej(); }
            Action<float[][]> h = c => Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (koniec) return; int moj = krok;
                if (c == null) { stan.Text = T("Nie złapałem – jeszcze raz."); await System.Threading.Tasks.Task.Delay(700); if (moj == krok) Dalej(); return; }
                if (velivo && vel.Count < 5) { vel.Add(c); if (vel.Count == 5) { Slowo.Naucz(vel); Mowa.UstawWTle(true); } }
                else { if (jedno != null) jedno.Wz.Zapomnij(); zd[0].Wz.Dodaj(c); zd.RemoveAt(0); }
                zrob++; stan.Text = "✓"; await System.Threading.Tasks.Task.Delay(350); if (moj == krok && !koniec) Dalej();
            }));
            var pom = Szeroki(T("Pomiń to (Spacja)"), Pomin); var kon = Szeroki(T("Skończ – resztę później (Esc)"), () => o.Close()); pom.Margin = new Thickness(0, 0, 10, 0); pom.FontSize = kon.FontSize = 18; rzad.Children.Add(pom); rzad.Children.Add(kon);
            o.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; o.Close(); } else if (e.Key == Key.Space) { e.Handled = true; Pomin(); } };
            Mowa.Nagranie += h; uczySie = true;
            o.Closed += (s, e) => { koniec = true; krok++; Mowa.Nagranie -= h; uczySie = false; Mowa.Stop(); Glos.Stop(); PokazStan(); };
            o.ContentRendered += (s, e) => Dalej();
            o.Content = sp; o.Show();
        }

        // głos był, ale to zdanie jest nowe: najpierw prosi o powtórzenie, potem o jednorazowe wpisanie - i od tej pory je słyszy
        void Nieznane(float[][] c)
        {
            bool cicho = odSlowa; odSlowa = false;
            if (cicho && !Mowa.SlowoBliskie) { Mowa.SlowoPomylka(); return; }   // rozmowa w pokoju, nie polecenie
            Otworz();
            if (Sluch.Znane == 0) { NaukaGlosu(false); return; }
            if (++nieznaneProb == 1) { Dymek(T("Nie znam tych słów. Powiedz jeszcze raz."), false, true); SluchajPo(pytanie, 15); return; }
            nieznaneProb = 0; NapiszZdanie(c);
        }

        void NapiszZdanie(float[][] c, string slyszal = null, double odl = 0)
        {
            var o = new Window { Title = T("Nowe zdanie"), Owner = win, Width = 960, Height = 540, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
            var sp = new StackPanel { Margin = new Thickness(32, 26, 32, 20) };
            sp.Children.Add(new TextBlock { Text = T("Co powiedziałeś?"), FontSize = 30, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = T("Napisz to jeden raz. Zapamiętam Twój głos i następnym razem zrozumiem od razu."), FontSize = 18, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) });
            void Zapisz(string t) { if (string.IsNullOrWhiteSpace(t)) return; o.Close(); var z = Sluch.Dodaj(Klawiatura.Popraw(t), c); if (z == null) return;
                if (z.Tekst == slyszal) { UczPolecenia(slyszal, T("Przepraszam. Co miałem zrobić, gdy mówisz: „{0}”?")); return; }   // usłyszał dobrze, zrobił co innego - uczy się znaczenia
                if (slyszal != null) Nauka.Poprawione(slyszal, z.Tekst, odl); else Nauka.Nowe(z.Tekst);
                Dymek(T("✓ Zapamiętałem: ") + z.Tekst, false, false); Wykonaj(z.Tekst); }
            var pole = new TextBox { FontSize = 26, Padding = new Thickness(12, 8, 12, 8), Background = Velivo.VelivoTlo.K(0xFF, 0x22, 0x26, 0x34), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.K(0xFF, 0x7C, 0x5C, 0xFF), Margin = new Thickness(0, 0, 0, 12) };
            pole.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Zapisz(pole.Text); } };
            sp.Children.Add(pole);
            var ok = Szeroki("✓  " + T("Zapamiętaj i zrób (Enter)"), () => Zapisz(pole.Text)); ok.FontSize = 20; sp.Children.Add(ok);
            var bl = Sluch.Najblizsze(c).Take(3).ToList();
            if (bl.Count > 0) sp.Children.Add(new TextBlock { Text = T("Albo kliknij, jeśli to było:"), FontSize = 18, Margin = new Thickness(0, 6, 0, 6) });
            foreach (var x in bl) { var z = x.z; var b = Szeroki("„" + z.Tekst + "”", () => Zapisz(z.Tekst)); b.FontSize = 18; b.Height = 44; b.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(b); }
            o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.Closed += (s, e) => uczySie = false; uczySie = true;
            o.Content = sp; o.Loaded += (s, e) => pole.Focus(); Powiedz(slyszal != null ? string.Format(T("Przepraszam. Usłyszałem: {0}. Co powiedziałeś?"), slyszal) : T("Nie znam tego jeszcze. Napisz to raz, a zapamiętam.")); o.Show();
        }

        // ⚙ 🧠 czego Vox nauczył się z używania: trafność z ostatnich zdań, najczęstsze, pomyłki; „Zapomnij” - tylko historia, nagrania zdań zostają
        void MojaNauka()
        {
            var n = Nauka.Podsumowanie(); int razem = n.dobrze + n.zle + n.nieznane;
            var o = new Window { Title = T("Moja nauka"), Owner = win, Width = 960, Height = 540, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
            var sp = new StackPanel { Margin = new Thickness(32, 24, 32, 20) };
            void Tx(string t, double r, double gora = 0) => sp.Children.Add(new TextBlock { Text = t, FontSize = r, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, gora, 0, 0) });
            Tx("🧠 " + T("Moja nauka"), 28); Tx(T("Uczę się z poleceń, których nie poprawiłeś. Gdy się pomylę, powiedz: źle."), 18, 2);
            Tx(razem == 0 ? T("Jeszcze nic – zacznij mówić, a zobaczysz tu postęp.") : string.Format(T("Ostatnie {0} zdań: dobrze {1}, poprawione {2}, nieznane {3}."), razem, n.dobrze, n.zle, n.nieznane), 22, 18);
            Tx(string.Format(T("Znam Twoim głosem {0} zdań, z tego {1} dopisanych przez Ciebie."), Sluch.Znane, Sluch.Zdania.Count(z => z.Moje)), 20, 8);
            var kl = Klawiatura.Teraz; if (kl.Slowa.Count + kl.Poprawki.Count > 0) Tx(string.Format(T("Z klawiatury Velivo znam {0} Twoich słów i {1} poprawek."), kl.Slowa.Count, kl.Poprawki.Count), 20, 8);
            if (n.czeste.Count > 0) Tx(T("Najczęściej mówisz: ") + string.Join(", ", n.czeste.Select(x => x.z + " (" + x.n + ")")) + ".", 20, 14);
            if (n.pomylki.Count > 0) Tx(T("Myliłem: ") + string.Join(", ", n.pomylki.Select(x => "„" + x.slyszal + "” – „" + x.mialo + "”")) + ". " + T("Teraz sprawdzam je dokładniej."), 20, 14);
            Tx(T("Wszystko jest zaszyfrowane i zostaje na tym komputerze."), 16, 18);
            var b = Szeroki("🗑  " + T("Zapomnij historię"), () => { if (MessageBox.Show(o, T("Usunąć historię nauki? Nagrane zdania zostaną."), "Velivo Asystent", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return; Nauka.Zapomnij(); o.Close(); }); b.Margin = new Thickness(0, 18, 0, 0); b.FontSize = 18; sp.Children.Add(b);
            o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.Content = sp; o.ShowDialog();
        }

        // ⚙ co Asystent słyszy: ✓ zna Twój głos, ○ jeszcze nie; kliknięcie = nagraj od nowa; na dole własne zdanie, np. „włącz kanał polsat”
        void ListaZdan()
        {
            var o = new Window { Title = T("Zdania, które słyszę"), Owner = win, Width = 1120, Height = 630, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI") };
            var d = new DockPanel { Margin = new Thickness(26, 18, 26, 18) };
            var gora = new StackPanel(); DockPanel.SetDock(gora, Dock.Top); d.Children.Add(gora);
            gora.Children.Add(new TextBlock { Text = T("Zdania, które słyszę") + "  –  " + Sluch.Znane + " / " + Sluch.Zdania.Count, FontSize = 26, FontWeight = FontWeights.SemiBold });
            gora.Children.Add(new TextBlock { Text = T("✓ znam Twój głos   ○ jeszcze nie. Kliknij zdanie, aby nagrać je od nowa."), FontSize = 16, Opacity = 0.85, Margin = new Thickness(0, 2, 0, 12) });
            var dol = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom); d.Children.Add(dol);
            var pole = new TextBox { FontSize = 20, Padding = new Thickness(10, 8, 10, 8), Background = Velivo.VelivoTlo.K(0xFF, 0x22, 0x26, 0x34), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Velivo.VelivoTlo.K(0xFF, 0x7C, 0x5C, 0xFF), ToolTip = T("Własne zdanie, na przykład: włącz kanał polsat") };
            void Dodaj() { var z = Sluch.Dodaj(pole.Text, null); if (z == null) return; o.Close(); NaukaGlosu(false, z); }
            var dod = Szeroki("➕  " + T("Dodaj zdanie i nagraj"), Dodaj); dod.Width = 300; dod.Margin = new Thickness(12, 0, 0, 0); dod.FontSize = 18; DockPanel.SetDock(dod, Dock.Right); dol.Children.Add(dod);
            pole.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Dodaj(); } }; dol.Children.Add(pole);
            var siatka = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
            foreach (var x in Sluch.Zdania)
            {
                var z = x; var b = Szeroki("", () => { o.Close(); NaukaGlosu(false, z); }); b.Height = 44; b.FontSize = 16; b.Margin = new Thickness(0, 0, 8, 8); b.ToolTip = z.Tekst;
                b.Content = new TextBlock { Text = (z.Wz.Wzory.Count > 0 ? "✓ " : "○ ") + z.Tekst, TextTrimming = TextTrimming.CharacterEllipsis };
                if (!z.Moje) { siatka.Children.Add(b); continue; }
                var w = new DockPanel(); var us = Szeroki("🗑", () => { Sluch.Usun(z); o.Close(); ListaZdan(); }); us.Width = 44; us.Height = 44; us.Margin = new Thickness(0, 0, 8, 8); us.ToolTip = T("Usuń to zdanie"); b.Margin = new Thickness(0, 0, 4, 8); DockPanel.SetDock(us, Dock.Right); w.Children.Add(us); w.Children.Add(b); siatka.Children.Add(w);
            }
            d.Children.Add(new ScrollViewer { Content = siatka, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.Content = d; o.ShowDialog();
        }
    }
}
