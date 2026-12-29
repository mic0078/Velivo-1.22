using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using Velivo;

namespace VelivoOrbit
{
    // 🚀 start razem z Windows, przed innymi programami: zadanie Windows „przy logowaniu” rusza od razu, a zwykły autostart (Run) Windows celowo opóźnia i miesza kolejność.
    // Gdy administrator nie pozwala na zadania - zwykły autostart. Bez zmian w powłoce Windows: gdyby Orbit nie ruszył, jest zwykły pulpit.
    static class Start
    {
        const string Nazwa = "Velivo Orbit", Wpis = "VelivoOrbit";
        static string Ja => Process.GetCurrentProcess().MainModule.FileName;

        static int Zadania(string arg)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = false })) { if (!p.WaitForExit(10000)) { p.Kill(); return -1; } return p.ExitCode; } }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { Dziennik.Blad(ex, "schtasks"); return -1; }
        }
        internal static bool Wlaczony() => Paczka.Jest ? StartZWindows.Wlaczony(Wpis) : Zadania("/Query /TN \"" + Nazwa + "\"") == 0 || StartZWindows.Wlaczony(Wpis);

        // zwraca, co naprawdę jest włączone: 0 nic, 1 od razu przy logowaniu, 2 zwykły autostart
        internal static int Ustaw(bool tak)
        {
            if (Paczka.Jest) { StartZWindows.Ustaw(Wpis, tak ? "" : null); return tak && StartZWindows.Wlaczony(Wpis) ? 2 : 0; }   // ze sklepu: zadanie startowe paczki, bez pierwszeństwa przed innymi
            StartZWindows.Ustaw(Wpis, null); Zadania("/Delete /TN \"" + Nazwa + "\" /F"); if (!tak) return 0;
            var f = Path.Combine(Path.GetTempPath(), "velivo-orbit-start.xml"); int k = -1;
            try { File.WriteAllText(f, Xml(WindowsIdentity.GetCurrent().Name, Ja), Encoding.Unicode); k = Zadania("/Create /TN \"" + Nazwa + "\" /XML \"" + f + "\" /F"); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "zadanie startowe"); } finally { try { File.Delete(f); } catch (IOException) { } }
            if (k == 0) return 1; Dziennik.Blad(new InvalidOperationException("kod " + k), "zadanie startowe - zostaje zwykły autostart"); StartZWindows.Ustaw(Wpis, "\"" + Ja + "\" --start"); return StartZWindows.Wlaczony(Wpis) ? 2 : 0;
        }
        // tylko dla tego użytkownika, bez podwyższonych praw, także na baterii, bez limitu czasu, zwykły priorytet (domyślnie zadania mają obniżony)
        internal static string Xml(string kto, string exe) => "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Author>Velivo Labs - MichAel</Author><Description>Velivo Orbit</Description></RegistrationInfo><Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(kto) + "</UserId></LogonTrigger></Triggers><Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(kto) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings><Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--start</Arguments></Exec></Actions></Task>";
    }
}
