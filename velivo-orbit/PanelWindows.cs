using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace VelivoOrbit
{
    // ⚙ Panel sterowania i Ustawienia Windows w kręgach: dwanaście tematów zwykłymi słowami, w każdym konkretne rzeczy. Dopiero sama rzecz otwiera ekran Windows - tych ekranów Windows nie pozwala rysować po swojemu.
    static class PanelWindows
    {
        internal sealed class Temat { internal string Nazwa, Znak; internal uint Kolor; internal (string Nazwa, string Co)[] Rzeczy; }
        // Co: „strona” = ms-settings:strona, „=program argumenty” = narzędzie Windows
        internal static readonly Temat[] Tematy =
        {
            new Temat { Nazwa = "Ekran i wygląd", Kolor = 0xFF8FB4FF, Znak = "M3,5 H21 V16 H3 Z M9,20 H15 M12,16 V20", Rzeczy = new[] { ("Jasność i wielkość", "display"), ("Tapeta", "personalization-background"), ("Kolory", "colors"), ("Ekran blokady", "lockscreen"), ("Nocne światło", "nightlight"), ("Czcionki", "fonts") } },
            new Temat { Nazwa = "Dźwięk", Kolor = 0xFFFF8F6B, Znak = "M4,10 V14 H8 L13,18 V6 L8,10 Z M16,9 C17.5,10.5 17.5,13.5 16,15 M18.5,6.5 C21.5,9.5 21.5,14.5 18.5,17.5", Rzeczy = new[] { ("Głośność", "sound"), ("Głośność programów", "apps-volume"), ("Głośniki i mikrofony", "=control.exe mmsys.cpl") } },
            new Temat { Nazwa = "Internet i sieć", Kolor = 0xFF5FE3C0, Znak = "M2.5,9.5 C8,4 16,4 21.5,9.5 M5.8,13 C9.5,9.3 14.5,9.3 18.2,13 M9.2,16.3 C11,14.6 13,14.6 14.8,16.3 M12,19.6 V19.7", Rzeczy = new[] { ("Wi-Fi", "network-wifi"), ("Internet z kabla", "network-ethernet"), ("Stan sieci", "network-status"), ("VPN", "network-vpn"), ("Hotspot", "network-mobilehotspot"), ("Karty sieciowe", "=control.exe ncpa.cpl") } },
            new Temat { Nazwa = "Urządzenia", Kolor = 0xFFFFD36B, Znak = "M7,8 V3 H17 V8 M7,17 H4 V8 H20 V17 H17 M7,14 H17 V21 H7 Z", Rzeczy = new[] { ("Bluetooth", "bluetooth"), ("Drukarki", "printers"), ("Mysz", "mousetouchpad"), ("Klawiatura", "=control.exe /name Microsoft.Keyboard"), ("Wszystkie części komputera", "=mmc.exe devmgmt.msc") } },
            new Temat { Nazwa = "Programy", Kolor = 0xFFB5A6FF, Znak = "M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M17,14 V20 M14,17 H20", Rzeczy = new[] { ("Usuń program", "appsfeatures"), ("Czym otwierać pliki", "defaultapps"), ("Start z Windows", "startupapps"), ("Dodatki Windows", "=optionalfeatures.exe") } },
            new Temat { Nazwa = "Konta", Kolor = 0xFF8FB4FF, Znak = "M12,12 A4,4 0 1 0 12,4 A4,4 0 1 0 12,12 M4.5,20.5 C5,13 19,13 19.5,20.5", Rzeczy = new[] { ("Twoje konto", "yourinfo"), ("Hasło i logowanie", "signinoptions"), ("Inne osoby", "otherusers") } },
            new Temat { Nazwa = "Bezpieczeństwo", Kolor = 0xFF5FE3C0, Znak = "M12,3 L20,6 V12 C20,17 16,20 12,21.5 C8,20 4,17 4,12 V6 Z M8.5,12 L11,14.5 L15.5,9.5", Rzeczy = new[] { ("Ochrona przed wirusami", "=windowsdefender:"), ("Zapora", "=control.exe /name Microsoft.WindowsFirewall"), ("Prywatność", "privacy"), ("Kopia zapasowa", "backup") } },
            new Temat { Nazwa = "Aktualizacje", Kolor = 0xFFFFD36B, Znak = "M20,12 A8,8 0 1 1 17.5,6.2 M18,2.5 V6.7 H13.8", Rzeczy = new[] { ("Sprawdź aktualizacje", "windowsupdate"), ("Co już wgrano", "windowsupdate-history"), ("Naprawa Windows", "recovery"), ("Rozwiązywanie problemów", "troubleshoot") } },
            new Temat { Nazwa = "Czas i język", Kolor = 0xFFFF8F6B, Znak = "M12,21 A9,9 0 1 0 12,3 A9,9 0 1 0 12,21 M12,7 V12 L15.5,14", Rzeczy = new[] { ("Data i godzina", "dateandtime"), ("Język", "regionlanguage"), ("Zapis dat i liczb", "=control.exe intl.cpl") } },
            new Temat { Nazwa = "Zasilanie", Kolor = 0xFF5FE3C0, Znak = "M13,2.5 L5,13.5 H11 L10,21.5 L19,10 H12.5 Z", Rzeczy = new[] { ("Kiedy ma zasypiać", "powersleep"), ("Plany zasilania", "=control.exe /name Microsoft.PowerOptions") } },
            new Temat { Nazwa = "Ułatwienia", Kolor = 0xFFB5A6FF, Znak = "M12,6 A1.8,1.8 0 1 0 12,2.4 A1.8,1.8 0 1 0 12,6 M4.5,8.5 L12,10 L19.5,8.5 M12,10 V14.5 M8,21.5 L12,14.5 L16,21.5", Rzeczy = new[] { ("Większy tekst", "easeofaccess-display"), ("Lupa", "easeofaccess-magnifier"), ("Czytanie na głos", "easeofaccess-narrator"), ("Mocny kontrast", "easeofaccess-highcontrast") } },
            new Temat { Nazwa = "O komputerze", Kolor = 0xFF8FB4FF, Znak = "M12,21 A9,9 0 1 0 12,3 A9,9 0 1 0 12,21 M12,11 V16.5 M12,7.6 V7.7", Rzeczy = new[] { ("Co jest w środku", "about"), ("Miejsce na dysku", "storagesense"), ("Dyski", "=mmc.exe diskmgmt.msc"), ("Cały panel Windows", "=control.exe") } }
        };
        internal const string Slonce = "M12,16 A4,4 0 1 0 12,8 A4,4 0 1 0 12,16 M12,2.5 V4.5 M12,19.5 V21.5 M2.5,12 H4.5 M19.5,12 H21.5 M5.3,5.3 L6.7,6.7 M17.3,17.3 L18.7,18.7 M5.3,18.7 L6.7,17.3 M17.3,6.7 L18.7,5.3", Bt = "M7,7.5 L17,16.5 L12,21 V3 L17,7.5 L7,16.5", Noc = "M19.5,14.5 A8.2,8.2 0 1 1 9.5,4.5 A6.5,6.5 0 0 0 19.5,14.5 Z", Sluchawki = "M4.5,17 V12 A7.5,7.5 0 0 1 19.5,12 V17 M4.5,14 H7.5 V20 H4.5 Z M16.5,14 H19.5 V20 H16.5 Z",
            Gwiazda = "M12,3.2 L14.7,8.9 L20.9,9.7 L16.4,14 L17.5,20.2 L12,17.2 L6.5,20.2 L7.6,14 L3.1,9.7 L9.3,8.9 Z", Litery = "M3,19 L8.5,5 L14,19 M5,14.5 H12 M15.5,19 L18.5,11 L21.5,19 M16.6,16.5 H20.4", Zdjecie = "M3,5 H21 V19 H3 Z M3,16 L9,10.5 L14,15 L17,12.5 L21,16 M16,8.6 V8.7", Kosz = "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,20.5 H17 L18,7", Zegar = "M4,17 A8.5,8.5 0 1 1 20,17 M12,16 L16,10.5", KluczZ = "M14.5,13.5 A5,5 0 1 0 10.5,9.5 L3.5,16.5 V20.5 H7.5 V18 H10 V15.5 H12.5 Z";
        internal static Temat T(string n) => System.Array.Find(Tematy, t => t.Nazwa == n);
        internal static (string co, string arg) Polecenie(string c) { if (c[0] != '=') return ("ms-settings:" + c, null); int i = c.IndexOf(' '); return i < 0 ? (c.Substring(1), null) : (c.Substring(1, i - 1), c.Substring(i + 1)); }
        // skrót użytkownika do Panelu sterowania - zamiast okna otwiera kręgi
        internal static bool Skrot(Rzecz r) => r.Arg.Trim() == "" && (r.Otworz.EndsWith("Microsoft.Windows.ControlPanel", System.StringComparison.OrdinalIgnoreCase) || r.Cel.EndsWith(@"\control.exe", System.StringComparison.OrdinalIgnoreCase));

        // na jasnym tle te same barwy, tylko głębsze
        internal static Brush Barwa(uint k) => Kolo.B(!Kolo.Jasny ? k : k == 0xFF8FB4FF ? 0xFF3F6FD1 : k == 0xFFFF8F6B ? 0xFFE0663F : k == 0xFF5FE3C0 ? 0xFF1FA586 : k == 0xFFFFD36B ? 0xFFB98410 : k == 0xFFB5A6FF ? 0xFF6D55CF : 0xFFC4455C);
        static readonly Dictionary<string, ImageSource> _znaki = new Dictionary<string, ImageSource>();
        internal static ImageSource Obraz(Temat t) => Obraz(t.Znak, t.Kolor);
        internal static ImageSource Obraz(string znak, uint kolor)
        {
            var kl = znak + kolor + Kolo.Jasny; if (_znaki.TryGetValue(kl, out var o)) return o; var p = new Pen(Barwa(kolor), 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24)))); g.Children.Add(new GeometryDrawing(null, p, Geometry.Parse(znak))); var i = new DrawingImage(g); i.Freeze(); return _znaki[kl] = i;
        }
    }
}
