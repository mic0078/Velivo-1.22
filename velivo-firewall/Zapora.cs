using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace VelivoFirewall
{
    // 🛡 reguły Zapory Windows (COM HNetCfg.FwPolicy2 - bez PowerShell, wszystkie reguły odczytane raz).
    // Program rozpoznawany po PEŁNEJ ścieżce (dwa różne programy „Update.exe” nie kolidują). Blokada = dwie reguły (wychodząca i przychodząca, wszystkie profile)
    // w grupie „Velivo Firewall”. Reguły „BLOCKED_*” ze skryptu FirewallManager rozpoznawane jako blokady i usuwane przy odblokowaniu.
    static class Zapora
    {
        internal const string Grupa = "Velivo Firewall";
        internal static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Firewall");
        static object Pol() => Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true));
        static object Get(object o, string p, params object[] a) => o.GetType().InvokeMember(p, BindingFlags.GetProperty, null, o, a);
        static void Set(object o, string p, object v) => o.GetType().InvokeMember(p, BindingFlags.SetProperty, null, o, new[] { v });
        static void Call(object o, string m, params object[] a) => o.GetType().InvokeMember(m, BindingFlags.InvokeMethod, null, o, a);

        internal static string Norm(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'))).TrimEnd('\\').ToLowerInvariant(); } catch (Exception) { return p.Trim().ToLowerInvariant(); }
        }
        static string Skrot(string p) { using (var h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Norm(p)))).Replace("-", "").Substring(0, 6).ToLowerInvariant(); }

        // ścieżka (Norm) → reguły Velivo i stare „BLOCKED_*” tego programu; zablokowany = jest włączona reguła blokująca ruch wychodzący (brak internetu)
        internal sealed class Bl { public readonly List<string> Nazwy = new List<string>(); public bool Blokuje; public string Sciezka; }
        internal static Dictionary<string, Bl> Blokady()
        {
            var d = new Dictionary<string, Bl>();
            var pol = Pol();
            foreach (var r in (IEnumerable)Get(pol, "Rules"))
            {
                try
                {
                    var n = Get(r, "Name") as string ?? ""; var g = Get(r, "Grouping") as string ?? "";
                    if (g != Grupa && !n.StartsWith("BLOCKED_", StringComparison.Ordinal)) continue;
                    var app = Get(r, "ApplicationName") as string; if (string.IsNullOrEmpty(app)) continue;
                    var k = Norm(app);
                    if (!d.TryGetValue(k, out var l)) d[k] = l = new Bl { Sciezka = Environment.ExpandEnvironmentVariables(app.Trim().Trim('"')) };
                    l.Nazwy.Add(n);
                    if (Get(r, "Enabled") is bool en && en && Convert.ToInt32(Get(r, "Action")) == 0 && Convert.ToInt32(Get(r, "Direction")) == 2) l.Blokuje = true;
                }
                catch (Exception) { }
                finally { System.Runtime.InteropServices.Marshal.ReleaseComObject(r); }
            }
            return d;
        }

        // stan Zapory Windows w profilach (1 domena, 2 prywatna, 4 publiczna) i który profil jest teraz używany
        internal static (bool Dziala, string Opis) Stan()
        {
            try
            {
                var pol = Pol(); int teraz = Convert.ToInt32(Get(pol, "CurrentProfileTypes"));
                var wyl = new List<string>(); bool terazWyl = false;
                foreach (var (b, n) in new[] { (1, "domenowa"), (2, "prywatna"), (4, "publiczna") })
                    if (!(Get(pol, "FirewallEnabled", b) is bool on && on)) { wyl.Add(n); if ((teraz & b) != 0) terazWyl = true; }
                if (terazWyl) return (false, Tr("WYŁĄCZONA w używanej sieci (") + string.Join(", ", wyl) + Tr(") – blokady NIE działają"));
                return (true, wyl.Count == 0 ? Tr("Zapora Windows włączona – blokady działają") : Tr("Włączona w używanej sieci (wyłączona: ") + string.Join(", ", wyl) + ")");
            }
            catch (Exception ex) { return (false, Tr("Zapora Windows nie odpowiada (") + ex.GetBaseException().Message + Tr(") – blokady NIE działają")); }
        }

        // wymaga uprawnień administratora
        internal static void Zablokuj(string path, Dictionary<string, Bl> jest)
        {
            var k = Norm(path); jest.TryGetValue(k, out var l);
            var pol = Pol(); var rules = Get(pol, "Rules");
            var nazwa = Path.GetFileName(path); var h = Skrot(path);
            foreach (var (dir, opis) in new[] { (2, "wychodzące"), (1, "przychodzące") })
            {
                var name = "Velivo Firewall – " + nazwa + " (" + opis + ", " + h + ")";
                if (l != null && l.Nazwy.Contains(name)) Usun(rules, name, k);   // stara/wyłączona wersja tej samej reguły - od nowa
                var r = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule", true));
                Set(r, "Name", name); Set(r, "Description", "Velivo Firewall: " + path); Set(r, "ApplicationName", path);
                Set(r, "Action", 0); Set(r, "Direction", dir); Set(r, "Enabled", true); Set(r, "Grouping", Grupa); Set(r, "Profiles", 0x7FFFFFFF);
                Call(rules, "Add", r);
            }
        }
        // wszystkie reguły Velivo i „BLOCKED_*” tej ścieżki
        internal static void Odblokuj(string path, Dictionary<string, Bl> jest)
        {
            var k = Norm(path); if (!jest.TryGetValue(k, out var l)) return;
            var rules = Get(Pol(), "Rules");
            foreach (var n in l.Nazwy.Distinct()) Usun(rules, n, k);
        }
        // Remove(nazwa) usuwa regułę o tej nazwie - przy dwóch o tej samej nazwie (stary skrypt: ta sama nazwa pliku w dwóch folderach) mogłaby to być nie ta;
        // usuwane wszystkie o tej nazwie, reguły innej ścieżki o tej samej nazwie odtwarzane (2026-11-30: „Item” to metoda, nie właściwość - odczyt
        // jako właściwość rzucał wyjątek i odblokowanie po cichu nic nie robiło; teraz reguły znajdowane przeglądem całej listy)
        static void Usun(object rules, string name, string k)
        {
            int ile = 0; var inne = new List<object>();
            foreach (var r in (IEnumerable)rules)
            {
                try { if ((Get(r, "Name") as string) == name) { ile++; if (Norm(Get(r, "ApplicationName") as string) != k) inne.Add(r); } } catch (Exception) { }
            }
            for (int i = 0; i < ile; i++) Call(rules, "Remove", name);
            foreach (var r in inne) try { Call(rules, "Add", r); } catch (Exception) { }
        }

        internal static bool Admin()
        {
            try { using (var id = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); } catch (Exception) { return false; }
        }

        // lista blokad Velivo zapisana w folderze programu (trafia do kopii): blokada, której nie ma w zaporze (nowy komputer, reset zapory, usunięta poza Velivo) = „zniknęła”
        static string ListaPlik => Path.Combine(Dir, "zablokowane.txt");
        internal static HashSet<string> Zapisane() { try { return new HashSet<string>(File.ReadAllLines(ListaPlik).Where(x => x.Trim().Length > 0), StringComparer.OrdinalIgnoreCase); } catch (Exception) { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); } }
        internal static void Zapisz(HashSet<string> l) { try { Directory.CreateDirectory(Dir); File.WriteAllLines(ListaPlik, l.OrderBy(x => x)); } catch (Exception) { } }

        // .lnk → cel, folder → wszystkie .exe w nim (z podfolderami), .exe → on sam
        internal static List<string> Rozwiaz(string p)
        {
            var l = new List<string>();
            try
            {
                p = p.Trim().Trim('"');
                if (Directory.Exists(p)) l.AddRange(Directory.EnumerateFiles(p, "*.exe", SearchOption.AllDirectories));
                else if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { var t = Skan.Cel(p); if (t != null && t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(t)) l.Add(t); }
                else if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(p)) l.Add(p);
            }
            catch (Exception) { }
            return l;
        }
    }

    // 🔍 programy na komputerze: zainstalowane (rejestr), menu Start, Program Files (zapasowo) i dodane ręcznie
    sealed class Program_ { public string Sciezka, Nazwa, Zrodlo; }
    static class Skan
    {
        static readonly string[] PomijajExe = { "unins", "setup", "install", "update", "crash", "helper", "vc_redist", "vcredist" };
        static readonly string[] PomijajFolder = { "Windows", "WindowsApps", "Windows Defender", "Windows NT", "WindowsPowerShell", "Common Files", "Internet Explorer", "Microsoft", "MSBuild", "Reference Assemblies", "dotnet", "ModifiableWindowsApps", "Uninstall Information" };
        static bool Pomin(string exe) { var n = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant(); return PomijajExe.Any(n.Contains); }
        static bool Systemowy(string p) { var w = Environment.GetFolderPath(Environment.SpecialFolder.Windows); return p.StartsWith(w, StringComparison.OrdinalIgnoreCase); }

        static object _sh;
        internal static string Cel(string lnk)
        {
            try
            {
                _sh = _sh ?? Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                var s = _sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, _sh, new object[] { lnk });
                return s.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, s, null) as string;
            }
            catch (Exception) { return null; }
        }

        // główny plik programu w folderze: o nazwie folderu / programu, potem największy (nie instalator) - do 2 poziomów w głąb
        static string Glowny(string dir, string nazwa)
        {
            try
            {
                var exe = new List<string>(); void Zbierz(string d, int g) { try { exe.AddRange(Directory.GetFiles(d, "*.exe")); if (g < 2) foreach (var s in Directory.GetDirectories(d)) Zbierz(s, g + 1); } catch (Exception) { } }
                Zbierz(dir, 0);
                exe = exe.Where(e => !Pomin(e)).ToList(); if (exe.Count == 0) return null;
                string Proste(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
                var f = Proste(Path.GetFileName(dir)); var n = Proste(nazwa);
                return exe.FirstOrDefault(e => Proste(Path.GetFileNameWithoutExtension(e)) == f)
                    ?? exe.FirstOrDefault(e => n.Length > 2 && n.StartsWith(Proste(Path.GetFileNameWithoutExtension(e))) && Proste(Path.GetFileNameWithoutExtension(e)).Length > 2)
                    ?? exe.OrderByDescending(e => new FileInfo(e).Length).First();
            }
            catch (Exception) { return null; }
        }

        internal static string Opis(string exe, string zapas)
        {
            try { var v = FileVersionInfo.GetVersionInfo(exe); var d = (v.FileDescription ?? "").Trim(); if (d.Length > 1) return d; var p = (v.ProductName ?? "").Trim(); if (p.Length > 1) return p; } catch (Exception) { }
            return zapas ?? Path.GetFileNameWithoutExtension(exe);
        }

        internal static List<Program_> Wszystkie(Action<string> postep)
        {
            var wyn = new Dictionary<string, Program_>();
            void Dodaj(string exe, string nazwa, string zr) { if (string.IsNullOrEmpty(exe) || !File.Exists(exe) || Systemowy(exe)) return; var k = Zapora.Norm(exe); if (!wyn.ContainsKey(k)) wyn[k] = new Program_ { Sciezka = exe, Nazwa = nazwa ?? Opis(exe, null), Zrodlo = zr }; }
            // 1. zainstalowane programy (rejestr)
            postep?.Invoke(Tr("Zainstalowane programy…"));
            foreach (var (h, v, p) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64, ""), (RegistryHive.LocalMachine, RegistryView.Registry32, ""), (RegistryHive.CurrentUser, RegistryView.Default, "") })
            {
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(h, v)) using (var u = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                        if (u != null) foreach (var s in u.GetSubKeyNames())
                            try
                            {
                                using (var k = u.OpenSubKey(s))
                                {
                                    var dn = k?.GetValue("DisplayName") as string; if (string.IsNullOrWhiteSpace(dn) || (k.GetValue("SystemComponent") as int?) == 1) continue;
                                    if (new[] { "Microsoft Visual C++", "Microsoft .NET", "Update for", "Hotfix for", "Security Update" }.Any(x => dn.StartsWith(x, StringComparison.OrdinalIgnoreCase))) continue;
                                    string ico = (k.GetValue("DisplayIcon") as string ?? "").Split(',')[0].Trim().Trim('"');
                                    if (ico.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(ico) && !Pomin(ico)) { Dodaj(ico, dn, "zainstalowany"); continue; }
                                    var loc = (k.GetValue("InstallLocation") as string ?? "").Trim().Trim('"');
                                    if (!Directory.Exists(loc)) loc = File.Exists(ico) ? Path.GetDirectoryName(ico) : null;
                                    if (loc != null && Directory.Exists(loc)) Dodaj(Glowny(loc, dn), dn, "zainstalowany");
                                }
                            }
                            catch (Exception) { }
                }
                catch (Exception) { }
            }
            // 2. menu Start
            postep?.Invoke(Tr("Menu Start…"));
            foreach (var sm in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) })
            {
                try
                {
                    foreach (var l in Directory.EnumerateFiles(sm, "*.lnk", SearchOption.AllDirectories))
                    {
                        var t = Cel(l); if (t == null || !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || Pomin(t)) continue;
                        Dodaj(t, Path.GetFileNameWithoutExtension(l), Tr("menu Start"));
                    }
                }
                catch (Exception) { }
            }
            // 3. Program Files - zapasowo (programy bez wpisu w rejestrze i bez skrótu)
            postep?.Invoke(Tr("Program Files…"));
            foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Distinct())
            {
                try
                {
                    foreach (var d in Directory.GetDirectories(pf))
                    {
                        var n = Path.GetFileName(d); if (PomijajFolder.Any(x => n.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                        if (wyn.Keys.Any(k => k.StartsWith(Zapora.Norm(d) + "\\"))) continue;   // ten program już jest
                        var e = Glowny(d, n); if (e != null) Dodaj(e, Opis(e, n), "Program Files");
                    }
                }
                catch (Exception) { }
            }
            return wyn.Values.OrderBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }
}
