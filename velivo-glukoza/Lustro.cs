using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VelivoGlukoza
{
    // 🏠 lustro między moimi komputerami (właściciel 2026-12-16: „wszystkie dane powinny się synchronizować”):
    // wpisy (insulina, glukometr, waga, ciśnienie) – suma; usunięte – lista usuniętych (usunięcie nigdy nie wraca z drugiej strony);
    // przypomnienia – ustawienia: nowsza zmiana wygrywa („zm”), potwierdzone dawki – suma, odłożenie – późniejsze
    static class Lustro
    {
        static string Plik => Path.Combine(Dane.Dir, "usuniete.json");
        static Dictionary<string, string> usun;   // "w:id" / "p:id" → kiedy usunięto (UTC, ISO)

        internal static Dictionary<string, string> Usuniete()
        {
            if (usun != null) return usun;
            usun = new Dictionary<string, string>();
            try { if (File.Exists(Plik)) foreach (var kv in Dane.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Plik)) ?? new Dictionary<string, object>()) if (kv.Value is string s) usun[kv.Key] = s; }
            catch (Exception ex) { Dane.Log("usunięte: " + ex.Message); }
            return usun;
        }
        static void Zapisz()
        {
            try
            {
                var gr = DateTime.UtcNow.AddDays(-(Dane.DniHistorii + 30)).ToString("o", CultureInfo.InvariantCulture);   // starsze niż historia – już niepotrzebne
                foreach (var k in usun.Where(x => string.CompareOrdinal(x.Value, gr) < 0).Select(x => x.Key).ToList()) usun.Remove(k);
                File.WriteAllText(Plik + ".tmp", Dane.Json.Serialize(usun), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(Plik + ".tmp", Plik, null); else File.Move(Plik + ".tmp", Plik);
            }
            catch (Exception ex) { Dane.Log("zapis usuniętych: " + ex.Message); }
        }
        internal static void Usun(string klucz) { lock (Usuniete()) { usun[klucz] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture); Zapisz(); } Siec.Zmiana(); }
        internal static bool CzyUsuniety(string klucz) { lock (Usuniete()) return usun.ContainsKey(klucz); }
        internal static bool Dolacz(Dictionary<string, object> obce)
        {
            bool zm = false;
            lock (Usuniete()) { foreach (var kv in obce) if (kv.Value is string s && (!usun.TryGetValue(kv.Key, out var m) || string.CompareOrdinal(s, m) > 0)) { usun[kv.Key] = s; zm = true; } if (zm) Zapisz(); }
            return zm;
        }
    }

    sealed partial class App
    {
        // paczka do drugiego komputera (wątek okna – przypomnienia żyją w oknie)
        string LustroPakiet()
        {
            Dictionary<string, string> u; lock (Lustro.Usuniete()) u = new Dictionary<string, string>(Lustro.Usuniete());
            return Dane.Json.Serialize(new Dictionary<string, object> { ["w"] = Wpisy.Wszystkie.Select(Wpisy.Do).ToList(), ["p"] = Przypomnienia().Select(PrzypDo).ToList(), ["u"] = u, ["sw"] = Dane.Get("sensor-wiem") });
        }

        // scalenie paczki z drugiego komputera; true = coś się zmieniło (okna odświeżone)
        bool LustroScal(string json)
        {
            var d = Dane.Json.Deserialize<Dictionary<string, object>>(json); if (d == null) return false;
            bool zm = d.TryGetValue("u", out var uo) && uo is Dictionary<string, object> ud && Lustro.Dolacz(ud);
            var obceW = new List<Wpis>(); if (d.TryGetValue("w", out var wo) && wo is System.Collections.ArrayList wl) foreach (var x in wl) if (x is Dictionary<string, object> xd && Wpisy.Z(xd) is Wpis w) obceW.Add(w);
            zm |= Wpisy.Scal(obceW, Lustro.CzyUsuniety);

            var pl = Przypomnienia(); bool zp = pl.RemoveAll(p => Lustro.CzyUsuniety("p:" + p.Id)) > 0;
            if (d.TryGetValue("p", out var po) && po is System.Collections.ArrayList pa)
                foreach (var x in pa)
                {
                    if (!(x is Dictionary<string, object> xd)) continue;
                    var o = PrzypZ(xd); if (Lustro.CzyUsuniety("p:" + o.Id)) continue;
                    var m = pl.FirstOrDefault(p => p.Id == o.Id);
                    if (m == null) { pl.Add(o); przypSyg[o.Id] = PrzypSyg(o); zp = true; continue; }
                    if (string.CompareOrdinal(o.Zm ?? "", m.Zm ?? "") > 0)   // tam nowsza zmiana ustawień
                    { m.Rodzaj = o.Rodzaj; m.Nazwa = o.Nazwa; m.Dawka = o.Dawka; m.Godz = o.Godz; m.Dni = o.Dni; m.Start = o.Start; m.CoDni = o.CoDni; m.Powtorz = o.Powtorz; m.Wl = o.Wl; m.Zm = o.Zm; przypSyg[m.Id] = PrzypSyg(m); zp = true; }
                    var zr = Logika.ZrobScal(m.Zrobione, o.Zrobione, DateTime.Now); if (zr != m.Zrobione) { m.Zrobione = zr; zp = true; }
                    if (string.CompareOrdinal(o.Odlozone ?? "", m.Odlozone ?? "") > 0) { m.Odlozone = o.Odlozone; zp = true; }
                }
            if (zp) { ZapiszPrzyp(); PrzypOdswiez(); }
            // „Wiem, OK” końca sensora z drugiego komputera: nowszy sensor albo późniejszy etap (napis „start|dni|etap” rośnie razem z nimi)
            if (d.TryGetValue("sw", out var swo) && swo is string sw && string.CompareOrdinal(sw, Dane.Get("sensor-wiem") ?? "") > 0)
            { Dane.Put("sensor-wiem", sw); if (sensorOkno != null && SensorStart is DateTime st && SensorWiemId(st, Logika.SensorEtap(st, SensorDniPracy, DateTime.Now)) == sw) sensorOkno.Close(); WidzetPokaz(); }
            if (zm || zp) { Pokazuj(); if (hist != null) HistPokaz(); WcPokaz(); Rysuj(); }
            return zm || zp;
        }
    }
}
