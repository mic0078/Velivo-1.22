using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace VelivoGlukoza
{
    // 🩸 LibreLinkUp (to samo konto co aplikacja LibreLink / LibreLinkUp): logowanie z przekierowaniem regionu, pacjent, odczyty z ostatnich 12 h;
    // wzór: Glucose Monitor (PowerShell) – te same adresy, nagłówki i obsługa błędów (401 = nowe logowanie, 429 = przerwa 10 min)
    sealed class Libre
    {
        const string Produkt = "llu.ios", Wersja = "4.16.0";
        string api = "https://api-eu.libreview.io", token, kontoHash, pacjent;
        internal DateTime PrzerwaDo = DateTime.MinValue; string sensorLog;
        internal string Blad, Pacjent;

        internal sealed class Wynik { public double? Mg; public int Trend; public DateTime? Czas; public DateTime? SensorStart; public string SensorSn; public int? SensorTyp; public List<Dane.Odczyt> Wykres = new List<Dane.Odczyt>(); }

        static Libre() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.Expect100Continue = false; }   // bez „Expect: 100-continue” – jak PowerShell (serwer odrzucał logowanie kodem 403)

        Dictionary<string, object> Zapytanie(string metoda, string sciezka, string cialo = null, bool auth = true, bool bezKonta = false)
        {
            var r = (HttpWebRequest)WebRequest.Create(api + sciezka);
            r.Method = metoda; r.Timeout = 20000; r.ReadWriteTimeout = 20000; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            r.ContentType = "application/json"; r.Accept = "application/json"; r.UserAgent = "Mozilla/5.0 (Windows NT; Windows NT 10.0; pl-PL) WindowsPowerShell/5.1"; r.Headers["cache-control"] = "no-cache"; r.Headers["product"] = Produkt; r.Headers["version"] = Wersja;   // identyfikator jak w działającym Glucose Monitor (PowerShell) – bez nagłówków product/version LibreLinkUp odrzuca logowanie (401)
            if (auth && token != null) r.Headers["Authorization"] = "Bearer " + token;
            if (auth && kontoHash != null && !bezKonta) r.Headers["account-id"] = kontoHash;
            if (cialo != null) { var b = Encoding.UTF8.GetBytes(cialo); r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
            try
            {
                using (var odp = (HttpWebResponse)r.GetResponse()) using (var sr = new StreamReader(odp.GetResponseStream(), Encoding.UTF8))
                    return Dane.Json.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
            }
            catch (WebException ex) when (ex.Response is HttpWebResponse he)
            {
                try { using (var sr = new StreamReader(he.GetResponseStream(), Encoding.UTF8)) { var t = sr.ReadToEnd(); Dane.Log(metoda + " " + sciezka + " → " + (int)he.StatusCode + " " + (t.Length > 400 ? t.Substring(0, 400) : t)); } } catch (Exception) { }   // dokładny powód odmowy serwera w dzienniku
                throw;
            }
        }
        static Dictionary<string, object> D(object o) => o as Dictionary<string, object>;
        static object P(object o, string k) => D(o) != null && D(o).TryGetValue(k, out var v) ? v : null;
        static int Status(Dictionary<string, object> r) => P(r, "status") is int i ? i : -1;

        internal bool Zaloguj(string email, string haslo)
        {
            for (int proby = 0; proby < 3; proby++)
            {
                var r = Zapytanie("POST", "/llu/auth/login", Dane.Json.Serialize(new Dictionary<string, string> { ["email"] = email, ["password"] = haslo }), false);
                var data = P(r, "data");
                if (P(data, "redirect") is bool red && red && P(data, "region") is string reg) { api = "https://api-" + reg + ".libreview.io"; Dane.Log("LibreLinkUp: region " + reg); continue; }   // konto w innym regionie – serwer wskazuje właściwy
                if (Status(r) == 0 && P(P(data, "authTicket"), "token") is string t)
                {
                    token = t; pacjent = null;
                    if (P(P(data, "user"), "id") is string id) using (var sha = SHA256.Create()) kontoHash = string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(id)).Select(x => x.ToString("x2")));
                    Blad = null; return true;
                }
                Blad = Status(r) == 2 ? T("Zły e-mail albo hasło LibreLinkUp") : T("LibreLinkUp odrzucił logowanie (") + Status(r) + ")";   // 2 = złe dane logowania
                return false;
            }
            Blad = T("LibreLinkUp: za dużo przekierowań regionu"); return false;
        }

        bool Polaczenie()
        {
            foreach (var bez in new[] { false, true })   // starsze konta bez nagłówka account-id (jak w Glucose Monitor)
                try
                {
                    var r = Zapytanie("GET", "/llu/connections", bezKonta: bez);
                    if (Status(r) == 0 && P(r, "data") is ArrayList a && a.Count > 0) { pacjent = P(a[0], "patientId") as string; Pacjent = ((P(a[0], "firstName") as string) + " " + (P(a[0], "lastName") as string)).Trim(); return pacjent != null; }
                    if (Status(r) == 0) { Blad = T("Brak połączonego sensora na tym koncie LibreLinkUp"); return false; }
                }
                catch (WebException ex) { Dane.Log("connections: " + ex.Message); if (bez) throw; }
            return false;
        }

        // 📒 dziennik LibreLinkUp (logbook): pomiary ze skanów i alarmów z ostatnich tygodni - uzupełnia historię starszą niż 12 h wykresu
        //    (komputer wyłączony dłużej); null = nie udało się (sesja i błąd jak przy odczycie - bez osobnego logowania)
        internal List<Dane.Odczyt> Dziennik()
        {
            try
            {
                if (token == null || pacjent == null || DateTime.Now < PrzerwaDo) return null;
                var r = Zapytanie("GET", "/llu/connections/" + pacjent + "/logbook");
                if (Status(r) != 0) return null;
                var l = new List<Dane.Odczyt>();
                if (P(r, "data") is ArrayList a) foreach (var p in a) if (Mg(p) is double m && Czas(p) is DateTime c) l.Add(new Dane.Odczyt { Ts = c, Mg = m });
                return l;
            }
            catch (Exception ex) { Dane.Log("logbook: " + ex.Message); return null; }
        }

        // odczyt: bieżąca wartość + wykres z ostatnich godzin; null = brak danych (powód w Blad)
        internal Wynik Pobierz(string email, string haslo)
        {
            if (DateTime.Now < PrzerwaDo) { Blad = T("LibreLinkUp prosi o przerwę – następna próba o ") + PrzerwaDo.ToString("HH:mm"); return null; }
            try
            {
                if (token == null && !Zaloguj(email, haslo)) return null;
                if (pacjent == null && !Polaczenie()) return null;
                var r = Zapytanie("GET", "/llu/connections/" + pacjent + "/graph");
                if (Status(r) != 0) { Blad = T("LibreLinkUp: brak danych (") + Status(r) + ")"; return null; }
                var data = P(r, "data"); var w = new Wynik();
                var gm = P(P(data, "connection"), "glucoseMeasurement");
                if (Mg(gm) is double v) { w.Mg = v; w.Trend = P(gm, "TrendArrow") is int ta ? ta : P(gm, "trendArrow") is int tb ? tb : 0; w.Czas = Czas(gm); }
                if ((P(data, "graphData") ?? P(data, "data")) is ArrayList gd)
                    foreach (var p in gd) if (Mg(p) is double m && Czas(p) is DateTime c) w.Wykres.Add(new Dane.Odczyt { Ts = c, Mg = m });
                if (w.Mg is double teraz && w.Czas is DateTime tc && !w.Wykres.Any(x => Math.Abs((x.Ts - tc).TotalSeconds) < 30)) w.Wykres.Add(new Dane.Odczyt { Ts = tc, Mg = teraz, Trend = w.Trend });
                w.Wykres = w.Wykres.OrderBy(x => x.Ts).ToList();
                // 📡 sensor: data uruchomienia „a” (sekundy od 1970) z connection.sensor albo ostatniego z activeSensors – z niej czas do końca pracy
                var sen = P(P(data, "connection"), "sensor") ?? ((P(data, "activeSensors") as ArrayList)?.Cast<object>().LastOrDefault() is object asn ? P(asn, "sensor") : null);
                if (P(sen, "a") is object a) try { var sek = Convert.ToInt64(a, CultureInfo.InvariantCulture); if (sek > 1_500_000_000) w.SensorStart = DateTimeOffset.FromUnixTimeSeconds(sek).LocalDateTime; } catch (Exception) { }
                w.SensorSn = P(sen, "sn") as string; if (P(sen, "pt") is object pt) try { w.SensorTyp = Convert.ToInt32(pt, CultureInfo.InvariantCulture); } catch (Exception) { }
                if (D(sen) is Dictionary<string, object> sd && sensorLog != (P(sen, "sn") as string ?? "?")) { sensorLog = P(sen, "sn") as string ?? "?"; Dane.Log("sensor: " + string.Join(", ", sd.Select(x => x.Key + "=" + x.Value))); }   // raz na sensor – do sprawdzenia, co podaje LibreLinkUp
                Blad = null; return w;
            }
            catch (WebException ex)
            {
                var kod = (ex.Response as HttpWebResponse)?.StatusCode;
                if (kod == (HttpStatusCode)429) { PrzerwaDo = DateTime.Now.AddMinutes(10); Blad = T("LibreLinkUp prosi o przerwę – następna próba o ") + PrzerwaDo.ToString("HH:mm"); }
                else if (kod == HttpStatusCode.Unauthorized) { token = null; pacjent = null; Blad = T("Sesja LibreLinkUp wygasła – loguję ponownie"); }
                else Blad = T("Brak połączenia z LibreLinkUp – ") + ex.Message;
                Dane.Log("graph: " + ex.Message); return null;
            }
            catch (Exception ex) { Blad = T("Błąd odczytu – ") + ex.Message; Dane.Log("graph: " + ex); return null; }
        }

        static double? Mg(object o)
        {
            foreach (var k in new[] { "ValueInMgPerDl", "valueInMgPerDl", "Value", "value", "GlucoseValue" })
                if (P(o, k) is object v) try { var d = Convert.ToDouble(v, CultureInfo.InvariantCulture); if (d > 20) return d; } catch (Exception) { }
            return null;
        }
        // czas odczytu: LibreLinkUp podaje „M/d/yyyy h:mm:ss tt” (czas lokalny telefonu)
        static DateTime? Czas(object o)
        {
            var s = (P(o, "Timestamp") ?? P(o, "timestamp")) as string; if (s == null) return null;
            if (DateTime.TryParseExact(s, new[] { "M/d/yyyy h:mm:ss tt", "M/d/yyyy H:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return null;
        }
    }
}
