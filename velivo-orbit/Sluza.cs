using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚪 śluza: mały proces z uprawnieniami administratora, który wykonuje tylko kilka poleceń Orbita: wyłącznik sieci, osłona programów i stron w nich, liczenie ruchu aplikacji, koniec. Windows pyta o zgodę raz, przy pierwszym użyciu.
    // Trzyma filtry wyłącznika, więc żyje także bez Orbita; gdy sieć jest włączona i nikt nic nie chce przez 10 minut, sama się kończy. Działa z własnej kopii pliku, dlatego nie przeszkadza instalatorowi
    static class Sluza
    {
        const int Wersja = 3; static int wersja; static int Trzeba(string co) => co == "OKNO" ? 3 : 2; static string dane; const string Nazwa = "Velivo.Orbit.Sluza", Zadanie = "Velivo Orbit pomocnik";   // śluza przeżywa aktualizację Orbita, więc starsza ustępuje nowej
        // zgoda raz na zawsze (właściciel 2026-12-28): pomocnik leży w Program Files, gdzie bez administratora nikt go nie podmieni, i rusza z Windows zadaniem o wyższych prawach
        static string FolderStaly => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo Orbit"); static string PlikStaly => Path.Combine(FolderStaly, "VelivoOrbitSluza.exe"); internal static Func<bool> Stala = () => File.Exists(PlikStaly); static string Rura => Nazwa + "." + Process.GetCurrentProcess().SessionId;
        static readonly object _kl = new object(); static NamedPipeServerStream rura; static StreamWriter pisz; static BlockingCollection<string> odpowiedzi;
        internal static int Stan { get; private set; } internal static DateTime Od { get; private set; } internal static event Action<bool> Zmiana;   // true = śluza znikła sama i sieć wróciła bez polecenia
        internal static Func<string[], string> Proba = null;   // zamiast śluzy, w testach

        // ---------- strona Orbita ----------
        internal static bool Dziala() { try { using (Mutex.OpenExisting(Nazwa)) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } catch (UnauthorizedAccessException) { return true; } }
        // po starcie Orbita: wyłącznik mógł zostać włączony wcześniej
        internal static void Dolacz() { if (Dziala()) ThreadPool.QueueUserWorkItem(_ => { try { lock (_kl) Polacz(8000, null); } catch (Exception ex) { Dziennik.Blad(ex, "śluza"); } }); }

        // w tle, nigdy w wątku okna. null = zrobione, inaczej powód słowami
        internal static string Zrob(params string[] co)
        {
            if (Proba != null) { dane = null; var x = Proba(co); if (x != null && x.StartsWith("DANE", StringComparison.Ordinal)) { dane = x.Substring(4); return null; } if (x == null && co[0] == "SIEC") Nowy(int.Parse(co[1]), DateTime.Now, false); return x; }
            lock (_kl) try
            {
                if (rura?.IsConnected != true && !Polacz(8000, Dziala() ? (Action)null : Uruchom)) return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz");
                if (wersja < Trzeba(co[0]) && co[0] != "KONIEC" && !Wymien()) return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz"); while (odpowiedzi.TryTake(out var _)) { } pisz.WriteLine(string.Join("\t", co)); if (!odpowiedzi.TryTake(out var o, 60000)) return Tr("Windows nie odpowiedział na czas. Spróbuj jeszcze raz"); return Przyjmij(o);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return Tr("Bez zgody Windows nic się nie zmieniło"); }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) { Dziennik.Blad(ex, "śluza"); return ex.Message; }
        }
        // pytanie o dane nigdy nie prosi o zgodę; stałego pomocnika, który przestał działać, budzi zadaniem Windows najwyżej co pół minuty. null = nikt nie liczy
        static int budzony = Environment.TickCount - 30000;
        internal static string Zapytaj(string co) { if (Proba == null && rura?.IsConnected != true && !Dziala()) { if (Stala() && unchecked(Environment.TickCount - budzony) >= 30000) { budzony = Environment.TickCount; Zadania("/Run /TN \"" + Zadanie + "\""); } return null; } lock (_kl) { dane = null; return Zrob(co) == null ? dane : null; } }
        // przestawia widżet programu, który działa jako administrator. Bez zgody rusza tylko pomocnik, który już ma prawa; „ZGODA” = trzeba o nią zapytać
        internal static string Okno(IntPtr h, int x, int y, int wierzch, bool zgoda)
        {
            var co = new[] { "OKNO", h.ToInt64().ToString(), x.ToString(), y.ToString(), wierzch.ToString() }; if (Proba == null && !zgoda) lock (_kl) try
            {
                if (rura?.IsConnected != true)
                {
                    if (!Dziala()) { if (!Stala() || unchecked(Environment.TickCount - budzony) < 30000 && wersja == 0) return "ZGODA"; budzony = Environment.TickCount; Zadania("/Run /TN \"" + Zadanie + "\""); for (int i = 0; i < 50 && !Dziala(); i++) Thread.Sleep(100); if (!Dziala()) return "ZGODA"; }
                    if (!Polacz(8000, null)) return "ZGODA";
                }
                if (wersja < Trzeba("OKNO")) return "ZGODA";
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) { Dziennik.Blad(ex, "śluza: widżet"); return "ZGODA"; }
            return Zrob(co);
        }
        // nowa śluza przejmuje wyłącznik po starej: sieć wraca tylko na chwilę zgody Windows
        static bool Wymien()
        {
            int s = Stan; pisz.WriteLine("KONIEC"); odpowiedzi.TryTake(out var _, 5000); for (int i = 0; i < 50 && Dziala(); i++) Thread.Sleep(100); if (Dziala()) return false; Thread.Sleep(300); if (!Polacz(8000, UruchomZgoda)) return false; if (s == 0) return true;
            while (odpowiedzi.TryTake(out var _)) { } pisz.WriteLine("SIEC\t" + s); return odpowiedzi.TryTake(out var o, 30000) && Przyjmij(o) == null;
        }
        static int Zadania(string arg) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arg) { UseShellExecute = false, CreateNoWindow = true })) { if (!p.WaitForExit(10000)) { p.Kill(); return -1; } return p.ExitCode; } }
        static void Uruchom() { if (Stala() && Zadania("/Run /TN \"" + Zadanie + "\"") == 0) { for (int i = 0; i < 50; i++) { if (Dziala()) return; Thread.Sleep(100); } } UruchomZgoda(); }
        // z uprawnieniami rusza zwykły plik poza folderem programu: tak samo działa z instalatora i z paczki ze sklepu
        internal static string Kopia() { var kopia = Path.Combine(Dziennik.Folder, "VelivoOrbitSluza.exe"); Directory.CreateDirectory(Dziennik.Folder); try { File.Copy(typeof(Sluza).Assembly.Location, kopia, true); } catch (IOException) when (File.Exists(kopia)) { } return Paczka.Naprawde(kopia); }   // działająca śluza trzyma swój plik
        static void UruchomZgoda()
        {
            using (Process.Start(new ProcessStartInfo(Kopia(), "--sluza " + Rura) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) { }
        }
        static bool Polacz(int ms, Action uruchom)
        {
            rura?.Dispose(); var r = rura = new NamedPipeServerStream(Rura, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous); var o = odpowiedzi = new BlockingCollection<string>(); IAsyncResult a = null;
            try { a = r.BeginWaitForConnection(null, null); uruchom?.Invoke(); if (!a.AsyncWaitHandle.WaitOne(uruchom == null ? ms : 20000)) { r.Dispose(); rura = null; return false; } r.EndWaitForConnection(a); } catch { r.Dispose(); rura = null; throw; }
            pisz = new StreamWriter(r, new UTF8Encoding(false)) { AutoFlush = true };
            new Thread(() => { try { using (var c = new StreamReader(r, Encoding.UTF8)) for (string l; (l = c.ReadLine()) != null;) o.Add(l); } catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException) { } if (ReferenceEquals(rura, r)) { r.Dispose(); if (Stan != 0) Nowy(0, DateTime.Now, true); } }) { IsBackground = true, Name = "śluza" }.Start();
            if (!o.TryTake(out var pierwsza, 8000)) return false; Przyjmij(pierwsza); return true;
        }
        static string Przyjmij(string o)
        {
            var c = o.Split('\t'); if (c.Length >= 3 && int.TryParse(c[1], out int s) && long.TryParse(c[2], out long t)) Nowy(s, new DateTime(t, DateTimeKind.Utc).ToLocalTime(), false); if (c[0] == "OK") { wersja = c.Length > 3 && int.TryParse(c[3], out int v) ? v : 1; if (c.Length > 4) dane = c[4]; } return c[0] == "OK" ? null : c.Length > 3 ? c[3] : o;
        }
        static void Nowy(int s, DateTime od, bool sama) { bool inny = Stan != s; Stan = s; Od = od; if (inny) Zmiana?.Invoke(sama); }

        // instalator przed odinstalowaniem: sieć wraca, śluza się kończy
        internal static int Zakoncz() { if (Stala()) Zrob("NIESTALE"); else if (Dziala()) Zrob("KONIEC"); return 0; }

        // ---------- śluza ----------
        static void Zainstaluj(string sid)
        {
            Directory.CreateDirectory(FolderStaly); var ja = typeof(Sluza).Assembly.Location; if (!ja.Equals(PlikStaly, StringComparison.OrdinalIgnoreCase)) File.Copy(ja, PlikStaly, true); if (sid == null) return;
            // ruch aplikacji widzą tylko administrator i właściciel konta, nie inne osoby korzystające z komputera
            var f = Directory.CreateDirectory(Path.Combine(FolderStaly, "ruch")); var a = new System.Security.AccessControl.DirectorySecurity(); a.SetAccessRuleProtection(true, false); foreach (var kto in new[] { new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) }) a.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(kto, System.Security.AccessControl.FileSystemRights.FullControl, System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit, System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow)); f.SetAccessControl(a);
            var x = Path.Combine(FolderStaly, "zadanie.xml"); File.WriteAllText(x, Xml(sid, PlikStaly), Encoding.Unicode); int k = Zadania("/Create /TN \"" + Zadanie + "\" /XML \"" + x + "\" /F"); File.Delete(x); if (k != 0) { File.Delete(PlikStaly); throw new InvalidOperationException("schtasks " + k); }
        }
        internal static string Xml(string sid, string exe) => "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Author>Velivo Labs - MichAel</Author><Description>Velivo Orbit</Description></RegistrationInfo><Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId></LogonTrigger></Triggers><Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings><Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(exe) + "</Command><Arguments>--sluza *</Arguments></Exec></Actions></Task>";
        // działający program nie usunie własnego pliku, więc folder znika chwilę po nim
        static void Odinstaluj() { Zadania("/Delete /TN \"" + Zadanie + "\" /F"); if (Directory.Exists(FolderStaly)) Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 4 127.0.0.1 >nul & rd /s /q \"" + FolderStaly + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory }).Dispose(); }
        internal static int Praca(string nazwa)
        {
            if (nazwa == "*") nazwa = Rura;
            using (var jeden = new Mutex(true, Nazwa, out bool pierwsza)) using (var kto = WindowsIdentity.GetCurrent())
            {
                if (!pierwsza || !new WindowsPrincipal(kto).IsInRole(WindowsBuiltInRole.Administrator)) return 1; long od = DateTime.UtcNow.Ticks; int bez = 0; bool stala = Stala(), koniec = false; void Licz() => RuchAplikacji.Start(Path.Combine(FolderStaly, "ruch", kto.User.Value + ".json"));
                try
                {
                if (stala) { try { Zainstaluj(null); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } Licz(); }
                while (true) using (var r = new NamedPipeClientStream(".", nazwa, PipeDirection.InOut, PipeOptions.Asynchronous))
                {
                    try { r.Connect(20); } catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException) { if (!stala && OdcieciaSieci.Stan == 0 && ++bez > 10) return 0; Thread.Sleep(1500); continue; }
                    bez = 0; try
                    {
                        var c = new StreamReader(r, Encoding.UTF8); var p = new StreamWriter(r, new UTF8Encoding(false)) { AutoFlush = true }; string blad = null; try { OdcieciaSieci.Sprawdz(); } catch (InvalidOperationException ex) { blad = ex.Message; }
                        void Odp(string b, string d = null) => p.WriteLine((b == null ? "OK" : "BLAD") + "\t" + OdcieciaSieci.Stan + "\t" + od + (b == null ? "\t" + Wersja + (d == null ? "" : "\t" + d) : "\t" + b.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '))); Odp(blad);
                        while (true)
                        {
                            var czeka = c.ReadLineAsync(); while (!czeka.Wait(600000)) if (!stala && OdcieciaSieci.Stan == 0) return 0; if (czeka.Result == null) break; var x = czeka.Result.Split('\t'); if (x[0] == "KONIEC" || x[0] == "NIESTALE") { OdcieciaSieci.Ustaw(0); if (x[0] == "NIESTALE") { koniec = true; RuchAplikacji.Koniec(); Odinstaluj(); } Odp(null); return 0; }
                            try { if (x[0] == "SIEC") { int s = Math.Max(0, Math.Min(2, int.Parse(x[1]))); OdcieciaSieci.Ustaw(s); od = DateTime.UtcNow.Ticks; } else if (x[0] == "TARCZA") Zapora.Ustaw(Math.Max(0, Math.Min(2, int.Parse(x[1]))), x.Skip(2).Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(f))); else if (x[0] == "STRONY") SilnikStron.Ustaw(x[1], Math.Max(0, Math.Min(2, int.Parse(x[2]))), x.Skip(3)); else if (x[0] == "OKNO") { var h = new IntPtr(long.Parse(x[1])); if (Przestrzen.JestWidzetem(h)) { Przestrzen.PrzestawOkno(h, int.Parse(x[2]), int.Parse(x[3])); if (x[4] != "0") Przestrzen.Wierzch(h, x[4] == "1"); } } else if (x[0] == "STALE") { Zainstaluj(x[1]); stala = true; Licz(); } Odp(null, x[0] == "RUCH" ? RuchAplikacji.Wszystko() : x[0] == "TERAZ" ? RuchAplikacji.Chwila() : null); }
                            catch (Exception ex) { Odp(ex.GetBaseException().Message); }
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is AggregateException || ex is ObjectDisposedException) { }   // Orbit zamknięty w trakcie: przy włączonym wyłączniku czekamy na jego powrót
                    if (!stala && OdcieciaSieci.Stan == 0) return 0;
                }
                }
                finally { if (!koniec) RuchAplikacji.Koniec(); }
            }
        }
    }
}
