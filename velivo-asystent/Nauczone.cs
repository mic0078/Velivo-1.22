using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 🧠 moje polecenia (właściciel 2026-12-22: „ma się uczyć moich komend i zapytać, co ma zrobić - inteligentnie”):
    // nieznane krótkie polecenie → „Co mam zrobić?” → odpowiedź zwykłym poleceniem → wykonuje i zapamiętuje: Twoje słowa (dopasowanie po brzmieniu -
    // ten sam silnik co tytuły filmów, Velivo.Dopasowanie) i Twój głos (nagranie, porównanie jak słowo „Velivo”); każde kolejne użycie douczy nagranie.
    // Plik moje-polecenia.json + moje-N.bin w folderze Asystenta; lista i usuwanie w Ustawieniach.
    partial class App
    {
        sealed class Moje { public string Fraza { get; set; } public string Polecenie { get; set; } public int Id { get; set; } }
        static string PlikMoich => Path.Combine(Mowa.Folder, "moje-polecenia.json");
        List<Moje> moje;
        readonly Dictionary<int, Wzor> mojeGlos = new Dictionary<int, Wzor>();
        (string fraza, float[][] cechy)? uczenie;   // czeka na odpowiedź „Co mam zrobić?”
        bool nieznane;   // Wykonaj nie rozpoznał polecenia (ustawiane na końcu Wykonaj)

        List<Moje> Moich()
        {
            if (moje != null) return moje;
            try { moje = File.Exists(PlikMoich) ? new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<Moje>>(File.ReadAllText(PlikMoich)) : null; } catch (Exception ex) { Mowa.Dziennik("moje polecenia: " + ex.Message); }
            moje = moje ?? new List<Moje>();
            foreach (var m in moje) { var w = new Wzor("moje-" + m.Id + ".bin", 1); w.Wczytaj(); mojeGlos[m.Id] = w; }
            return moje;
        }

        void ZapiszMoje() { try { Directory.CreateDirectory(Mowa.Folder); File.WriteAllText(PlikMoich, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(moje)); } catch (Exception ex) { Mowa.Dziennik("moje polecenia: " + ex.Message); } }

        // zamiana moich słów na polecenie: najpierw słowa (≥ 0,85 podobieństwa, ten sam kierunek: zamknij ≠ otwórz), potem głos (nagranie w progu słowa „Velivo” / poleceń)
        string MojePolecenie(string tekst, float[][] cechy)
        {
            var l = Moich(); if (l.Count == 0) return null;
            var q = Velivo.Dopasowanie.Norm(tekst ?? "");
            Moje naj = null; double ps = 0;
            if (q.Length > 0) foreach (var m in l) { var p = Velivo.Dopasowanie.Podobne(q, Velivo.Dopasowanie.Norm(m.Fraza)); if (p > ps) { ps = p; naj = m; } }
            if (naj != null && (ps == 1 || ps >= 0.85 && Vox.Kierunek(q) == Vox.Kierunek(naj.Fraza) && Math.Abs(q.Split(' ').Length - naj.Fraza.Split(' ').Length) <= 1)) { if (cechy != null) mojeGlos[naj.Id].Dodaj(cechy); Mowa.Dziennik("moje: „" + tekst + "” = „" + naj.Fraza + "” (" + ps.ToString("0.00") + ") → " + naj.Polecenie); return naj.Polecenie; }
            if (cechy == null || Dyktuje) return null;   // dyktowanie daje pewny tekst - podobieństwo głosu tylko przy słuchaniu na komputerze
            double prog = ProgGlosu(); if (prog <= 0) return null;
            naj = null; double dn = double.MaxValue;
            foreach (var m in l) { var d = mojeGlos[m.Id].Odleglosc(cechy); if (d < dn) { dn = d; naj = m; } }
            if (naj == null || dn > prog) return null;
            mojeGlos[naj.Id].Dodaj(cechy); Mowa.Dziennik("moje (głos): " + dn.ToString("0.00") + " / " + prog.ToString("0.00") + " → " + naj.Polecenie);
            return naj.Polecenie;
        }

        // próg dla nagrań moich poleceń: z Twoich nauczonych wzorów (mediana) - ta sama skala co słowo „Velivo”
        static double ProgGlosu()
        {
            var p = new List<double>(); if (Slowo.Velivo.Gotowe) p.Add(Slowo.Velivo.Prog);
            foreach (var w in Slowo.Polecenia.Values) if (w.Gotowe) p.Add(w.Prog);
            if (p.Count == 0) return 0; p.Sort(); return p[p.Count / 2];
        }

        void UczPolecenia(string fraza, float[][] cechy, string pytanie = null)
        {
            uczenie = (fraza, cechy); Otworz();
            Zapytaj(string.Format(pytanie ?? T("Nie znam polecenia „{0}”. Co mam zrobić? Powiedz zwykłe polecenie, na przykład: cukier, film, poczta – zapamiętam je."), fraza), "naucz");
        }

        // odpowiedź na „Co mam zrobić?”: wykonuje ją jak zwykłe polecenie, a gdy zrozumiał - zapamiętuje
        void NauczOdpowiedz(string t, string pelny)
        {
            var u = uczenie; if (u == null) return;
            if (string.IsNullOrWhiteSpace(t) && string.IsNullOrWhiteSpace(pelny)) { uczenie = null; Dymek(T("Nie usłyszałem odpowiedzi – powiedz polecenie jeszcze raz."), false, true); return; }
            Wykonaj(t, pelny);   // uczenie jeszcze ustawione - niezrozumiała odpowiedź nie pyta drugi raz w kółko
            uczenie = null;
            if (nieznane) return;   // odpowiedź też niezrozumiała - nic nie zapamiętuje
            var pol = string.IsNullOrWhiteSpace(pelny) ? t : pelny;
            Zapamietaj(u.Value.fraza, pol, u.Value.cechy);
            Dymek(string.Format(T("✓ Zapamiętałem: „{0}” znaczy „{1}”."), u.Value.fraza, pol), false, true);
        }

        // zdanie na stałe do moich poleceń; AI Velivo Vox uczy się go od razu w tle - potem rozumie też podobne
        void Zapamietaj(string fraza, string pol, float[][] cechy)
        {
            var l = Moich(); var id = l.Count == 0 ? 1 : l.Max(x => x.Id) + 1;
            l.RemoveAll(x => Velivo.Dopasowanie.Norm(x.Fraza) == Velivo.Dopasowanie.Norm(fraza));   // ta sama fraza - nowe znaczenie zastępuje stare
            l.Add(new Moje { Fraza = fraza, Polecenie = pol, Id = id }); ZapiszMoje();
            var w = new Wzor("moje-" + id + ".bin", 1); if (cechy != null) w.Dodaj(cechy); mojeGlos[id] = w;
            NauczVox();
        }

        void NauczVox()
        {
            var l = Moich().Select(m => (m.Fraza, m.Polecenie)).ToList();
            System.Threading.Tasks.Task.Run(() => { try { Mowa.Dziennik("vox: nauka " + Vox.Naucz(l)); } catch (Exception ex) { Mowa.Dziennik("vox: " + ex.Message); } });
        }

        // ⚙ lista moich poleceń: klik = usuń (z pytaniem tak / nie), Esc zamyka
        void MojePolecenia()
        {
            var o = new Window { Title = T("🧠 Moje polecenia"), Owner = win, Width = 1024, Height = 576, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Velivo.VelivoTlo.Tlo(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 19 };
            var sp = new StackPanel { Margin = new Thickness(28, 20, 28, 20) };
            sp.Children.Add(new TextBlock { Text = T("🧠 Moje polecenia"), FontSize = 26, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = T("Asystent nauczył się ich od Ciebie: gdy nie zna polecenia, pyta, co ma zrobić, i zapamiętuje. Kliknij polecenie, aby je usunąć."), TextWrapping = TextWrapping.Wrap, FontSize = 16, Opacity = 0.85, Margin = new Thickness(0, 6, 0, 12) });
            var lista = new StackPanel();
            foreach (var m in Moich().ToList())
            {
                var x = m; var b = Szeroki("🗑  „" + x.Fraza + "”  →  " + x.Polecenie, () =>
                {
                    if (MessageBox.Show(o, string.Format(T("Usunąć polecenie „{0}”?"), x.Fraza), "Velivo Asystent", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    moje.Remove(x); ZapiszMoje(); NauczVox(); if (mojeGlos.TryGetValue(x.Id, out var w)) { w.Zapomnij(); mojeGlos.Remove(x.Id); }
                    o.Close(); MojePolecenia();
                });
                b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(18, 0, 18, 0); b.Height = 46; b.Margin = new Thickness(0, 0, 0, 6); lista.Children.Add(b);
            }
            if (lista.Children.Count == 0) lista.Children.Add(new TextBlock { Text = T("Jeszcze nic – powiedz „Velivo” i polecenie, którego Asystent nie zna."), FontSize = 18, Opacity = 0.8 });
            sp.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            o.Content = sp; o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            o.ShowDialog();
        }
    }
}
