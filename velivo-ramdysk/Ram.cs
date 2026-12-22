using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using VelivoSaveVault;

namespace VelivoRamDysk
{
    enum Waga { Cicho, Info, Dobrze, Uwaga, Blad }
    interface IEkran { void Odswiez(); void Dziennik(string t, Waga w); }

    sealed class Przegladarka
    {
        public string Nazwa, Proces, Folder, Rodzaj; public string[] Profile = new string[0]; public bool Jest, Dziala, Podlaczona, Pomijana; public int Zajete; public DateTime Ponow; public long WRam;
        public bool Firefox => Rodzaj.StartsWith("firefox"); public bool Jeden => Rodzaj.EndsWith("-jeden");
    }

    // 🧠 RAM-dysk: pamięć podręczna przeglądarek i pliki tymczasowe w pamięci RAM. Hasła, zakładki i profile zostają na SSD.
    // Każda zmiana (przekierowany folder, poprzednie TEMP) jest zapisana w ustawieniach PRZED wykonaniem - wyłączenie cofa dokładnie to, co program zrobił.
    // Program nigdy nie zamyka przeglądarek: gdy któraś działa, czeka, aż użytkownik sam ją zamknie.
    sealed class Ram
    {
        internal static string Dane => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "RAM-dysk");
        static string Plik => Path.Combine(Dane, "ustawienia.json"); internal static string DziennikPlik => Path.Combine(Dane, "dziennik.log");
        static readonly string[] Chromium = { "Cache", "Code Cache", "GPUCache", "Media Cache", "ShaderCache", "GrShaderCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "GraphiteDawnCache", "Shared Dictionary", "optimization_guide_hint_cache_store", "blob_storage", @"Service Worker\CacheStorage" };
        static readonly string[] ChromiumWspolne = { "BrowserMetrics", "Crashpad", "GrShaderCache", "ShaderCache" };
        static readonly string[] Fox = { "cache2", "thumbnails", @"storage\temporary", "shader-cache", "jumpListCache", "minidumps" };   // startupCache zostaje na SSD - w RAM przeglądarka ustawiała dodatki od nowa przy każdym starcie

        readonly IEkran ekran; internal readonly FileLog log = new FileLog(DziennikPlik, 1 << 20); readonly object zamek = new object(); readonly Queue<Action> praca = new Queue<Action>(); readonly AutoResetEvent budzik = new AutoResetEvent(false);
        internal readonly List<Przegladarka> Przegladarki = new List<Przegladarka>();
        internal volatile bool Wlaczony, ZPrzegladarkami, ZTemp, Gotowy, StaryDziala, MaloMiejsca, Zajety; internal volatile string Litera; internal long Wolne, Razem, WTemp;
        string tempByl, tmpByl; readonly Dictionary<string, string> linki = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // folder przeglądarki → folder w RAM
        volatile bool widac; internal bool Widac { set { widac = value; if (value) budzik.Set(); } }

        internal Ram(IEkran e)
        {
            ekran = e; string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ra = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            void P(string n, string p, string f, string r) => Przegladarki.Add(new Przegladarka { Nazwa = n, Proces = p, Folder = f, Rodzaj = r });
            P("Chrome", "chrome", Path.Combine(la, @"Google\Chrome\User Data"), "chromium"); P("Edge", "msedge", Path.Combine(la, @"Microsoft\Edge\User Data"), "chromium"); P("Brave", "brave", Path.Combine(la, @"BraveSoftware\Brave-Browser\User Data"), "chromium"); P("Vivaldi", "vivaldi", Path.Combine(la, @"Vivaldi\User Data"), "chromium");
            P("Opera", "opera", Path.Combine(ra, @"Opera Software\Opera Stable"), "chromium-jeden"); P("Opera GX", "opera", Path.Combine(ra, @"Opera Software\Opera GX Stable"), "chromium-jeden"); P("Chromium", "chromium", Path.Combine(la, @"Chromium\User Data"), "chromium"); P("Firefox", "firefox", Path.Combine(la, @"Mozilla\Firefox\Profiles"), "firefox");
            Wczytaj();
        }

        // ---------- ustawienia ----------
        void Wczytaj()
        {
            var j = Json.LoadObj(Plik); if (j == null) return;
            Wlaczony = Json.Bool(Json.Get(j, "wlaczony"), false); ZPrzegladarkami = Json.Bool(Json.Get(j, "przegladarki"), false); ZTemp = Json.Bool(Json.Get(j, "temp"), false); tempByl = Json.Str(Json.Get(j, "temp-byl"), null); tmpByl = Json.Str(Json.Get(j, "tmp-byl"), null);
            var l = Json.Obj(Json.Get(j, "foldery")); if (l != null) foreach (var x in l) linki[x.Key] = Json.Str(x.Value);
        }
        void Zapisz()
        {
            FileX.EnsureDir(Dane); var j = new Dictionary<string, object> { ["wlaczony"] = Wlaczony, ["przegladarki"] = ZPrzegladarkami, ["temp"] = ZTemp, ["temp-byl"] = tempByl, ["tmp-byl"] = tmpByl, ["foldery"] = linki.ToDictionary(x => x.Key, x => (object)x.Value) };
            if (!Json.Save(Plik, j)) throw new IOException(Tr("nie da się zapisać ustawień programu"));   // bez zapisu nie wolno nic przestawiać
        }
        void Log(string t, Waga w = Waga.Info) { log.Write(t); ekran.Dziennik(t, w); }

        // ---------- wątek roboczy: polecenia po kolei, co 2 s sprawdzenie ----------
        internal void Start() { new Thread(Petla) { IsBackground = true, Name = "RAM-dysk", Priority = ThreadPriority.BelowNormal }.Start(); }
        void Zlec(Action a) { lock (praca) praca.Enqueue(a); Zajety = true; budzik.Set(); }
        void Petla()
        {
            var start = DateTime.UtcNow; bool pierwszy = true;
            while (true)
            {
                Action a = null; lock (praca) if (praca.Count > 0) a = praca.Dequeue();
                try
                {
                    lock (zamek)
                    {
                        if (a != null) a();
                        SprawdzDysk();
                        // po starcie Windows dysk pojawia się z opóźnieniem: do minuty czekam, potem przeglądarki i TEMP wracają na SSD
                        if (Wlaczony && Litera == null && !StaryDziala && (linki.Count > 0 || TempWRam()) && (!pierwszy || (DateTime.UtcNow - start).TotalSeconds > 60)) { Log(Tr("Nie ma dysku w RAM – przeglądarki i TEMP wracają na SSD"), Waga.Uwaga); Odlacz(true); PrzywrocTemp(); }
                        if (Litera != null) pierwszy = false;
                        Utrzymaj();
                    }
                }
                catch (Exception ex) { Log(Tr("Błąd: ") + ex.Message, Waga.Blad); }
                lock (praca) Zajety = praca.Count > 0;
                Gotowy = true; if (widac) ekran.Odswiez(); if (!Zajety) budzik.WaitOne(2000);
            }
        }

        // ---------- dysk ----------
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int QueryDosDevice(string nazwa, StringBuilder cel, int dlugosc);
        // litera dysku w RAM: dysk ImDisk rozpoznany po sterowniku, inaczej po etykiecie „RAMDISK” (wspólne z Save Vault)
        internal static string ZnajdzLitere()
        {
            foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType != DriveType.Network)) { var sb = new StringBuilder(500); if (QueryDosDevice(d.Name.Substring(0, 2), sb, 500) > 0 && sb.ToString().StartsWith(@"\Device\ImDisk", StringComparison.OrdinalIgnoreCase) && d.IsReady) return d.Name.Substring(0, 2); }
            return RamDrive.Letter();
        }
        int nrSprawdzenia;
        void SprawdzDysk()
        {
            if (Litera == null || !Directory.Exists(Litera + "\\")) { var l = ZnajdzLitere(); if (l != null && !Directory.Exists(l + "\\")) l = null; if (l != Litera) { Litera = l; if (l != null) Log(Tr("Dysk w RAM: ") + l, Waga.Dobrze); } }
            if (Litera != null) { var d = new DriveInfo(Litera); Razem = d.TotalSize; Wolne = d.AvailableFreeSpace; }
            var gm = Process.GetProcessesByName("GamingMachine"); bool stary = gm.Length > 0; foreach (var p in gm) p.Dispose();
            if (stary) stary = Json.Bool(Json.Get(Json.LoadObj(@"C:\Scripts\gamingmachine.json"), "ram"), true);
            if (stary != StaryDziala) { StaryDziala = stary; if (stary) Log(Tr("RAM-dysk prowadzi teraz stary Gaming Machine – ten program czeka"), Waga.Uwaga); }
        }
        string Korzen => Litera + @"\BrowserRAM"; string TempRam => Litera + @"\Temp";

        // ---------- polecenia z okna ----------
        internal void Wlacz(bool przegladarki, bool temp) => Zlec(() => { Wlaczony = true; ZPrzegladarkami = przegladarki; ZTemp = temp; Zapisz(); Log(Tr("RAM-dysk włączony"), Waga.Dobrze); });
        internal void Wylacz() => Zlec(() => { Wlaczony = ZPrzegladarkami = ZTemp = false; Zapisz(); PrzywrocTemp(); Log(Tr("RAM-dysk wyłączony"), Waga.Info); });
        internal void UstawPrzegladarki(bool on) => Zlec(() => { ZPrzegladarkami = on; Zapisz(); });
        internal void UstawTemp(bool on) => Zlec(() => { ZTemp = on; Zapisz(); if (!on) PrzywrocTemp(); });
        internal void Zwolnij() => Zlec(() => { long n = Wyczysc(); Log(Tr("Zwolnione w RAM: ") + K.Mb(n), Waga.Dobrze); });

        // stan docelowy osiągany krok po kroku: działająca przeglądarka czeka na zamknięcie, pozostałe od razu
        void Utrzymaj()
        {
            if (!Wlaczony && !widac && linki.Count == 0) return;   // wyłączony i bez okna: nic do pilnowania
            bool co5 = ++nrSprawdzenia % 5 == 1; var procesy = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var p in Process.GetProcesses()) { procesy.Add(p.ProcessName); p.Dispose(); }
            foreach (var b in Przegladarki)
            {
                b.Dziala = procesy.Contains(b.Proces); b.Jest = Directory.Exists(b.Folder); if (!b.Jest) continue;
                if (b.Profile.Length == 0 || co5) b.Profile = Profile(b); b.Pomijana = FileX.IsReparse(b.Folder) || b.Profile.Any(FileX.IsReparse) || Directory.Exists(b.Folder + "_SSD_Backup") || b.Profile.Any(x => Directory.Exists(x + "_SSD_Backup"));   // cały profil w RAM po starym programie - nie ruszam
                bool chce = Wlaczony && ZPrzegladarkami && Litera != null && !StaryDziala && !b.Pomijana;
                if (chce)
                {
                    var plan = Plan(b); foreach (var x in plan) if (linki.ContainsKey(x.Key)) FileX.EnsureDir(x.Value);   // po ponownym uruchomieniu dysk jest pusty, a przekierowanie czeka na swój folder
                    if (b.Dziala) { b.Ponow = DateTime.MinValue; b.Zajete = 0; }
                    else if (DateTime.UtcNow > b.Ponow && plan.Any(x => !linki.TryGetValue(x.Key, out var c) || !c.Equals(x.Value, StringComparison.OrdinalIgnoreCase) || !FileX.IsReparse(x.Key))) Podlacz(b, plan);
                }
                else if (!StaryDziala && !b.Dziala && (!Wlaczony || !ZPrzegladarkami)) Odlacz(false, b);
                b.Podlaczona = linki.Keys.Any(x => FileX.PathEqualsOrUnder(x, b.Folder));
                if (widac && Litera != null) b.WRam = Rozmiar(Path.Combine(Korzen, b.Nazwa));
            }
            if (widac && Litera != null) WTemp = Rozmiar(TempRam);
            if (Wlaczony && ZTemp && Litera != null && !StaryDziala) UstawTempRam();
            bool malo = Litera != null && Razem > 0 && Wolne < Razem / 10;
            if (malo && !MaloMiejsca && Wlaczony && ZPrzegladarkami) { long n = Wyczysc(); Log(Tr("W RAM kończyło się miejsce, zwolnione: ") + K.Mb(n), Waga.Uwaga); }
            MaloMiejsca = malo;
        }
        static long Rozmiar(string d) { long s = 0; if (Directory.Exists(d)) FileX.Walk(d, -1, f => { try { s += f.Length; } catch (IOException) { } }, null); return s; }

        // ---------- przeglądarki ----------
        static string[] Profile(Przegladarka b)
        {
            if (b.Jeden) return new[] { b.Folder }; var l = FileX.SafeDirs(b.Folder).Where(x => !x.EndsWith("_SSD_Backup"));
            return b.Firefox ? l.ToArray() : l.Where(x => Path.GetFileName(x) == "Default" || Path.GetFileName(x).StartsWith("Profile ")).ToArray();
        }
        // folder pamięci podręcznej → jego miejsce w RAM (ten sam układ co stary program - przejmuje jego dysk)
        Dictionary<string, string> Plan(Przegladarka b)
        {
            var l = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in b.Profile) foreach (var c in b.Firefox ? Fox : Chromium) if (Directory.Exists(Path.GetDirectoryName(Path.Combine(p, c)))) l[Path.Combine(p, c)] = Path.Combine(Korzen, b.Nazwa, Path.GetFileName(p), c);
            if (b.Rodzaj == "chromium") foreach (var c in ChromiumWspolne) l[Path.Combine(b.Folder, c)] = Path.Combine(Korzen, b.Nazwa, "__global", c);
            return l;
        }
        void Podlacz(Przegladarka b, Dictionary<string, string> plan)
        {
            foreach (var x in plan) linki[x.Key] = x.Value; Zapisz(); int ok = 0;   // najpierw zapis, co będzie przestawione
            foreach (var x in plan)
            {
                FileX.EnsureDir(x.Value); if (FileX.IsReparse(x.Key)) FileX.RemoveLink(x.Key); else FileX.DeleteTree(x.Key);   // to tylko pamięć podręczna - przeglądarka tworzy ją od nowa
                if (Directory.Exists(x.Key) || !Lacze.Utworz(x.Key, x.Value)) { if (!FileX.IsReparse(x.Key)) { FileX.EnsureDir(x.Key); linki.Remove(x.Key); } } else ok++;
            }
            Zapisz(); int zle = plan.Count - ok; if (zle > 0) b.Ponow = DateTime.UtcNow.AddMinutes(1); if (zle > 0 && zle == b.Zajete) return; b.Zajete = zle;   // zajęty folder: ponowienie po minucie, wpis w dzienniku tylko przy zmianie
            Log(b.Nazwa + (zle == 0 ? Tr(": pamięć podręczna w RAM") : ok > 0 ? Tr(": pamięć podręczna w RAM, foldery zajęte: ") + zle : Tr(": Windows nie pozwolił przenieść pamięci podręcznej, spróbuję za minutę")), zle == 0 ? Waga.Dobrze : ok > 0 ? Waga.Uwaga : Waga.Blad);
        }
        // przekierowanie znika, w jego miejscu zostaje zwykły pusty folder na SSD; b = null - wszystkie
        void Odlacz(bool nawetDzialajace, Przegladarka b = null)
        {
            var l = linki.Where(x => b == null || FileX.PathEqualsOrUnder(x.Key, b.Folder)).ToList(); if (l.Count == 0) return; int zle = 0;
            foreach (var x in l)
            {
                if (!nawetDzialajace && b != null && b.Dziala) return;
                if (FileX.IsReparse(x.Key)) { if (!FileX.RemoveLink(x.Key)) { zle++; continue; } FileX.EnsureDir(x.Key); }
                linki.Remove(x.Key); try { if (Directory.Exists(x.Value)) FileX.DeleteTree(x.Value); } catch (Exception) { }
            }
            Zapisz(); Log((b == null ? Tr("Przeglądarki") : b.Nazwa) + (zle == 0 ? Tr(": pamięć podręczna znów na SSD") : Tr(": nie udało się cofnąć folderów: ") + zle), zle == 0 ? Waga.Info : Waga.Blad);
        }
        // sama pamięć podręczna zamkniętych przeglądarek
        long Wyczysc()
        {
            if (Litera == null) return 0; long przed = new DriveInfo(Litera).AvailableFreeSpace;
            foreach (var x in linki.ToList()) if (!Przegladarki.Any(b => b.Dziala && FileX.PathEqualsOrUnder(x.Key, b.Folder))) { foreach (var f in FileX.SafeFiles(x.Value)) try { File.Delete(f); } catch (Exception) { } foreach (var d in FileX.SafeDirs(x.Value)) FileX.DeleteTree(d); }
            return Math.Max(0, new DriveInfo(Litera).AvailableFreeSpace - przed);
        }

        // ---------- TEMP / TMP ----------
        const string TempZwykly = @"%USERPROFILE%\AppData\Local\Temp";
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, UIntPtr w, string l, uint flagi, uint ms, out UIntPtr wynik);
        static string Env(string n) { using (var k = Registry.CurrentUser.OpenSubKey("Environment")) return k?.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string; }
        static void UstawEnv(string temp, string tmp)
        {
            using (var k = Registry.CurrentUser.CreateSubKey("Environment")) { k.SetValue("TEMP", temp, temp.Contains("%") ? RegistryValueKind.ExpandString : RegistryValueKind.String); k.SetValue("TMP", tmp, tmp.Contains("%") ? RegistryValueKind.ExpandString : RegistryValueKind.String); }
            SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, UIntPtr.Zero, "Environment", 2, 1000, out _);   // nowe programy od razu widzą zmianę
        }
        // TEMP wskazuje na dysk RAM: obecny albo taki, którego już nie ma
        bool TempWRam() { var t = Env("TEMP"); return t != null && t.Length >= 7 && t.Substring(1).Equals(@":\Temp", StringComparison.OrdinalIgnoreCase) && tempByl != null; }
        void UstawTempRam()
        {
            FileX.EnsureDir(TempRam); var t = Env("TEMP"); if (string.Equals(t, TempRam, StringComparison.OrdinalIgnoreCase) && tempByl != null) return;
            bool juz = string.Equals(t, TempRam, StringComparison.OrdinalIgnoreCase);   // ustawił stary program - poprzednie miejsce to zwykłe
            tempByl = juz || t == null ? TempZwykly : t; var m = Env("TMP"); tmpByl = juz || m == null ? TempZwykly : m; Zapisz(); UstawEnv(TempRam, TempRam); Log(Tr("Pliki tymczasowe: ") + TempRam, Waga.Dobrze);
        }
        void PrzywrocTemp()
        {
            if (tempByl == null) return; if (TempWRam()) { UstawEnv(tempByl, tmpByl ?? TempZwykly); FileX.EnsureDir(Environment.ExpandEnvironmentVariables(tempByl)); Log(Tr("Pliki tymczasowe: ") + tempByl); }
            tempByl = tmpByl = null; Zapisz();
        }

        // ---------- koniec pracy ----------
        // zamknięcie programu albo odinstalowanie: wszystko wraca na SSD, ustawienia zostają; przy wyłączaniu Windows przekierowania zostają, gdy program startuje z Windows
        internal void Koniec(bool zostawPrzekierowania)
        {
            if (!Monitor.TryEnter(zamek, 8000)) return;
            try { PrzywrocTemp(); if (!zostawPrzekierowania) Odlacz(true); } catch (Exception ex) { log.Write(ex.Message); }
            // zamek zostaje zajęty: wątek roboczy niczego już nie przestawi z powrotem
        }

        // ---------- tworzenie dysku (AIM Toolkit albo ImDisk): jedno pytanie Windows o zgodę administratora ----------
        internal const string Zadanie = "Velivo RAM-dysk"; internal static string ImDisk => Path.Combine(Environment.SystemDirectory, "imdisk.exe"); internal static bool MaSterownik => Aim() != null || File.Exists(ImDisk);
        // folder AIM Toolkit z wpisu jego instalatora; tylko w Program Files - program uruchamiany przez Windows nie może leżeć tam, gdzie każdy może go podmienić
        internal static string Aim()
        {
            string wpis = null; try { using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AIM-tk")) wpis = k?.GetValue("DisplayIcon") as string; } catch (Exception) { }
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); var f = string.IsNullOrEmpty(wpis) ? Path.Combine(pf, "AIM Toolkit") : Path.GetDirectoryName(wpis.Trim('"').Split(',')[0]);
            return f != null && FileX.PathEqualsOrUnder(f, pf) && File.Exists(Path.Combine(f, "RamDyn.exe")) && File.Exists(Path.Combine(f, "aim_ll.exe")) ? f : null;
        }
        [StructLayout(LayoutKind.Sequential)] sealed class Pamiec { public uint Dl = 64, Zajete; public ulong Ram, Wolny, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Pamiec p);
        internal static int RamGB { get { var p = new Pamiec(); return GlobalMemoryStatusEx(p) ? (int)Math.Round(p.Ram / 1073741824.0) : 0; } }
        internal static bool MojeZadanie() { try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo\RAM-dysk")) return k?.GetValue("dysk") as string == "1"; } catch (Exception) { return false; } }
        // dysk tworzy samo Windows (zadanie systemowe uruchamia wprost imdisk.exe, nie ten program) - jest gotowy przed zalogowaniem
        internal static int AdminUtworz(int gb, string litera)
        {
            if (!MaSterownik || gb < 1 || gb > 256 || litera.Length != 1 || !char.IsLetter(litera[0]) || Directory.Exists(litera + ":\\")) return 2;
            var aim = Aim(); if (aim != null)
            {   // pamięć brana w miarę zapisu i oddawana po skasowaniu plików; dysk trzyma proces RamDyn, więc zadanie działa bez limitu czasu
                int a = UtworzZadanie(Zadanie, ZadanieXml(Akcja(Path.Combine(aim, "RamDyn.exe"), litera + ": " + gb * 1048576L + " -1 0 20 \"/fs:ntfs\" \"RAMDISK\" 512 0", aim), true)); return a != 0 ? a : Uruchom("schtasks.exe", "/run /tn \"" + Zadanie + "\"");
            }
            string arg = "-a -t vm -s " + gb + "G -m " + litera + ": -p \"/fs:ntfs /v:RAMDISK /q /y\""; int w = UtworzZadanie(Zadanie, ZadanieXml(Akcja(ImDisk, arg)));
            return w != 0 ? w : Uruchom("schtasks.exe", "/run /tn \"" + Zadanie + "\"");
        }
        // zadanie systemowe przy starcie Windows, przed zalogowaniem
        internal static string Akcja(string exe, string arg, string folder = null) => "<Exec><Command>" + System.Security.SecurityElement.Escape(exe) + "</Command><Arguments>" + System.Security.SecurityElement.Escape(arg) + "</Arguments>" + (folder == null ? "" : "<WorkingDirectory>" + System.Security.SecurityElement.Escape(folder) + "</WorkingDirectory>") + "</Exec>";
        internal static string ZadanieXml(string akcje, bool ciagle = false) => "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers><BootTrigger/></Triggers><Principals><Principal id=\"a\"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>" + (ciagle ? "PT0S" : "PT2M") + "</ExecutionTimeLimit><Priority>4</Priority></Settings><Actions Context=\"a\">" + akcje + "</Actions></Task>";
        internal static int UtworzZadanie(string nazwa, string tresc)
        {
            var xml = Path.Combine(Path.GetTempPath(), "velivo-zadanie-" + Guid.NewGuid().ToString("N") + ".xml"); File.WriteAllText(xml, tresc, Encoding.Unicode);
            try { return Uruchom("schtasks.exe", "/create /f /tn \"" + nazwa + "\" /xml \"" + xml + "\""); } finally { File.Delete(xml); }
        }
        internal static int AdminUsun(string litera)
        {
            bool jest = litera.Length == 1 && char.IsLetter(litera[0]) && Directory.Exists(litera + ":\\"); var aim = Aim(); int w = 0;
            if (jest) w = DyskModel.Aim(litera + ":") ? aim == null ? 4 : Uruchom(Path.Combine(aim, "aim_ll.exe"), "-D -m " + litera + ":") : Uruchom("imdisk.exe", "-D -m " + litera + ":"); if (w != 0) return w;   // dysk zostaje, więc zadanie też
            Uruchom("schtasks.exe", "/end /tn \"" + Zadanie + "\""); return Uruchom("schtasks.exe", "/delete /f /tn \"" + Zadanie + "\"");
        }
        internal static int Uruchom(string exe, string arg) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), arg) { UseShellExecute = false, CreateNoWindow = true })) { if (p.WaitForExit(60000)) return p.ExitCode; p.Kill(); return 3; } }
        // z okna, poza jego wątkiem; null = udało się
        internal string DyskUtworz(int gb, string litera)
        {
            var b = JakoAdmin("--dysk-utworz " + gb + " " + litera); if (b != null) return b; using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo\RAM-dysk")) k.SetValue("dysk", "1");
            for (int i = 0; i < 60; i++) { if (ZnajdzLitere() != null) { budzik.Set(); return null; } Thread.Sleep(500); }
            return Tr("Windows przyjął polecenie, ale dysk się nie pojawił. Uruchom komputer ponownie i sprawdź.");
        }
        internal string DyskUsun()
        {
            var l = Litera ?? ZnajdzLitere(); if (linki.Count > 0 || tempByl != null) return Tr("Najpierw wyłącz RAM-dysk i zamknij przeglądarki."); var b = JakoAdmin("--dysk-usun " + (l ?? "-").Substring(0, 1)); if (b == null) using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo\RAM-dysk")) k.DeleteValue("dysk", false); return b;
        }
        internal void Odinstaluj() { Koniec(false); if (MojeZadanie()) DyskUsun(); }
        internal static string JakoAdmin(string arg)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, arg) { UseShellExecute = true, Verb = "runas" })) { p.WaitForExit(90000); return p.HasExited && p.ExitCode == 0 ? null : Tr("Windows zgłosił błąd ") + (p.HasExited ? p.ExitCode.ToString() : "–"); } }
            catch (System.ComponentModel.Win32Exception) { return Tr("Bez zgody administratora nie mogę tego zrobić."); }
        }
    }

    // przekierowanie folderu (junction) - bez uprawnień administratora
    static class Lacze
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint dostep, uint wspol, IntPtr sa, uint tryb, uint flagi, IntPtr wzor);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint kod, byte[] we, int weDl, byte[] wy, int wyDl, out int ile, IntPtr o);
        // dokąd prowadzi przekierowanie (także gdy dysku docelowego nie ma); null = nie da się odczytać
        internal static string Cel(string link)
        {
            using (var h = CreateFile(link, 0x80, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero))
            {
                var b = new byte[16384]; if (h.IsInvalid || !DeviceIoControl(h, 0x000900A8, null, 0, b, b.Length, out int n, IntPtr.Zero) || n < 16) return null; uint typ = BitConverter.ToUInt32(b, 0); int od = typ == 0xA0000003u ? 16 : typ == 0xA000000Cu ? 20 : 0;
                int p = BitConverter.ToUInt16(b, 8), dl = BitConverter.ToUInt16(b, 10); if (od == 0 || od + p + dl > n) return null; var t = Encoding.Unicode.GetString(b, od + p, dl); return (t.StartsWith(@"\??\") ? t.Substring(4) : t).TrimEnd('\\');
            }
        }
        internal static bool Utworz(string link, string cel)
        {
            try
            {
                Directory.CreateDirectory(link); byte[] sub = Encoding.Unicode.GetBytes(@"\??\" + cel.TrimEnd('\\') + "\\"), druk = Encoding.Unicode.GetBytes(cel); int dl = 8 + sub.Length + 2 + druk.Length + 2; var b = new byte[8 + dl];
                void W(int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }
                BitConverter.GetBytes(0xA0000003u).CopyTo(b, 0); W(4, dl); W(10, sub.Length); W(12, sub.Length + 2); W(14, druk.Length); sub.CopyTo(b, 16); druk.CopyTo(b, 18 + sub.Length);
                using (var h = CreateFile(link, 0x40000000, 0, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero)) return !h.IsInvalid && DeviceIoControl(h, 0x000900A4, b, b.Length, null, 0, out _, IntPtr.Zero) && FileX.IsReparse(link);
            }
            catch (Exception) { return false; }
        }
    }
}
