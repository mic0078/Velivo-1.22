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
    // 🧱 Usługa „Velivo Privacy – Ochrona” (SYSTEM, start automatyczny, po usłudze filtrów BFE): trzyma Kill Switch w filtrach WFP sesji dynamicznej.
    // Blokada istnieje tylko, dopóki usługa działa: zatrzymanie, awaria (Windows wznawia usługę po 5 s), restart komputera i odinstalowanie zdejmują ją same -
    // żaden filtr nie zostaje w Windows bez programu, który umie go zdjąć.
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
        internal static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo Privacy");   // ustawienia i dziennik usługi (SYSTEM)
        static string Plik => Path.Combine(Dir, "ochrona.json");
        static string Dziennik => Path.Combine(Dir, "ochrona.log");
        static readonly object L = new object();
        static Konfiguracja _k = new Konfiguracja(); static ulong _luid; static int _filtry; static string _blad = "";
        static CancellationTokenSource _cts; static Timer _tim, _tel; static readonly object TL = new object();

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
            }
            catch (Exception ex) { Log("odczyt ustawień: " + ex.Message); }
        }

        static void Zapisz()
        {
            Directory.CreateDirectory(Dir);
            var j = new JsonObject { ["wlaczona"] = _k.Wlaczona, ["lan"] = _k.Lan, ["tunel"] = _k.Tunel,
                ["endpointy"] = new JsonArray(_k.Endpointy.Select(x => (JsonNode)x).ToArray()), ["iptv"] = new JsonArray(_k.Iptv.Select(x => (JsonNode)x).ToArray()) };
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
                    _filtry = Wfp.Zastosuj(Polityka.Zbuduj(_k, luid)); _luid = luid; _blad = "";
                    Log("filtry założone: " + _filtry + ", tunel " + (luid != 0 ? "jest" : "brak (internet zablokowany)") + ", sieć lokalna " + (_k.Lan ? "wprost" : "zablokowana"));
                }
                catch (Exception ex) { _blad = ex.Message; Log("BŁĄD filtrów: " + ex.Message); }
            }
        }

        static void Sprawdz()
        {
            try { if (_k.Wlaczona && (LuidTunelu(_k.Tunel) != _luid || Wfp.Policz() == 0)) Zastosuj(); } catch (Exception ex) { Log("sprawdzenie: " + ex.Message); }   // nowy tunel albo filtry zniknęły (ponowny start usługi filtrów Windows) - od nowa
        }

        internal static void Start()
        {
            Wczytaj(); Log("usługa uruchomiona, wersja " + Wersja + ", ochrona " + (_k.Wlaczona ? "włączona" : "wyłączona"));
            try { var n = Wfp.Usun(); if (n > 0) Log("usunięto pozostałe filtry Velivo (starsza wersja albo poprzednia sesja): " + n); } catch (Exception ex) { Log("sprzątanie filtrów: " + ex.Message); }
            if (_k.Wlaczona) Zastosuj();
            _cts = new CancellationTokenSource();
            NetworkChange.NetworkAddressChanged += (s, e) => Sprawdz();
            _tim = new Timer(_ => Sprawdz(), null, 5000, 10000);
            _tel = new Timer(_ => Telemetrie(), null, 60000, 3600000);   // 🙈 blokada telemetrii: minutę po starcie i co godzinę od nowa (duże aktualizacje Windows ją cofają)
            for (int i = 0; i < 2; i++) _ = Task.Run(() => Serwer(_cts.Token));
        }

        static void Telemetrie()
        {
            try { if (!Telemetria.Wlaczona) return; string b; lock (TL) b = Telemetria.Zastosuj(); if (b.Length > 0) Log("telemetria (ponownie): " + b); } catch (Exception ex) { Log("telemetria: " + ex.Message); }
        }

        internal static void Stop()
        {
            try { _cts?.Cancel(); _tim?.Dispose(); _tel?.Dispose(); } catch (Exception) { }
            lock (L) { Wfp.Zamknij(); _filtry = 0; _luid = 0; }   // koniec sesji = filtry znikają
            Log("usługa zatrzymana – blokada zdjęta");
        }

        static PipeSecurity Zabezpieczenie()
        {
            var ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));   // osoba zalogowana przy tym komputerze (okno programu); konta usług i sieć - nie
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

        static JsonObject Stan(string blad = null)
        {
            var j = new JsonObject { ["ok"] = string.IsNullOrEmpty(blad ?? _blad), ["blad"] = blad ?? _blad, ["wersja"] = Wersja, ["wlaczona"] = _k.Wlaczona, ["filtry"] = _filtry, ["tunel"] = _luid != 0, ["lan"] = _k.Lan };
            try { foreach (var x in Telemetria.Stan()) j[x.Key] = x.Value?.DeepClone(); } catch (Exception) { }
            return j;
        }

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
                    if (k.Tunel.Length == 0 || k.Tunel.Length > 64) return Stan(Tr("nieprawidłowa nazwa tunelu"));
                    if (LuidTunelu(k.Tunel) == 0) return Stan(Tr("tunel „") + k.Tunel + Tr("” nie działa - najpierw włącz VPN (inaczej internet stanąłby od razu)"));
                    lock (L) { _k = k; Zapisz(); }
                    Zastosuj(); return Stan();
                }
                if (op == "wylacz")   // ŚWIADOMA decyzja użytkownika
                {
                    lock (L) { _k.Wlaczona = false; Zapisz(); Wfp.Zamknij(); try { Wfp.Usun(); } catch (Exception) { } _filtry = 0; _luid = 0; _blad = ""; Log("Kill Switch wyłączony świadomie, filtry zdjęte"); }
                    return Stan();
                }
                if (op == "telemetria")   // 🙈 blokada telemetrii Windows (przełącznik w oknie)
                {
                    bool b = (bool?)j["blokuj"] == true; string w;
                    lock (TL) w = b ? Telemetria.Zablokuj() : Telemetria.Przywroc();
                    Log("telemetria " + (b ? "zablokowana" : "przywrócona") + (w.Length > 0 ? " – nie udało się: " + w : ""));
                    var o = Stan(); o["teleBlad"] = w; return o;
                }
                return Stan(Tr("nieznane polecenie"));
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
            catch (Exception ex) { return new JsonObject { ["ok"] = false, ["blad"] = ex is System.TimeoutException || ex is OperationCanceledException ? Tr("usługa ochrony nie odpowiada") : ex.Message, ["brak"] = true }; }
        }

        internal static bool UslugaJest()
        {
            try { using var s = new ServiceController(OchronaUsluga.Nazwa); _ = s.Status; return true; } catch (Exception) { return false; }
        }
    }

    // ---- czynności z prawami administratora: instalacja usługi (instalator), odinstalowanie (deinstalator), awaryjne odblokowanie (okno, menu Start) ----
    internal static class Zarzadzanie
    {
        const string Tunel = "WireGuardTunnel$velivo";
        static bool Admin() { using var i = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); }
        internal static bool JestAdmin => Admin();
        static string Wg => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WireGuard", "wireguard.exe");
        static string _raport;   // odinstalowanie: przebieg kroków (plik w %TEMP%, deinstalator pokazuje go przy błędzie)
        static void Raport(string t) { try { File.AppendAllText(_raport, DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine); } catch (Exception) { } }

        static string Uruchom(string exe, string arg, int ms = 30000)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                var o = p.StandardOutput.ReadToEndAsync(); p.WaitForExit(ms); return o.Wait(1000) ? o.Result : "";
            }
            catch (Exception ex) { return ex.Message; }
        }
        static int Sc(string arg) { try { using var p = Process.Start(new ProcessStartInfo("sc.exe", arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); p.StandardOutput.ReadToEnd(); p.WaitForExit(30000); return p.ExitCode; } catch (Exception) { return -1; } }
        static bool Jest(string usluga) { try { using var s = new ServiceController(usluga); _ = s.Status; return true; } catch (Exception) { return false; } }
        static ServiceControllerStatus Stan(string usluga) { try { using var s = new ServiceController(usluga); return s.Status; } catch (Exception) { return ServiceControllerStatus.Stopped; } }
        static bool Zatrzymaj(string usluga)
        {
            if (!Jest(usluga)) return true;
            Sc("stop \"" + usluga + "\"");
            for (int i = 0; i < 60 && Stan(usluga) != ServiceControllerStatus.Stopped; i++) Thread.Sleep(500);
            return Stan(usluga) == ServiceControllerStatus.Stopped;
        }
        static bool Usun(string usluga)
        {
            if (!Jest(usluga)) return true;
            Sc("config \"" + usluga + "\" start= disabled");   // nie wróci sama w trakcie usuwania (akcje po awarii)
            Zatrzymaj(usluga); Sc("delete \"" + usluga + "\"");
            for (int i = 0; i < 20 && Jest(usluga); i++) Thread.Sleep(500);
            return !Jest(usluga);
        }
        static bool TunelJest() => Jest(Tunel) || NetworkInterface.GetAllNetworkInterfaces().Any(n => n.Name == Vpn.Nazwa && n.OperationalStatus == OperationalStatus.Up);   // działający tunel; nieobecna karta „velivo”, którą Windows jeszcze wylicza, ruchu nie prowadzi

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
                    case "--zainstaluj": return Instaluj();
                    case "--odinstaluj": return Odinstaluj();
                    case "--odblokuj": return Odblokuj();
                }
            }
            catch (Exception ex) { try { Directory.CreateDirectory(Ochrona.Dir); File.AppendAllText(Path.Combine(Ochrona.Dir, "ochrona.log"), DateTime.Now + "  " + args[0] + ": " + ex.Message + Environment.NewLine); } catch (Exception) { } return 1; }
            return 2;
        }

        // instalator (prawa administratora): usługa działa wprost z folderu programu w Program Files (zwykły użytkownik nie podmieni pliku uruchamianego jako SYSTEM)
        static int Instaluj()
        {
            var exe = Environment.ProcessPath;
            if (!exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase)) return 6;
            Zatrzymaj(OchronaUsluga.Nazwa);   // także usługa starszej wersji (jej pliki w Program Files\Velivo Privacy Ochrona muszą się zwolnić)
            Starsza();
            var bin = "\"\\\"" + exe + "\\\" --ochrona\"";
            bool jest = Jest(OchronaUsluga.Nazwa);
            if (jest) { Sc("config " + OchronaUsluga.Nazwa + " binPath= " + bin + " start= auto depend= BFE"); }
            else if (Sc("create " + OchronaUsluga.Nazwa + " binPath= " + bin + " start= auto depend= BFE DisplayName= \"Velivo Privacy – Ochrona\"") != 0) return 3;
            Sc("failure " + OchronaUsluga.Nazwa + " reset= 86400 actions= restart/5000/restart/5000/restart/5000");
            Sc("description " + OchronaUsluga.Nazwa + " \"Kill Switch Velivo Privacy: blokuje internet poza tunelem VPN, dopóki ta usługa działa (zatrzymanie, restart i odinstalowanie zdejmują blokadę).\"");
            return Sc("start " + OchronaUsluga.Nazwa) == 0 ? 0 : 4;
        }

        // 🧹 resztki starszej wersji (instalacja na koncie użytkownika, filtry trwałe i startowe, kopia usługi w Program Files)
        static void Starsza()
        {
            try { var n = Wfp.Usun(); if (n > 0) File.AppendAllText(Path.Combine(Ochrona.Dir, "ochrona.log"), DateTime.Now + "  instalacja: usunięto filtry starszej wersji: " + n + Environment.NewLine); } catch (Exception) { }
            var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var d in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo Privacy Ochrona"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "Privacy"), Path.Combine(lad, "Programs", "Velivo Privacy") })
                try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception) { }
            try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true); if ((k?.GetValue("VelivoPrivacy") as string ?? "").Contains(@"\Programs\Velivo Privacy\")) k.DeleteValue("VelivoPrivacy", false); } catch (Exception) { }
            try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7A1D3E55-2B94-4C61-9F08-VELIVOPRIVCY}_is1", false); } catch (Exception) { }
            try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\Velivo\Programy\VelivoPrivacy", false); } catch (Exception) { }
        }

        // 🧹 odinstalowanie (deinstalator, przed usunięciem plików): po kolei, każdy krok SPRAWDZONY. Kod 0 = w Windows nie zostało nic z Velivo Privacy;
        // inny kod = deinstalator przerywa i zostawia program (z nim „Odblokuj internet”), zamiast usunąć narzędzie i zostawić blokadę.
        static int Odinstaluj()
        {
            _raport = Path.Combine(Path.GetTempPath(), "Velivo-Privacy-odinstalowanie.txt");
            try { File.WriteAllText(_raport, "Velivo Privacy – odinstalowanie " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + Environment.NewLine); } catch (Exception) { }
            int kod = 0;
            foreach (var p in Process.GetProcessesByName("VelivoPrivacy")) if (p.Id != Environment.ProcessId) try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
            Raport(Tr("1/6 Okno programu zamknięte (nic nie włączy ochrony w trakcie usuwania)."));

            bool u = Usun(OchronaUsluga.Nazwa);
            Raport(Tr("2/6 Usługa ochrony (Kill Switch): ") + (u ? Tr("usunięta – jej filtry zniknęły razem z nią") : Tr("NIE dała się usunąć")));
            if (!u) kod = 10;

            int zost = -1;
            try { Wfp.Usun(); zost = Wfp.Policz(); } catch (Exception ex) { Raport("   filtry: " + ex.Message); }
            Raport(Tr("3/6 Filtry blokady Velivo w Windows: ") + (zost == 0 ? Tr("brak") : zost < 0 ? Tr("NIE udało się sprawdzić") : Tr("ZOSTAŁO ") + zost));
            if (zost != 0 && kod == 0) kod = 11;

            if (File.Exists(Wg) && Jest(Tunel)) Uruchom(Wg, "/uninstalltunnelservice " + Vpn.Nazwa);   // tylko gdy jest - inaczej wireguard.exe pokazuje okienko błędu
            Usun(Tunel);

            // WireGuard: usuwany, gdy zainstalował go Velivo Privacy (znak) albo nikt inny go nie używa – brak innych tuneli i własnych konfiguracji w aplikacji WireGuard
            // (WireGuard ze starszej wersji Privacy nie ma znaku); cudzy VPN zostaje nietknięty. Razem z nim Windows usuwa sterownik i karty „velivo”.
            bool nasz = File.Exists(Vpn.ZnakWireGuard), inne = false;
            try { inne = ServiceController.GetServices().Any(x => x.ServiceName.StartsWith("WireGuardTunnel$", StringComparison.OrdinalIgnoreCase)); } catch (Exception) { }
            var konfig = Path.Combine(Path.GetDirectoryName(Wg), "Data", "Configurations");
            bool cudze = false; try { cudze = Directory.Exists(konfig) && Directory.EnumerateFiles(konfig).Any(f => !Path.GetFileName(f).StartsWith(Vpn.Nazwa + ".", StringComparison.OrdinalIgnoreCase)); } catch (Exception) { cudze = true; }
            var msi = WireGuardKod();
            if (msi != null && !inne && (nasz || !cudze))
            {
                if (File.Exists(Wg) && Jest("WireGuardManager")) Uruchom(Wg, "/uninstallmanagerservice");
                Uruchom("msiexec.exe", "/x " + msi + " /qn /norestart", 180000);
                Raport(Tr("4/6 WireGuard: ") + (WireGuardKod() == null ? Tr("odinstalowany (razem ze sterownikiem)") : Tr("NIE odinstalował się – usuń go w Ustawieniach → Aplikacje (nie blokuje internetu)")));
            }
            else Raport(Tr("4/6 WireGuard: ") + (msi == null ? Tr("nie jest zainstalowany") : inne ? Tr("zostaje (są inne tunele WireGuard)") : Tr("zostaje (masz w nim własne połączenia)")));

            for (int i = 0; i < 30 && TunelJest(); i++) Thread.Sleep(500);
            bool t = !TunelJest();
            Raport(Tr("5/6 Tunel VPN „") + Vpn.Nazwa + "”: " + (t ? Tr("usunięty (Windows wraca do zwykłego łącza i DNS)") : Tr("NIE zniknął")));
            if (!t && kod == 0) kod = 12;

            if (Telemetria.Wlaczona) { var w = Telemetria.Przywroc(); Raport(Tr("   Telemetria Windows: ") + (w.Length == 0 ? Tr("przywrócona do stanu sprzed blokady") : Tr("częściowo przywrócona – nie udało się: ") + w)); }
            try { Directory.Delete(Ochrona.Dir, true); } catch (Exception) { }
            Uruchom("ipconfig", "/flushdns");
            bool net = false; try { using var c = new System.Net.Sockets.TcpClient(); net = c.ConnectAsync("1.1.1.1", 443).Wait(5000) && c.Connected; } catch (Exception) { }
            bool dns = false; try { dns = System.Net.Dns.GetHostAddresses("www.microsoft.com").Length > 0; } catch (Exception) { }
            Raport(Tr("6/6 Internet: ") + (net ? Tr("działa") : Tr("nie odpowiada")) + Tr(", nazwy stron (DNS): ") + (dns ? Tr("działają") : Tr("nie działają")) + (net && dns ? "" : Tr(" – BRAK INTERNETU: Velivo Privacy nie zostawił już nic w Windows; sprawdź kabel / Wi-Fi albo uruchom komputer ponownie")));
            Raport(kod == 0 ? Tr("Gotowe – z Windows usunięto wszystko, co założył Velivo Privacy.") : Tr("PRZERWANE (kod ") + kod + Tr(") – program zostaje, żeby można było zdjąć blokadę („Velivo Privacy – odblokuj internet” w menu Start) i spróbować ponownie."));
            return kod;
        }

        static string WireGuardKod()
        {
            foreach (var g in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                try
                {
                    using var u = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(g); if (u == null) continue;
                    foreach (var n in u.GetSubKeyNames()) { using var k = u.OpenSubKey(n); if ((k?.GetValue("DisplayName") as string) == "WireGuard" && n.StartsWith("{")) return n; }
                }
                catch (Exception) { }
            return null;
        }

        // 🆘 awaryjne odblokowanie: usługa zatrzymana (filtry znikają z jej sesją), Kill Switch zapisany jako wyłączony, pozostałe filtry Velivo usunięte, usługa wraca bez blokady
        static int Odblokuj()
        {
            Zatrzymaj(OchronaUsluga.Nazwa);
            var cfg = Path.Combine(Ochrona.Dir, "ochrona.json");
            try { if (File.Exists(cfg) && JsonNode.Parse(File.ReadAllText(cfg)) is JsonObject j) { j["wlaczona"] = false; File.WriteAllText(cfg, j.ToJsonString()); } } catch (Exception) { }
            Wfp.Usun();
            if (Jest(OchronaUsluga.Nazwa)) Sc("start " + OchronaUsluga.Nazwa);
            return Wfp.Policz() == 0 ? 0 : 11;
        }
    }
}
