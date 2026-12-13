using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Microsoft.Win32;

namespace VelivoPrivacy
{
    // 🙈 blokada telemetrii Windows (przełącznik w karcie Ochrona). Zmienia tylko standardowe, udokumentowane ustawienia:
    // zasady „dane diagnostyczne” i programu poprawy jakości (CEIP), usługi DiagTrack i dmwappushservice, zadania zbierania danych.
    // Bez pliku hosts (Defender bierze to za atak) i bez blokad adresów. Stan sprzed zmiany zapisany (telemetria.json w folderze usługi):
    // wyłączenie i odinstalowanie przywracają dokładnie to, co było - także wartości, których wcześniej nie było (usuwane).
    // Wykonuje usługa ochrony (SYSTEM) albo deinstalator (administrator).
    internal static class Telemetria
    {
        static string Plik => Path.Combine(Ochrona.Dir, "telemetria.json");
        internal static bool Wlaczona => File.Exists(Plik);

        static readonly (string klucz, string nazwa, int wartosc)[] Rejestr =
        {
            (@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),                       // dane diagnostyczne: minimum (Home/Pro: „wymagane”)
            (@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowDeviceNameInTelemetry", 0),
            (@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1),        // bez próśb o opinię
            (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
            (@"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0),                                 // program poprawy jakości
            (@"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0),                                  // telemetria aplikacji
            (@"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1),                           // spis programów wysyłany do Microsoft
        };
        static readonly string[] Uslugi = { "DiagTrack", "dmwappushservice" };   // „Środowisko użytkownika i telemetria”, kierowanie komunikatów WAP (droga danych diagnostycznych)
        static readonly string[] Zadania =
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\Autochk\Proxy",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
            @"\Microsoft\Windows\Feedback\Siuf\DmClient",
            @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload",
        };

        static RegistryKey Hklm => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        static void Sc(string arg) { try { using var p = Process.Start(new ProcessStartInfo("sc.exe", arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); } catch (Exception) { } }
        static int Schtasks(string arg) { try { using var p = Process.Start(new ProcessStartInfo("schtasks.exe", arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode; } catch (Exception) { return -1; } }
        static string PlikZadania(string z) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Tasks") + z.Replace('/', '\\');
        // stan zadania z jego pliku (Task/Settings/Enabled; brak = włączone); null = zadania nie ma w tym Windows
        static bool? ZadanieWlaczone(string z)
        {
            try
            {
                var f = PlikZadania(z); if (!File.Exists(f)) return null;
                var e = XDocument.Load(f).Root?.Elements().FirstOrDefault(x => x.Name.LocalName == "Settings")?.Elements().FirstOrDefault(x => x.Name.LocalName == "Enabled");
                return e == null || !string.Equals(e.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return null; }
        }
        static int? Start(string u) { try { using var k = Hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + u); return k?.GetValue("Start") as int?; } catch (Exception) { return null; } }
        static int? Opozniony(string u) { try { using var k = Hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + u); return k?.GetValue("DelayedAutostart") as int?; } catch (Exception) { return null; } }

        // 🔒 włączenie: najpierw zapis stanu sprzed zmiany (tylko raz - ponowne zastosowanie po aktualizacji Windows go nie nadpisuje), potem zmiany
        internal static string Zablokuj()
        {
            Directory.CreateDirectory(Ochrona.Dir);
            if (!File.Exists(Plik))
            {
                var j = new JsonObject();
                var r = new JsonArray();
                foreach (var (kl, n, _) in Rejestr)
                {
                    using var k = Hklm.OpenSubKey(kl);
                    r.Add(new JsonObject { ["k"] = kl, ["n"] = n, ["klucz"] = k != null, ["v"] = k?.GetValue(n) is int v ? v : (JsonNode)null });
                }
                j["rejestr"] = r;
                var u = new JsonArray(); foreach (var s in Uslugi) u.Add(new JsonObject { ["n"] = s, ["start"] = Start(s), ["opozn"] = Opozniony(s) }); j["uslugi"] = u;
                var z = new JsonArray(); foreach (var t in Zadania) z.Add(new JsonObject { ["n"] = t, ["wl"] = ZadanieWlaczone(t) }); j["zadania"] = z;
                File.WriteAllText(Plik + ".tmp", j.ToJsonString()); File.Move(Plik + ".tmp", Plik, true);
            }
            return Zastosuj();
        }

        // ustawia blokadę (także ponownie: po starcie usługi i co godzinę - duże aktualizacje Windows potrafią ją cofnąć); zwraca błędy słowami, "" = wszystko
        internal static string Zastosuj()
        {
            var bl = new List<string>();
            foreach (var (kl, n, w) in Rejestr) try { using var k = Hklm.CreateSubKey(kl); if (k.GetValue(n) as int? != w) k.SetValue(n, w, RegistryValueKind.DWord); } catch (Exception ex) { bl.Add(n + ": " + ex.Message); }
            foreach (var s in Uslugi)
            {
                if (Start(s) is not int st) continue;   // usługi nie ma w tym Windows
                if (st != 4) Sc("config " + s + " start= disabled");
                try { using var c = new ServiceController(s); if (c.Status != ServiceControllerStatus.Stopped) { c.Stop(); c.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); } } catch (Exception) { }
                if (Start(s) != 4) bl.Add(Tr("usługa ") + s + Tr(" nie dała się wyłączyć"));
            }
            foreach (var t in Zadania)
                if (ZadanieWlaczone(t) == true && Schtasks("/change /tn \"" + t + "\" /disable") != 0) bl.Add(Tr("zadanie ") + t.Split('\\').Last());
            return string.Join("; ", bl);
        }

        // 🔓 wyłączenie i odinstalowanie: dokładnie stan sprzed blokady; plik stanu usuwany na końcu
        internal static string Przywroc()
        {
            if (!File.Exists(Plik)) return "";
            var bl = new List<string>();
            JsonObject j; try { j = JsonNode.Parse(File.ReadAllText(Plik)) as JsonObject; } catch (Exception ex) { return Tr("plik stanu sprzed blokady jest uszkodzony: ") + ex.Message; }
            foreach (var x in j?["rejestr"]?.AsArray() ?? new JsonArray())
            {
                string kl = (string)x["k"], n = (string)x["n"]; var v = (int?)x["v"];
                try
                {
                    using (var k = Hklm.OpenSubKey(kl, true)) { if (k != null) { if (v is int w) k.SetValue(n, w, RegistryValueKind.DWord); else k.DeleteValue(n, false); } }
                    if ((bool?)x["klucz"] != true) using (var k = Hklm.OpenSubKey(kl)) if (k != null && k.ValueCount == 0 && k.SubKeyCount == 0) { k.Close(); Hklm.DeleteSubKey(kl, false); }   // klucz założony przez blokadę - znika, gdy pusty
                }
                catch (Exception ex) { bl.Add(n + ": " + ex.Message); }
            }
            foreach (var x in j?["uslugi"]?.AsArray() ?? new JsonArray())
            {
                string s = (string)x["n"]; var st = (int?)x["start"]; if (st == null || Start(s) == null) continue;
                Sc("config " + s + " start= " + (st == 2 ? ((int?)x["opozn"] == 1 ? "delayed-auto" : "auto") : st == 3 ? "demand" : st == 4 ? "disabled" : st == 1 ? "system" : "boot"));
                if (Start(s) != st) bl.Add(Tr("usługa ") + s);
                else if (st == 2) try { using var c = new ServiceController(s); if (c.Status == ServiceControllerStatus.Stopped) c.Start(); } catch (Exception) { }
            }
            foreach (var x in j?["zadania"]?.AsArray() ?? new JsonArray())
                if ((bool?)x["wl"] == true && ZadanieWlaczone((string)x["n"]) == false && Schtasks("/change /tn \"" + (string)x["n"] + "\" /enable") != 0) bl.Add(Tr("zadanie ") + ((string)x["n"]).Split('\\').Last());
            if (bl.Count == 0) try { File.Delete(Plik); } catch (Exception) { }   // przy błędzie stan zostaje - następna próba przywróci resztę
            return string.Join("; ", bl);
        }

        // stan dla okna: czy blokada jest włączona i czy Windows jej nie cofnął (szybko - dwa odczyty rejestru)
        internal static JsonObject Stan()
        {
            var st = Start("DiagTrack"); bool wl = Wlaczona, ok = wl && (st == null || st == 4);
            try { using var k = Hklm.OpenSubKey(Rejestr[0].klucz); ok &= !wl || k?.GetValue("AllowTelemetry") as int? == 0; } catch (Exception) { }
            string ed = ""; try { using var k = Hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"); ed = k?.GetValue("EditionID") as string ?? ""; } catch (Exception) { }
            return new JsonObject { ["tele"] = wl, ["teleOk"] = ok, ["edycja"] = ed };
        }
    }
}
