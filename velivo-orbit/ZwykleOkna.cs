using System;
using System.IO;
using System.Linq;

namespace VelivoOrbit
{
    // 🪟 zwykłe okna: programy, które otwierają się bez oprawy Orbita
    sealed partial class Okno
    {
        // jedno miejsce, które zmienia spis; ślad w dzienniku bez ścieżki, żeby było widać, co się działo
        void ZapamietajZwykle(string klucz, bool zwykle) { U.Wolne.Remove(klucz); if (zwykle) U.Wolne.Add(klucz); Zapisz(); Dziennik.Uwaga("zwykłe okna: " + (zwykle ? "+ " : "- ") + Path.GetFileName(klucz) + ", razem " + U.Wolne.Count); }
        Rzecz RzeczKlucza(string k) => k.StartsWith("app:", StringComparison.Ordinal) ? Wszystko.FirstOrDefault(r => k.Substring(4).Equals(r.Aumid, StringComparison.OrdinalIgnoreCase)) : RzeczProgramu(k);
        string NazwaKlucza(string k)
        {
            if (RzeczKlucza(k) is Rzecz r) return Krotka(r.Nazwa).Split('\n')[0]; if (k.StartsWith("app:", StringComparison.Ordinal)) return k.Substring(4).Split('_')[0]; try { var o = System.Diagnostics.FileVersionInfo.GetVersionInfo(k).FileDescription; if (!string.IsNullOrWhiteSpace(o)) return o.Trim(); } catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { } return Path.GetFileNameWithoutExtension(k);
        }
        // klucz programu, zanim się uruchomi; "" = nie da się go rozpoznać z góry
        string KluczPrzed(Rzecz r) => r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && PrzezAktualizator(r) == null ? r.Cel.ToLowerInvariant() : r.Aumid?.Contains("!") == true ? "app:" + r.Aumid.ToLowerInvariant() : "";
    }
}
