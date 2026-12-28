using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace VelivoOrbit
{
    // 🧱 osłona programów: reguły Zapory Windows. Te same nazwy i grupa co w Velivo Firewall, więc oba programy widzą i zdejmują te same blokady.
    // Pełna osłona = cały ruch programu; osłona przed internetem = tylko adresy internetu, sieć domowa działa. Reguły zostają także bez Orbita
    static class Zapora
    {
        internal const int Bez = 0, Internet = 1, Pelna = 2; const string Grupa = "Velivo Firewall", Znak = "Velivo Orbit: ";
        // wszystko poza siecią domową (10.x, 172.16-31.x, 192.168.x, 169.254.x), tym komputerem i rozgłoszeniami
        internal const string AdresyInternetu = "1.0.0.0-9.255.255.255,11.0.0.0-126.255.255.255,128.0.0.0-169.253.255.255,169.255.0.0-172.15.255.255,172.32.0.0-192.167.255.255,192.169.0.0-223.255.255.255,2000::/3";
        internal sealed class Wpis { internal string Sciezka; internal int Poziom; internal bool ZOrbita; }
        internal static Func<Dictionary<string, Wpis>> Czyta = Czytaj; internal static Func<bool> Dziala = Wlaczona;

        internal static string Norm(string p) { if (string.IsNullOrWhiteSpace(p)) return ""; try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'))).TrimEnd('\\').ToLowerInvariant(); } catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { return p.Trim().ToLowerInvariant(); } }
        static string Skrot(string p) { using (var h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Norm(p)))).Replace("-", "").Substring(0, 6).ToLowerInvariant(); }
        internal static string Nazwa(string p, bool wychodzace) => "Velivo Firewall – " + Path.GetFileName(p) + (wychodzace ? " (wychodzące, " : " (przychodzące, ") + Skrot(p) + ")";
        static object Polityka() => Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true));
        static object Daj(object o, string co, params object[] a) => o.GetType().InvokeMember(co, BindingFlags.GetProperty, null, o, a);
        static void Wpisz(object o, string co, object w) => o.GetType().InvokeMember(co, BindingFlags.SetProperty, null, o, new[] { w });
        static void Wolaj(object o, string co, object a) => o.GetType().InvokeMember(co, BindingFlags.InvokeMethod, null, o, new[] { a });
        // własne reguły Velivo i „BLOCKED_” ze starego skryptu
        sealed class Regula { internal object R; internal string Nazwa, Norm; }
        static List<Regula> Nasze(object reguly)
        {
            var l = new List<Regula>(); foreach (var r in (IEnumerable)reguly)
            {
                var n = Daj(r, "Name") as string ?? ""; if (!n.StartsWith("BLOCKED_", StringComparison.Ordinal) && Daj(r, "Grouping") as string != Grupa) { Marshal.ReleaseComObject(r); continue; } var a = Daj(r, "ApplicationName") as string; if (!string.IsNullOrEmpty(a)) l.Add(new Regula { R = r, Nazwa = n, Norm = Norm(a) });
            }
            return l;
        }
        // odczyt nie wymaga zgody administratora; ścieżka małymi literami → osłona
        static Dictionary<string, Wpis> Czytaj()
        {
            var d = new Dictionary<string, Wpis>(); foreach (var x in Nasze(Daj(Polityka(), "Rules")))
            {
                var r = x.R; if (!(Daj(r, "Enabled") is bool b && b) || Convert.ToInt32(Daj(r, "Action")) != 0 || Convert.ToInt32(Daj(r, "Direction")) != 2) continue; var adresy = Daj(r, "RemoteAddresses") as string; int p = string.IsNullOrEmpty(adresy) || adresy == "*" ? Pelna : Internet;
                if (!d.TryGetValue(x.Norm, out var w)) d[x.Norm] = w = new Wpis { Sciezka = Environment.ExpandEnvironmentVariables(((string)Daj(r, "ApplicationName")).Trim().Trim('"')) }; w.Poziom = Math.Max(w.Poziom, p); w.ZOrbita |= (Daj(r, "Description") as string ?? "").StartsWith(Znak, StringComparison.Ordinal);
            }
            return d;
        }
        // czy Zapora jest włączona w sieci, której komputer teraz używa
        static bool Wlaczona() { var p = Polityka(); int teraz = Convert.ToInt32(Daj(p, "CurrentProfileTypes")); return new[] { 1, 2, 4 }.All(b => (teraz & b) == 0 || Daj(p, "FirewallEnabled", b) is bool on && on); }

        // tylko w śluzie (administrator). Reguły czytane raz, więc cały folder programów idzie szybko
        internal static void Ustaw(int poziom, IEnumerable<string> pliki)
        {
            var chce = pliki.GroupBy(Norm).ToDictionary(g => g.Key, g => g.First()); var reguly = Daj(Polityka(), "Rules");
            foreach (var g in Nasze(reguly).GroupBy(x => x.Nazwa).Where(g => g.Any(x => chce.ContainsKey(x.Norm))).ToList())
            {
                foreach (var _ in g) Wolaj(reguly, "Remove", g.Key); foreach (var x in g) if (!chce.ContainsKey(x.Norm)) Wolaj(reguly, "Add", x.R);   // Windows usuwa po nazwie; reguła innego programu o tej samej nazwie wraca
            }
            if (poziom != Bez) foreach (var p in chce.Values) foreach (var wy in new[] { true, false })
            {
                var r = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule", true)); foreach (var (co, w) in new (string, object)[] { ("Name", Nazwa(p, wy)), ("Description", Znak + p), ("ApplicationName", p), ("Action", 0), ("Direction", wy ? 2 : 1), ("Grouping", Grupa), ("Profiles", 0x7FFFFFFF) }) Wpisz(r, co, w);
                if (poziom == Internet) Wpisz(r, "RemoteAddresses", AdresyInternetu); Wpisz(r, "Enabled", true); Wolaj(reguly, "Add", r);
            }
        }
    }
}
