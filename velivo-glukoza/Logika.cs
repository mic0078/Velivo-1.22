using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VelivoGlukoza
{
    // obliczenia bez okien i plików – sprawdzane testami (testy/Glukoza.Tests) przed każdą budową
    static class Logika
    {
        internal static double Mmol(double mg) => mg / 18.018;
        // zakres glukozy jak dawny Glucose Monitor: 0 bardzo nisko (< 3,0), 1 nisko (< 3,9), 2 w normie (≤ 10,0), 3 wysoko (≤ 13,9), 4 bardzo wysoko
        internal static int Strefa(double mg) { var m = Mmol(mg); return m < 3.0 ? 0 : m < 3.9 ? 1 : m <= 10.0 ? 2 : m <= 13.9 ? 3 : 4; }
        // ⌛ odczyt starszy niż 15 min = nieaktualny (bez alarmów na starej wartości)
        internal static bool Stary(DateTime? czas, DateTime teraz) => czas is DateTime c && teraz - c > TimeSpan.FromMinutes(15);

        // ⏳ czas działania insuliny: wartości orientacyjne z ChPL (średnie), każdą użytkownik zmienia na swoją; szczyt 0 = bez wyraźnego szczytu (insuliny bazowe)
        internal static readonly Dictionary<string, (double td, double tp)> DzialanieDomyslne = new Dictionary<string, (double, double)>(StringComparer.OrdinalIgnoreCase)
        {
            ["NovoRapid"] = (4, 1.25), ["Humalog"] = (4, 1.25), ["Apidra"] = (4, 1.25), ["Admelog"] = (4, 1.25),
            ["Fiasp"] = (3.5, 1), ["Lyumjev"] = (3.5, 1),
            ["Actrapid"] = (7, 2.5), ["Humulin R"] = (7, 2.5), ["Insuman Rapid"] = (7, 2.5), ["Gensulin R"] = (7, 2.5),
            ["Lantus"] = (24, 0), ["Abasaglar"] = (24, 0), ["Semglee"] = (24, 0), ["Toujeo"] = (30, 0), ["Levemir"] = (18, 0), ["Tresiba"] = (42, 0),
            ["Insulatard"] = (14, 6), ["Humulin N"] = (14, 6), ["Insuman Basal"] = (14, 6),
        };
        internal static (double td, double tp) Domyslne(string nazwa, string rodzaj) => DzialanieDomyslne.TryGetValue(nazwa ?? "", out var d) ? d : rodzaj == "dluga" ? (24, 0) : (4, 1.25);
        // część dawki, która jeszcze działa po t godzinach: krzywa wykładnicza z szczytem (jak w pompach i Loop), bez szczytu – równomiernie
        internal static double Pozostalo(double t, double td, double tp)
        {
            if (t <= 0) return 1; if (t >= td) return 0;
            if (tp <= 0 || tp >= td / 2) return 1 - t / td;
            double tau = tp * (1 - tp / td) / (1 - 2 * tp / td), a = 2 * tau / td, S = 1 / (1 - a + (1 + a) * Math.Exp(-td / tau));
            return Math.Max(0, Math.Min(1, 1 - S * (1 - a) * ((t * t / (tau * td * (1 - a)) - t / tau - 1) * Math.Exp(-t / tau) + 1)));
        }

        // godzina: „23” = 23:00, „8” = 08:00, „2330” / „23.30” / „23:30” = 23:30
        internal static bool Godzina(string s, out TimeSpan t)
        {
            s = (s ?? "").Trim().Replace('.', ':').Replace(',', ':'); t = TimeSpan.Zero;
            if (s.Length > 0 && s.Length <= 2 && int.TryParse(s, out var h)) { if (h > 23) return false; t = TimeSpan.FromHours(h); return true; }
            if (s.Length >= 3 && s.Length <= 4 && s.All(char.IsDigit)) s = s.Substring(0, s.Length - 2) + ":" + s.Substring(s.Length - 2);
            return TimeSpan.TryParseExact(s, new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out t) && t < TimeSpan.FromDays(1);
        }
        // godziny przypomnienia (np. „08:00,20:00”) – posortowane, bez powtórzeń i błędnych
        internal static List<TimeSpan> Godziny(string godz) => (godz ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => Godzina(x, out var g) ? g : TimeSpan.MinValue).Where(g => g >= TimeSpan.Zero).Distinct().OrderBy(g => g).ToList();
        // czy przypomnienie wypada w dniu d: co N dni od startu albo wybrane dni tygodnia (Pn..Nd jako „1111100”)
        internal static bool Dzis(string dni, string start, int coDni, DateTime d)
        {
            if (coDni > 0) return DateTime.TryParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var s) && d.Date >= s && (d.Date - s).Days % coDni == 0;
            int i = ((int)d.DayOfWeek + 6) % 7; return dni != null && dni.Length == 7 && dni[i] == '1';   // Pn = 0
        }
        internal static string Klucz(DateTime occ) => occ.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        // stan dawki: „rrrr-mm-dd gg:mm|p|gg:mm” = przyjęta (o której), „…|s” = pominięta, „…|u” = godzina dodana, gdy już minęła (od jutra); dawny zapis: sama data = cały dzień
        internal static string[] Stan(string zrobione, DateTime occ) { foreach (var x in (zrobione ?? "").Split(';')) { var a = x.Split('|'); if (a[0] == Klucz(occ) || a[0] == occ.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) return a; } return null; }
        // zapis stanu dawki: zastępuje poprzedni dla tej godziny, starsze niż 3 dni usuwa
        // 🏠 lustro: potwierdzenia dawek z dwóch komputerów razem (każda dawka raz - pierwszy zapis wygrywa), ostatnie 3 dni jak w Zrob
        internal static string ZrobScal(string a, string b, DateTime teraz)
        {
            var gr = teraz.Date.AddDays(-3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); var klucze = new HashSet<string>(); var wyn = new List<string>();
            foreach (var x in (a ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Concat((b ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)))
                if (string.CompareOrdinal(x, gr) >= 0 && klucze.Add(x.Split('|')[0])) wyn.Add(x);
            return wyn.Count == 0 ? null : string.Join(";", wyn.OrderBy(x => x, StringComparer.Ordinal));
        }
        internal static string Zrob(string zrobione, DateTime occ, string jak, DateTime teraz) { var gr = teraz.Date.AddDays(-3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); return string.Join(";", (zrobione ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => string.CompareOrdinal(x, gr) >= 0 && x.Split('|')[0] != Klucz(occ)).Concat(new[] { Klucz(occ) + "|" + jak + (jak == "p" ? "|" + teraz.ToString("HH:mm", CultureInfo.InvariantCulture) : "") })); }

        // 📡 sensor: koniec pracy i dzień pracy (1..dni)
        internal static DateTime SensorKoniec(DateTime start, int dni) => start.AddDays(dni);
        internal static int SensorDzien(DateTime start, int dni, DateTime teraz) => Math.Min(dni, Math.Max(1, (int)Math.Floor((teraz - start).TotalDays) + 1));
        // etap powiadomienia o końcu pracy, dniami kalendarza (właściciel: 2 dni wcześniej, dzień wcześniej i tego samego dnia):
        // 0 brak, 1 dwa dni przed dniem końca, 2 dzień przed, 3 w dniu końca (albo ≤ 12 h do końca), 4 sensor już nie działa
        internal static int SensorEtap(DateTime start, int dni, DateTime teraz) { var k = SensorKoniec(start, dni); var z = k - teraz; int d = (k.Date - teraz.Date).Days; return z <= TimeSpan.Zero ? 4 : d <= 0 || z <= TimeSpan.FromHours(12) ? 3 : d == 1 ? 2 : d == 2 ? 1 : 0; }
        internal static int SensorDniDlaTypu(int? typ) => typ == 3 ? 15 : 0;   // 3 = FreeStyle Libre 2 Plus (15 dni, sprawdzone u właściciela); 0 = nieznany – wybór ręczny
    }
}
