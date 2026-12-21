using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace VelivoGlukoza
{
    // 📁 dane programu: %LOCALAPPDATA%\Velivo\Glucose Monitor (ustawienia, historia, dziennik) – nigdy w folderze programu;
    // hasło LibreLinkUp zaszyfrowane Windows DPAPI (tylko to konto Windows na tym komputerze może je odczytać)
    static class Dane
    {
        internal static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Glucose Monitor");
        static string PlikUst => Path.Combine(Dir, "ustawienia.json");
        internal static string PlikHist => Path.Combine(Dir, "history.jsonl");
        internal static string PlikDziennika => Path.Combine(Dir, "dziennik.log");
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static Dictionary<string, string> u = new Dictionary<string, string>();

        internal static string Get(string k) { lock (u) return u.TryGetValue(k, out var v) ? v : null; }
        internal static void Put(string k, string v) { lock (u) { if (v == null) u.Remove(k); else u[k] = v; } Zapisz(); }
        internal static double Num(string k, double def) => double.TryParse(Get(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : def;
        internal static void PutNum(string k, double v) => Put(k, v.ToString(CultureInfo.InvariantCulture));

        internal static void Wczytaj()
        {
            try { Directory.CreateDirectory(Dir); } catch (Exception ex) { Log(ex.Message); }
            try { if (File.Exists(PlikUst)) u = Json.Deserialize<Dictionary<string, string>>(File.ReadAllText(PlikUst)) ?? new Dictionary<string, string>(); }
            catch (Exception ex) { Log("ustawienia: " + ex.Message); }
            if (Get("email") == null) Przenies();
        }
        static void Zapisz()
        {
            try { string t; lock (u) t = Json.Serialize(u); Directory.CreateDirectory(Dir); File.WriteAllText(PlikUst + ".tmp", t); if (File.Exists(PlikUst)) File.Replace(PlikUst + ".tmp", PlikUst, null); else File.Move(PlikUst + ".tmp", PlikUst); }   // .tmp + podmiana – przerwany zapis nie zostawia uciętego pliku
            catch (Exception ex) { Log("zapis ustawień: " + ex.Message); }
        }

        // 🔐 hasło: zapis i odczyt przez DPAPI (to konto Windows)
        internal static string Haslo
        {
            get { try { var h = Get("haslo"); return string.IsNullOrEmpty(h) ? null : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(h), null, DataProtectionScope.CurrentUser)); } catch (Exception ex) { Log("hasło: " + ex.Message); return null; } }
            set => Put("haslo", string.IsNullOrEmpty(value) ? null : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)));
        }

        // 🚚 pierwsze uruchomienie: konto, ustawienia i historia z dawnego Glucose Monitor (C:\Glucose, PowerShell) – nic nie trzeba wpisywać od nowa
        static void Przenies()
        {
            const string stary = @"C:\Glucose";
            try
            {
                var ini = Path.Combine(stary, "config.ini"); if (!File.Exists(ini)) return;
                string enc = null, jawne = null;
                foreach (var l in File.ReadAllLines(ini, Encoding.UTF8))
                {
                    int i = l.IndexOf('='); if (i <= 0) continue; string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "Email": lock (u) u["email"] = v; break;
                        case "EncryptedPassword": enc = v; break;
                        case "Password": jawne = v; break;
                        case "AlertLow": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var lo) || double.TryParse(v, out lo)) lock (u) u["alarm-nisko"] = lo.ToString(CultureInfo.InvariantCulture); break;
                        case "AlertHigh": if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var hi) || double.TryParse(v, out hi)) lock (u) u["alarm-wysoko"] = hi.ToString(CultureInfo.InvariantCulture); break;
                        case "Interval": if (int.TryParse(v, out var co) && co >= 30) lock (u) u["co-ile"] = co.ToString(CultureInfo.InvariantCulture); break;
                        case "LangEn": lock (u) u["jezyk"] = v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "en" : "pl"; break;
                        case "UseMgDl": lock (u) u["mgdl"] = v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "1" : "0"; break;
                    }
                }
                // ConvertFrom-SecureString bez klucza = DPAPI tego konta, zapis szesnastkowy, tekst UTF-16
                string has = jawne;
                if (enc != null) try { var b = new byte[enc.Length / 2]; for (int j = 0; j < b.Length; j++) b[j] = Convert.ToByte(enc.Substring(j * 2, 2), 16); has = Encoding.Unicode.GetString(ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser)); } catch (Exception ex) { Log("stare hasło: " + ex.Message); }
                foreach (var f in new[] { "history.jsonl", "logbook.jsonl" })
                    try { var z = Path.Combine(stary, f); var d = Path.Combine(Dir, f); if (File.Exists(z) && !File.Exists(d)) File.Copy(z, d); } catch (Exception ex) { Log(f + ": " + ex.Message); }
                if (!string.IsNullOrEmpty(has)) Haslo = has; else Zapisz();
                Log("Przeniesiono dane z " + stary);
            }
            catch (Exception ex) { Log("przenoszenie: " + ex.Message); }
        }

        // 📈 historia: jedna linia JSON na odczyt (ten sam format co Glucose Monitor) – ts lokalny, mg/dL, trend
        internal struct Odczyt { public DateTime Ts; public double Mg; public int Trend; }
        static HashSet<string> znane;
        internal static int DopiszHistorie(IEnumerable<Odczyt> l)
        {
            lock (Zamek) try   // całość pod blokadą: odczyt, dziennik LibreLinkUp i inne komputery dopisują z różnych wątków
            {
                if (znane == null) { znane = new HashSet<string>(); foreach (var o in Historia(TimeSpan.FromDays(3650))) znane.Add(o.Ts.ToString("yyyy-MM-ddTHH:mm")); }
                var sb = new StringBuilder(); int n = 0;
                foreach (var o in l.OrderBy(x => x.Ts)) if (znane.Add(o.Ts.ToString("yyyy-MM-ddTHH:mm"))) { n++; sb.Append("{\"ts\":\"" + o.Ts.ToString("yyyy-MM-ddTHH:mm:ss") + "\",\"mgdl\":" + Math.Round(o.Mg, 1).ToString(CultureInfo.InvariantCulture) + ",\"trend\":" + o.Trend + "}\n"); }
                if (sb.Length > 0) lock (Zamek) File.AppendAllText(PlikHist, sb.ToString(), new UTF8Encoding(false));
                return n;
            }
            catch (Exception ex) { Log("historia: " + ex.Message); return 0; }
        }
        // 🗓 historia tylko z ostatnich 90 dni: starsze odczyty usuwane przy starcie i raz na dobę (plik nie rośnie bez końca)
        internal const int DniHistorii = 90; static readonly object Zamek = new object();   // dopisywanie i porządki nigdy naraz
        internal static void Przytnij()
        {
            try
            {
                lock (Zamek)
                {
                if (!File.Exists(PlikHist)) return; var gr = DateTime.Now.AddDays(-DniHistorii).ToString("yyyy-MM-ddTHH:mm:ss"); var zost = new List<string>(); int usun = 0;
                foreach (var l in File.ReadLines(PlikHist)) { int i = l.IndexOf("\"ts\":\"", StringComparison.Ordinal); if (i >= 0 && l.Length >= i + 25 && string.CompareOrdinal(l, i + 6, gr, 0, 19) < 0) usun++; else if (l.Length > 0) zost.Add(l); }
                if (usun == 0) return;
                File.WriteAllLines(PlikHist + ".tmp", zost, new UTF8Encoding(false)); File.Replace(PlikHist + ".tmp", PlikHist, null);
                Log("historia: usunięto " + usun + " odczytów starszych niż " + DniHistorii + " dni");
                }
            }
            catch (Exception ex) { Log("historia (porządki): " + ex.Message); }
        }
        internal static List<Odczyt> Historia(TimeSpan ile, string plik = null)
        {
            var w = new List<Odczyt>(); var od = DateTime.Now - ile;
            try
            {
                plik ??= PlikHist; if (!File.Exists(plik)) return w;
                foreach (var l in File.ReadLines(plik))
                    try
                    {
                        if (l.Length < 10) continue; var d = Json.Deserialize<Dictionary<string, object>>(l);
                        if (!DateTime.TryParseExact(d["ts"] as string, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ts) || ts < od) continue;
                        w.Add(new Odczyt { Ts = ts, Mg = Convert.ToDouble(d["mgdl"], CultureInfo.InvariantCulture), Trend = d.TryGetValue("trend", out var t) ? Convert.ToInt32(t) : 0 });
                    }
                    catch (Exception) { }   // uszkodzona linia - pomijana, reszta historii zostaje
            }
            catch (Exception ex) { Log("historia: " + ex.Message); }
            return w.OrderBy(x => x.Ts).ToList();
        }

        internal static void Log(string t)
        {
            try { Directory.CreateDirectory(Dir); var f = PlikDziennika; if (File.Exists(f) && new FileInfo(f).Length > 1_000_000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + t + Environment.NewLine); } catch (Exception) { }
        }
    }
}
