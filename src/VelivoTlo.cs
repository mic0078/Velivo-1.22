using System.Windows.Media;

namespace Velivo
{
    // 🌙 tło „Velivo nocny” (paleta noc z Komunikatora) - jedno dla wszystkich modułów: okna, widżety, karty
    static class VelivoTlo
    {
        static Brush Zamroz(Brush b) { b.Freeze(); return b; }
        internal static Brush Tlo(byte a = 0xFF) => Zamroz(new LinearGradientBrush(Color.FromArgb(a, 0x1E, 0x18, 0x38), Color.FromArgb(a, 0x13, 0x2A, 0x35), 45));
        internal static Brush K(byte a, byte r, byte g, byte b) => Zamroz(new SolidColorBrush(Color.FromArgb(a, r, g, b)));
        internal static readonly Brush Karta = K(0xCC, 0x24, 0x1F, 0x45), Pole = K(0x99, 0x12, 0x0E, 0x26), Linia = K(0xFF, 0x3A, 0x33, 0x60), Najechane = K(0xFF, 0x3F, 0x38, 0x70),
            Zaznaczone = K(0xFF, 0x4A, 0x3F, 0x8A), Tekst = K(0xFF, 0xEC, 0xE8, 0xFF), Szary = K(0xFF, 0xA9, 0xA3, 0xCC);
    }
}
