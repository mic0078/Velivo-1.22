using System.Windows.Media;

namespace Velivo
{
    // 🎨 tapeta Velivo (właściciel) - jedna dla wszystkich modułów: okna, widżety, karty
    static class VelivoTlo
    {
        static Brush Zamroz(Brush b) { b.Freeze(); return b; }
        // tapeta właściciela (makiety okienek i widżetów): niebieski → fiolet (60 %) → zieleń, po skosie od lewego górnego rogu
        internal static Brush Tlo(byte a = 0xFF) => Zamroz(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(a, 0x1E, 0x3A, 0x5F), 0), new GradientStop(Color.FromArgb(a, 0x4B, 0x2A, 0x6B), 0.6), new GradientStop(Color.FromArgb(a, 0x24, 0x55, 0x3F), 1) }, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1)));
        internal static Brush K(byte a, byte r, byte g, byte b) => Zamroz(new SolidColorBrush(Color.FromArgb(a, r, g, b)));
        internal static readonly Brush Karta = K(0x99, 0x10, 0x12, 0x22), Pole = K(0xA6, 0x0C, 0x0E, 0x1A), Linia = K(0x66, 0xFF, 0xFF, 0xFF), Najechane = K(0xFF, 0x3F, 0x38, 0x70),
            Zaznaczone = K(0xFF, 0x4A, 0x3F, 0x8A), Tekst = K(0xFF, 0xEC, 0xE8, 0xFF), Szary = K(0xFF, 0xA9, 0xA3, 0xCC);
        // 🪟 przezroczysty widżet (właściciel 2026-12-15, wzór Audio Balance i Glucose Monitor): tło 1/255 - niewidoczne, a widżet da się chwycić myszą;
        // ramka fiolet → turkus; cień pod napisami i wykresem - czytelne na każdej tapecie
        internal static readonly Brush WidzetTlo = K(0x01, 0, 0, 0);
        internal static readonly Brush WidzetRamka = Zamroz(new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0));
        internal static System.Windows.Media.Effects.Effect WidzetCien() => new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 0.9 };
        // ✍ podpis autora (właściciel 2026-12-17) w głównym oknie każdego programu: mały, delikatny, w prawym dolnym rogu, nad treścią,
        // nie przechwytuje myszy; pilnuje się także po podmianie zawartości okna (Content = nowy widok)
        internal static string PodpisTekst => "© " + System.DateTime.Now.Year + " Velivo Labs by MichAel";   // rok z zegara Windows (ustawiany z internetu)
        internal static void Podpis(System.Windows.Window w)
        {
            void Owin()
            {
                if (!(w.Content is System.Windows.UIElement c) || (c is System.Windows.Controls.Grid g0 && Equals(g0.Tag, "podpis"))) return;
                w.Content = null;   // element ma jednego rodzica
                var g = new System.Windows.Controls.Grid { Tag = "podpis" }; g.Children.Add(c);
                g.Children.Add(new System.Windows.Controls.TextBlock { Text = PodpisTekst, FontSize = 10, Foreground = K(0x70, 0xFF, 0xFF, 0xFF), IsHitTestVisible = false,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = System.Windows.VerticalAlignment.Bottom, Margin = new System.Windows.Thickness(0, 0, 10, 3) });
                w.Content = g;
            }
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(System.Windows.Controls.ContentControl.ContentProperty, typeof(System.Windows.Window)).AddValueChanged(w, (s, e) => Owin());
            Owin();
        }
    }
}
