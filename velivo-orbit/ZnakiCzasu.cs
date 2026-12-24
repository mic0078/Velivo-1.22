using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔔 co jest ustawione: nad godziną w Kosmosie ikona i czas, na listwie sama ikona obok godziny (właściciel 2026-12-24). Po jednym z rodzaju, najbliższy; alarm i przypomnienie najwyżej tydzień naprzód
    sealed partial class Okno
    {
        internal sealed class Ustawiony { internal string Rys, Tekst, Opis; internal int Ekran; internal DateTime Dzien; }
        internal static List<Ustawiony> Ustawione(DateTime t)
        {
            var l = new List<Ustawiony>(); string Kiedy(DateTime c) => c.Date == t.Date ? c.ToString("HH:mm") : c.ToString("ddd HH:mm", Ku);
            foreach (var (rodzaj, rys, nazwa, ekran) in new[] { ("minutnik", "z-minutnik", "Minutnik", ZMinutnik), ("alarm", "o-zegar", "Alarm", ZAlarmy), ("przypomnienie", "p-kalendarz", "Przypomnienie", ZKalendarz) })
            {
                var x = Budziki.Lista.Where(b => b.Rodzaj == rodzaj).Select(b => (b, n: b.Nastepny(t))).Where(p => p.n <= t.AddDays(7)).OrderBy(p => p.n).FirstOrDefault(); if (x.b == null) continue;
                var c = rodzaj == "przypomnienie" ? x.b.Chwila : x.n; var zo = TimeSpan.FromSeconds(Math.Ceiling((x.n - t).TotalSeconds));
                l.Add(new Ustawiony { Rys = rys, Ekran = ekran, Dzien = c.Date, Tekst = rodzaj != "minutnik" ? Kiedy(c) : zo.TotalHours >= 1 ? (int)zo.TotalHours + zo.ToString(@"\:mm\:ss") : zo.ToString(@"mm\:ss"), Opis = (x.b.Nazwa != "" ? x.b.Nazwa : Tr(nazwa)) + ": " + (rodzaj == "minutnik" ? Tr("koniec o ") + c.ToString("HH:mm") : Kiedy(c)) });
            }
            return l;
        }

        StackPanel znaki; string znakiJakie = "";
        FrameworkElement ZnakiNadZegarem(double srednica) { znaki = new StackPanel { Orientation = Orientation.Horizontal, Tag = srednica }; znakiJakie = ""; OdswiezZnaki(); return new Viewbox { Child = znaki, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center }; }
        // co sekundę zmienia się tylko napis; przyciski powstają od nowa dopiero, gdy przybędzie albo ubędzie rodzaj
        void OdswiezZnaki()
        {
            if (znaki == null) return; var l = Ustawione(DateTime.Now); var jakie = string.Join("|", l.Select(x => x.Rys));
            if (jakie != znakiJakie)
            {
                znakiJakie = jakie; znaki.Children.Clear(); double p = Math.Max(13, (double)znaki.Tag * 0.032);
                foreach (var x in l)
                {
                    var s = new StackPanel { Orientation = Orientation.Horizontal }; s.Children.Add(new Image { Source = Kolo.Rysunek(x.Rys), Width = p * 1.4, Height = p * 1.4, Margin = new Thickness(0, 0, p * 0.25, 0) }); var n = Kolo.T("", p); n.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(n);
                    int ekran = x.Ekran; var b = Przycisk("", p, () => { if (ekran == ZKalendarz) Kalendarz(Ustawione(DateTime.Now).FirstOrDefault(y => y.Ekran == ZKalendarz)?.Dzien ?? DateTime.Today); else Zegar(ekran); }, false); b.Content = s; b.Padding = new Thickness(p * 0.45, 1, p * 0.5, 2); b.Margin = new Thickness(2, 0, 2, 2); znaki.Children.Add(b);
                }
            }
            for (int i = 0; i < l.Count; i++) { var b = (Button)znaki.Children[i]; var n = (TextBlock)((StackPanel)b.Content).Children[1]; if (n.Text != l[i].Tekst) n.Text = l[i].Tekst; if (b.ToolTip == null || System.Windows.Automation.AutomationProperties.GetName(b) != l[i].Opis) { b.ToolTip = Listwa.Dymek(l[i].Opis); System.Windows.Automation.AutomationProperties.SetName(b, l[i].Opis); } }
        }
    }
}
