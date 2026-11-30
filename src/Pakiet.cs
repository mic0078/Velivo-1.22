using System;
using Microsoft.Win32;

namespace Velivo
{
    // 💎 Pakiety Velivo 1.24 (dokumentacja/pakiety-free-premium-dozywotnie.md): jeden instalator dla wszystkich, pakiet z licencji na tym komputerze.
    // Etap 1: stan licencji w rejestrze (HKCU\Software\Velivo\Licencja: Pakiet = Premium / Dozywotnie / Free, Do = data końca abonamentu);
    // bez licencji - 14 dni pełnego Premium od pierwszego uruchomienia, potem Free (dane i ustawienia zostają).
    // Etap 2: licencja podpisana kluczem MichAel (Ed25519) i związana z urządzeniem - zastąpi zwykły wpis w rejestrze.
    internal enum PakietVelivo { Free, Proba, Premium, Dozywotnie }

    internal static class Pakiet
    {
        const string Klucz = @"Software\Velivo\Licencja";
        public const int DniProby = 14;
        static PakietVelivo? _obecny; static DateTime _sprawdzono;

        // stan sprawdzany najwyżej raz na minutę (rejestr) - wołany przy każdej funkcji Premium
        public static PakietVelivo Obecny
        {
            get
            {
#if PODSTAWOWA
                return PakietVelivo.Free;   // stara budowa „bezpłatna” (-Podstawowa) zostaje bezpłatna
#else
                if (_obecny == null || (DateTime.UtcNow - _sprawdzono).TotalMinutes >= 1) { _obecny = Odczytaj(); _sprawdzono = DateTime.UtcNow; }
                return _obecny.Value;
#endif
            }
        }
        public static bool MaPremium => Obecny != PakietVelivo.Free;

        // ile dni próby zostało (0 = koniec albo jest licencja)
        public static int DniProbyZostalo
        {
            get { try { using var k = Registry.CurrentUser.OpenSubKey(Klucz); return Obecny == PakietVelivo.Proba && DateTime.TryParse(k?.GetValue("ProbaOd") as string, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var od) ? Math.Max(0, DniProby - (int)(DateTime.UtcNow - od).TotalDays) : 0; } catch (Exception) { return 0; } }
        }

        public static string Nazwa(PakietVelivo p) => p == PakietVelivo.Dozywotnie ? "Velivo Dożywotnie" : p == PakietVelivo.Premium ? "Velivo Premium" : p == PakietVelivo.Proba ? "Velivo Premium – próba" : "Velivo Free";

        static PakietVelivo Odczytaj()
        {
            try
            {
                using var k = Registry.CurrentUser.CreateSubKey(Klucz);
                var p = k.GetValue("Pakiet") as string ?? "";
                if (p.Equals("Dozywotnie", StringComparison.OrdinalIgnoreCase)) return PakietVelivo.Dozywotnie;
                if (p.Equals("Premium", StringComparison.OrdinalIgnoreCase))
                {
                    var doS = k.GetValue("Do") as string;
                    if (!DateTime.TryParse(doS, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var doD) || DateTime.Now.Date <= doD.Date) return PakietVelivo.Premium;
                }
                if (p.Equals("Free", StringComparison.OrdinalIgnoreCase)) return PakietVelivo.Free;
                // bez licencji: próba od pierwszego uruchomienia któregokolwiek programu Velivo (wspólny wpis)
                var od = k.GetValue("ProbaOd") as string;
                if (!DateTime.TryParse(od, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var odD))
                { odD = DateTime.UtcNow; k.SetValue("ProbaOd", odD.ToString("o", System.Globalization.CultureInfo.InvariantCulture)); }
                return (DateTime.UtcNow - odD).TotalDays < DniProby ? PakietVelivo.Proba : PakietVelivo.Free;
            }
            catch (Exception) { return PakietVelivo.Premium; }   // rejestr niedostępny - nie odbieramy funkcji przez błąd
        }
    }
}
