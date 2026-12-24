using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // ⏰ alarmy, przypomnienia i minutnik. Każdy jest też zadaniem w Harmonogramie zadań Windows, więc zadzwoni przy zamkniętym Orbicie i może wybudzić komputer.
    // Aplikacja Zegar Windows nie przyjmuje alarmów od innych programów, dlatego nie da się ich wpisać do niej
    public sealed class Budzik
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Nazwa { get; set; } = "";
        public string Kiedy { get; set; } = "";   // raz: chwila zdarzenia „yyyy-MM-ddTHH:mm:ss”; powtarzany: liczy się tylko godzina
        public int Dni { get; set; }   // bity od poniedziałku; 0 = raz
        public int Wczesniej { get; set; }   // przypomnienie: ile minut przed zdarzeniem
        public bool Wlaczony { get; set; } = true;
        public string Rodzaj { get; set; } = "alarm";   // alarm, przypomnienie, minutnik
        internal const string Zapis = "yyyy-MM-ddTHH:mm:ss";
        internal DateTime Chwila { get => DateTime.TryParseExact(Kiedy, Zapis, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.MinValue; set => Kiedy = value.ToString(Zapis, CultureInfo.InvariantCulture); }
        // najbliższy dzwonek po podanej chwili; MaxValue = już nie zadzwoni
        internal DateTime Nastepny(DateTime po)
        {
            if (!Wlaczony || Chwila == DateTime.MinValue) return DateTime.MaxValue; if (Dni == 0) { var c = Chwila.AddMinutes(-Wczesniej); return c > po ? c : DateTime.MaxValue; }
            for (int i = 0; i < 8; i++) { var d = po.Date.AddDays(i); if ((Dni >> (((int)d.DayOfWeek + 6) % 7) & 1) != 0 && d + Chwila.TimeOfDay > po) return d + Chwila.TimeOfDay; } return DateTime.MaxValue;
        }
    }

    static class Budziki
    {
        static readonly object _kl = new object(); internal static string Plik = Path.Combine(Dziennik.Folder, "alarmy.json"); internal static List<Budzik> Lista = new List<Budzik>();
        internal static void Wczytaj()
        {
            lock (_kl) try { if (File.Exists(Plik)) Lista = new JavaScriptSerializer().Deserialize<List<Budzik>>(File.ReadAllText(Plik, Encoding.UTF8))?.Where(b => b?.Id != null && b.Id.All(char.IsLetterOrDigit) && b.Kiedy != null && b.Nazwa != null).ToList() ?? new List<Budzik>(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { Dziennik.Blad(ex, "alarmy"); }
        }
        internal static bool Zapisz()
        {
            lock (_kl) try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); File.WriteAllText(Plik + ".tmp", new JavaScriptSerializer().Serialize(Lista), Encoding.UTF8); if (File.Exists(Plik)) File.Replace(Plik + ".tmp", Plik, null); else File.Move(Plik + ".tmp", Plik); return true; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "alarmy"); return false; }
        }
        // minione jednorazowe znikają po dobie; przypomnienia z minioną datą zostają w kalendarzu przez 60 dni
        internal static void Sprzataj(DateTime t) { foreach (var b in Lista.Where(b => b.Dni == 0 && b.Chwila < t.AddDays(b.Rodzaj == "przypomnienie" ? -60 : -1)).ToList()) { Lista.Remove(b); WWindows(b, false, null); } }

        // ---------- Harmonogram zadań Windows ----------
        internal static Func<string, int> Schtasks = Uruchom; static readonly BlockingKolejka _kolejka = new BlockingKolejka();
        static string Nazwa(Budzik b) => "Velivo Orbit alarm " + b.Id;
        // wykonuje się w tle, po kolei; ok = czy Windows przyjął
        internal static void WWindows(Budzik b, bool jest, Action<bool> ok)
        {
            string n = Nazwa(b), x = jest ? Xml(b, DateTime.Now, Process.GetCurrentProcess().MainModule.FileName) : null; _kolejka.Dodaj(() =>
            {
                if (x == null) { Schtasks("/delete /f /tn \"" + n + "\""); ok?.Invoke(true); return; } string p = Path.Combine(Dziennik.Folder, "alarm-" + b.Id + ".xml"); bool dobrze = false;
                try { Directory.CreateDirectory(Dziennik.Folder); File.WriteAllText(p, x, Encoding.Unicode); dobrze = Schtasks("/create /f /tn \"" + n + "\" /xml \"" + p + "\"") == 0; if (!dobrze) Dziennik.Blad(new InvalidOperationException("schtasks nie przyjął alarmu"), "alarmy"); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "alarmy"); } finally { try { File.Delete(p); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } } ok?.Invoke(dobrze);
            });
        }
        // null = nie ma już kiedy zadzwonić
        internal static string Xml(Budzik b, DateTime teraz, string exe)
        {
            var n = b.Nastepny(teraz); if (n == DateTime.MaxValue) return null; string s = n.ToString(Budzik.Zapis, CultureInfo.InvariantCulture); string[] dni = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            string w = b.Dni == 0 ? "<TimeTrigger><StartBoundary>" + s + "</StartBoundary><EndBoundary>" + n.AddDays(b.Rodzaj == "przypomnienie" ? 7 : 1).ToString(Budzik.Zapis, CultureInfo.InvariantCulture) + "</EndBoundary><Enabled>true</Enabled></TimeTrigger>"
                : "<CalendarTrigger><StartBoundary>" + s + "</StartBoundary><Enabled>true</Enabled><ScheduleByWeek><DaysOfWeek>" + string.Concat(dni.Where((d, i) => (b.Dni >> i & 1) != 0).Select(d => "<" + d + " />")) + "</DaysOfWeek><WeeksInterval>1</WeeksInterval></ScheduleByWeek></CalendarTrigger>";
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Description>Velivo Orbit: " + SecurityElement.Escape(b.Nazwa == "" ? b.Rodzaj : b.Nazwa) + "</Description></RegistrationInfo><Triggers>" + w
                + "</Triggers><Principals><Principal id=\"Author\"><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><StartWhenAvailable>" + (b.Rodzaj == "przypomnienie" ? "true" : "false")
                + "</StartWhenAvailable>" + (b.Dni == 0 ? "<DeleteExpiredTaskAfter>PT0S</DeleteExpiredTaskAfter>" : "") + "<WakeToRun>true</WakeToRun><ExecutionTimeLimit>PT1H</ExecutionTimeLimit><Priority>5</Priority></Settings><Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--alarm " + b.Id + "</Arguments></Exec></Actions></Task>";
        }
        static int Uruchom(string a)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), a) { UseShellExecute = false, CreateNoWindow = true })) { if (!p.WaitForExit(15000)) { p.Kill(); return -1; } return p.ExitCode; } }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is IOException) { Dziennik.Blad(ex, "schtasks"); return -1; }
        }
        // deinstalator: po odinstalowaniu nic nie może dzwonić
        internal static int UsunZWindows() { Wczytaj(); foreach (var b in Lista) Schtasks("/delete /f /tn \"" + Nazwa(b) + "\""); return 0; }
        internal static void Poczekaj() => _kolejka.Poczekaj();

        sealed class BlockingKolejka
        {
            readonly Queue<Action> q = new Queue<Action>(); bool pracuje;
            internal void Dodaj(Action a) { lock (q) { q.Enqueue(a); if (pracuje) return; pracuje = true; } ThreadPool.QueueUserWorkItem(_ => { while (true) { Action x; lock (q) { if (q.Count == 0) { pracuje = false; Monitor.PulseAll(q); return; } x = q.Dequeue(); } try { x(); } catch (Exception ex) { Dziennik.Blad(ex, "alarmy w Windows"); } } }); }
            internal void Poczekaj() { lock (q) for (int i = 0; i < 20 && pracuje; i++) Monitor.Wait(q, 250); }
        }
    }
}
