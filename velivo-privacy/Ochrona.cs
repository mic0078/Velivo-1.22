using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🧱 Usługa „Velivo Privacy – Ochrona” (SYSTEM, start automatyczny, po usłudze filtrów BFE): trzyma Kill Switch w filtrach WFP.
    // Filtry są trwałe - awaria albo zatrzymanie tej usługi NIE zdejmuje blokady. Zdejmuje ją tylko świadome polecenie „wylacz” albo --odblokuj.
    internal sealed class OchronaUsluga : ServiceBase
    {
        internal const string Nazwa = "VelivoPrivacyOchrona";
        public OchronaUsluga() { ServiceName = Nazwa; CanStop = true; AutoLog = false; }
        protected override void OnStart(string[] args) { Ochrona.Start(); }
        protected override void OnStop() { Ochrona.Stop(); }
    }

    internal static class Ochrona
    {
        internal const string Potok = "VelivoPrivacyOchrona";
        internal static string Wersja => typeof(Ochrona).Assembly.GetName().Version?.ToString(3) ?? "?";
        internal static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "Privacy");
        static string Plik => Path.Combine(Dir, "ochrona.json");
        static string Dziennik => Path.Combine(Dir, "ochrona.log");
        static readonly object L = new object();
        static Konfiguracja _k = new Konfiguracja(); static string _wlasciciel = ""; static ulong _luid; static int _filtry; static string _blad = "";
        static CancellationTokenSource _cts; static Timer _tim;

        static void Log(string t) { try { lock (L) { Directory.CreateDirectory(Dir); if (File.Exists(Dziennik) && new FileInfo(Dziennik).Length > 512 * 1024) File.Delete(Dziennik); File.AppendAllText(Dziennik, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + t + Environment.NewLine); } } catch (Exception) { } }

        // identyfikator interfejsu tunelu (LUID) - zmienia się przy ponownym utworzeniu tunelu; 0 = tunelu nie ma
        [DllImport("iphlpapi.dll")] static extern int ConvertInterfaceGuidToLuid(ref Guid guid, out ulong luid);
        internal static ulong LuidTunelu(string nazwa)
        {
            try { var n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => x.Name == nazwa); if (n == null || !Guid.TryParse(n.Id, out var g)) return 0; return ConvertInterfaceGuidToLuid(ref g, out var l) == 0 ? l : 0; }
            catch (Exception) { return 0; }
        }

        static void Wczytaj()
        {
            try
            {
                if (!File.Exists(Plik)) return;
                var j = JsonNode.Parse(File.ReadAllText(Plik));
                _k = new Konfiguracja { Wlaczona = (bool?)j["wlaczona"] ?? false, Lan = (bool?)j["lan"] ?? false, Tunel = (string)j["tunel"] ?? "velivo" };
                foreach (var x in j["endpointy"]?.AsArray() ?? new JsonArray()) _k.Endpointy.Add((string)x);
                foreach (var x in j["iptv"]?.AsArray() ?? new JsonArray()) _k.Iptv.Add((string)x);
                foreach (var x in j["aplikacje"]?.AsArray() ?? new JsonArray()) _k.Aplikacje.Add((string)x);
                _wlasciciel = (string)j["wlasciciel"] ?? "";
            }
            catch (Exception ex) { Log("odczyt ustawień: " + ex.Message); }
        }

        static void Zapisz()
        {
            Directory.CreateDirectory(Dir);
            var j = new JsonObject { ["wlaczona"] = _k.Wlaczona, ["lan"] = _k.Lan, ["tunel"] = _k.Tunel, ["wlasciciel"] = _wlasciciel,
                ["endpointy"] = new JsonArray(_k.Endpointy.Select(x => (JsonNode)x).ToArray()), ["iptv"] = new JsonArray(_k.Iptv.Select(x => (JsonNode)x).ToArray()), ["aplikacje"] = new JsonArray(_k.Aplikacje.Select(x => (JsonNode)x).ToArray()) };
            var tmp = Plik + ".tmp"; File.WriteAllText(tmp, j.ToJsonString()); File.Move(tmp, Plik, true);
        }

        // zakłada filtry według ustawień i obecnego tunelu - jedna transakcja; błąd = poprzedni stan zostaje
        static void Zastosuj()
        {
            lock (L)
            {
                try
                {
                    var luid = LuidTunelu(_k.Tunel);
                    _filtry = Wfp.Zastosuj(Polityka.Zbuduj(_k, luid), Polityka.ZbudujStart(_k)); _luid = luid; _blad = "";
                    Log("filtry założone: " + _filtry + ", tunel " + (luid != 0 ? "jest" : "brak (internet zablokowany)") + ", sieć lokalna " + (_k.Lan ? "wprost" : "zablokowana"));
                }
                catch (Exception ex) { _blad = ex.Message; Log("BŁĄD filtrów: " + ex.Message); }
            }
        }

        static void Sprawdz()
        {
            try { if (_k.Wlaczona && LuidTunelu(_k.Tunel) != _luid) Zastosuj(); } catch (Exception ex) { Log("sprawdzenie: " + ex.Message); }
        }

        internal static void Start()
        {
            Wczytaj(); Log("usługa uruchomiona, wersja " + Wersja + ", ochrona " + (_k.Wlaczona ? "włączona" : "wyłączona"));
            if (_k.Wlaczona) Zastosuj();   // filtry trwałe już są - to tylko odświeżenie (interfejs tunelu po restarcie)
            _cts = new CancellationTokenSource();
            NetworkChange.NetworkAddressChanged += (s, e) => Sprawdz();
            _tim = new Timer(_ => Sprawdz(), null, 5000, 10000);
            for (int i = 0; i < 2; i++) _ = Task.Run(() => Serwer(_cts.Token));
        }

        internal static void Stop() { Log("usługa zatrzymana (filtry zostają)"); try { _cts?.Cancel(); _tim?.Dispose(); } catch (Exception) { } }

        static PipeSecurity Zabezpieczenie()
        {
            var ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            if (_wlasciciel.Length > 0) try { ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(_wlasciciel), PipeAccessRights.ReadWrite, AccessControlType.Allow)); } catch (Exception) { }   // tylko konto, które zainstalowało ochronę
            return ps;
        }

        static async Task Serwer(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var p = NamedPipeServerStreamAcl.Create(Potok, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536, Zabezpieczenie());
                    await p.WaitForConnectionAsync(ct);
                    using var r = new StreamReader(p, new UTF8Encoding(false), false, 65536, true);
                    var linia = await r.ReadLineAsync(ct);
                    var odp = Obsluz(linia);
                    var b = Encoding.UTF8.GetBytes(odp.ToJsonString() + "\n"); await p.WriteAsync(b, 0, b.Length, ct); await p.FlushAsync(ct);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Log("potok: " + ex.Message); try { await Task.Delay(500, ct); } catch (OperationCanceledException) { break; } }
            }
        }

        static JsonObject Stan(string blad = null) => new JsonObject { ["ok"] = string.IsNullOrEmpty(blad ?? _blad), ["blad"] = blad ?? _blad, ["wersja"] = Wersja, ["wlaczona"] = _k.Wlaczona, ["filtry"] = _filtry, ["tunel"] = _luid != 0, ["lan"] = _k.Lan };

        static JsonObject Obsluz(string linia)
        {
            try
            {
                var j = JsonNode.Parse(linia ?? "{}"); var op = (string)j["op"];
                if (op == "status") { try { _filtry = Wfp.Policz(); } catch (Exception) { } return Stan(); }
                if (op == "wlacz")
                {
                    var k = new Konfiguracja { Wlaczona = true, Lan = (bool?)j["lan"] ?? false, Tunel = (string)j["tunel"] ?? "velivo" };
                    foreach (var x in j["endpointy"]?.AsArray() ?? new JsonArray()) k.Endpointy.Add((string)x);
                    foreach (var x in j["iptv"]?.AsArray() ?? new JsonArray()) k.Iptv.Add((string)x);
                    foreach (var x in j["aplikacje"]?.AsArray() ?? new JsonArray()) k.Aplikacje.Add((string)x);
                    if (k.Tunel.Length == 0 || k.Tunel.Length > 64) return Stan("nieprawidłowa nazwa tunelu");
                    k.Aplikacje = k.Aplikacje.Where(a => File.Exists(a) && Path.GetFileName(a).StartsWith("Velivo", StringComparison.OrdinalIgnoreCase)).ToList();   // wyjątek IPTV tylko dla programów Velivo
                    if (LuidTunelu(k.Tunel) == 0) return Stan("tunel „" + k.Tunel + "” nie działa - najpierw włącz VPN (inaczej internet stanąłby od razu)");
                    lock (L) { _k = k; Zapisz(); }
                    Zastosuj(); return Stan();
                }
                if (op == "wylacz")   // ŚWIADOMA decyzja użytkownika
                {
                    lock (L) { _k.Wlaczona = false; Zapisz(); _filtry = Wfp.Usun(); _luid = 0; _blad = ""; Log("Kill Switch wyłączony świadomie, usunięto filtry"); }
                    return Stan();
                }
                return Stan("nieznane polecenie");
            }
            catch (Exception ex) { Log("polecenie: " + ex.Message); return Stan(ex.Message); }
        }

        // ---- klient (okno Velivo Privacy, zwykłe konto) ----
        internal static async Task<JsonObject> Wyslij(JsonObject zapytanie, int ms = 5000)
        {
            try
            {
                using var p = new NamedPipeClientStream(".", Potok, PipeDirection.InOut, PipeOptions.Asynchronous);
                using var cts = new CancellationTokenSource(ms);
                await p.ConnectAsync(cts.Token);
                var b = Encoding.UTF8.GetBytes(zapytanie.ToJsonString() + "\n"); await p.WriteAsync(b, 0, b.Length, cts.Token); await p.FlushAsync(cts.Token);
                using var r = new StreamReader(p, new UTF8Encoding(false), false, 65536, true);
                return JsonNode.Parse(await r.ReadLineAsync(cts.Token) ?? "{}") as JsonObject;
            }
            catch (Exception ex) { return new JsonObject { ["ok"] = false, ["blad"] = ex is System.TimeoutException || ex is OperationCanceledException ? "usługa ochrony nie odpowiada" : ex.Message, ["brak"] = true }; }
        }

        internal static bool UslugaJest()
        {
            try { using var s = new ServiceController(OchronaUsluga.Nazwa); _ = s.Status; return true; } catch (Exception) { return false; }
        }
    }

    // ---- czynności z prawami administratora (jedno „Tak” w Windows): instalacja usługi, odinstalowanie, awaryjne odblokowanie ----
    internal static class Zarzadzanie
    {
        static string Cel => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo Privacy Ochrona");
        static bool Admin() { using var i = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); }

        static int Sc(string arg) { using var p = Process.Start(new ProcessStartInfo("sc.exe", arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(30000); return p.ExitCode; }

        internal static int Uruchom(string[] args)
        {
            if (!Admin())
            {
                try { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath, string.Join(" ", args.Select(a => "\"" + a + "\""))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); p.WaitForExit(180000); return p.ExitCode; }
                catch (System.ComponentModel.Win32Exception) { return 5; }   // „Nie” w pytaniu Windows
            }
            try
            {
                switch (args[0])
                {
                    case "--zainstaluj-usluge": return Instaluj(args.Length > 1 ? args[1] : "");
                    case "--odinstaluj-usluge": return Odinstaluj();
                    case "--odblokuj": return Odblokuj();
                }
            }
            catch (Exception ex) { try { Directory.CreateDirectory(Ochrona.Dir); File.AppendAllText(Path.Combine(Ochrona.Dir, "ochrona.log"), DateTime.Now + "  " + args[0] + ": " + ex.Message + Environment.NewLine); } catch (Exception) { } return 1; }
            return 2;
        }

        static void Kopiuj(string z, string d)
        {
            Directory.CreateDirectory(d);
            foreach (var f in Directory.GetFiles(z)) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), true);
            foreach (var s in Directory.GetDirectories(z)) Kopiuj(s, Path.Combine(d, Path.GetFileName(s)));
        }

        // usługa działa z folderu administratora (Program Files), nie z folderu użytkownika - zwykły użytkownik nie może podmienić pliku uruchamianego jako SYSTEM
        static int Instaluj(string sidWlasciciela)
        {
            bool jest = Ochrona.UslugaJest();
            if (jest) { Sc("stop " + OchronaUsluga.Nazwa); for (int i = 0; i < 30 && Ochrona.UslugaJest() && Stan() != ServiceControllerStatus.Stopped; i++) Thread.Sleep(500); }
            Kopiuj(AppContext.BaseDirectory.TrimEnd('\\'), Cel);
            var exe = Path.Combine(Cel, Path.GetFileName(Environment.ProcessPath));
            var bin = "\"\\\"" + exe + "\\\" --ochrona\"";
            if (jest) Sc("config " + OchronaUsluga.Nazwa + " binPath= " + bin + " start= auto depend= BFE");
            else if (Sc("create " + OchronaUsluga.Nazwa + " binPath= " + bin + " start= auto depend= BFE DisplayName= \"Velivo Privacy – Ochrona\"") != 0) return 3;
            Sc("failure " + OchronaUsluga.Nazwa + " reset= 86400 actions= restart/5000/restart/5000/restart/5000");
            Sc("description " + OchronaUsluga.Nazwa + " \"Kill Switch Velivo Privacy: blokuje internet poza tunelem VPN (filtry WFP).\"");
            Directory.CreateDirectory(Ochrona.Dir);
            var cfg = Path.Combine(Ochrona.Dir, "ochrona.json");
            var j = File.Exists(cfg) ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(cfg)) as JsonObject ?? new JsonObject() : new JsonObject();
            if (sidWlasciciela.StartsWith("S-1-")) j["wlasciciel"] = sidWlasciciela;
            File.WriteAllText(cfg, j.ToJsonString());
            return Sc("start " + OchronaUsluga.Nazwa) == 0 ? 0 : 4;
        }

        static ServiceControllerStatus Stan() { try { using var s = new ServiceController(OchronaUsluga.Nazwa); return s.Status; } catch (Exception) { return ServiceControllerStatus.Stopped; } }

        // odinstalowanie programu: filtry, tunel i usługa znikają (świadoma decyzja - program jest usuwany)
        static int Odinstaluj()
        {
            try { Wfp.Usun(); } catch (Exception) { }
            var wg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WireGuard", "wireguard.exe");
            if (File.Exists(wg)) try { using var p = Process.Start(new ProcessStartInfo(wg, "/uninstalltunnelservice velivo") { UseShellExecute = false, CreateNoWindow = true }); p.WaitForExit(30000); } catch (Exception) { }
            if (Ochrona.UslugaJest()) { Sc("stop " + OchronaUsluga.Nazwa); for (int i = 0; i < 30 && Stan() != ServiceControllerStatus.Stopped; i++) Thread.Sleep(500); Sc("delete " + OchronaUsluga.Nazwa); }
            try { Directory.Delete(Cel, true); } catch (Exception) { }
            try { Directory.Delete(Ochrona.Dir, true); } catch (Exception) { }
            return 0;
        }

        // awaryjne odblokowanie: usuwa WYŁĄCZNIE filtry Velivo (po nazwie i podwarstwie); usługa nie założy ich z powrotem
        static int Odblokuj()
        {
            var cfg = Path.Combine(Ochrona.Dir, "ochrona.json");
            try { if (File.Exists(cfg) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(cfg)) is JsonObject j) { j["wlaczona"] = false; File.WriteAllText(cfg, j.ToJsonString()); } } catch (Exception) { }
            Wfp.Usun(); return 0;
        }
    }
}
