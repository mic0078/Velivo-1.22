using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace VelivoApo
{
    // 🧪 PRÓBA: własny filtr dźwięku Velivo (APO) wpięty w prawdziwe głośniki - bez VB-CABLE. Wszystko z kopią i przywracaniem.
    static class Program
    {
        [STAThread]
        static void Main()
        {
            if (!Environment.Is64BitProcess) { MessageBox.Show("Ten instalator musi działać jako program 64-bitowy (zbuduj go jeszcze raz: zbuduj-apo.ps1).", "Velivo – filtr dźwięku"); return; }   // 32 bity: inny rejestr - nic by nie zadziałało
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("--usun-wszystkie"))
            {   // odinstalowanie Audio Balance: filtr wypięty wszędzie, ustawienia dźwięku jak przed wpięciem
                foreach (var u in Filtr.Urzadzenia().Where(Filtr.Wpiety)) try { Filtr.Usun(u); } catch (Exception) { }
                return;
            }
            if (args.Contains("--wszystkie"))
            {   // z Audio Balance: bez okna - filtr we wszystkie głośniki; wynik słowami tylko przy błędzie
                var dll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VelivoApo.dll"); if (!File.Exists(dll)) dll = Path.Combine(Filtr.Folder, "VelivoApo.dll");
                Filtr.Raport("start wpinania we wszystkie wyjścia (" + dll + ")");
                try
                {   // jeden krok, bez restartu komputera: stary Audio Balance zamknięty, Windows z kabla na prawdziwe urządzenie, VB-CABLE odinstalowany po cichu, filtr we wszystkie wyjścia
                    foreach (var p in Process.GetProcessesByName("VelivoAudioBalance")) try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
                    Filtr.ZKabla();   // VB-CABLE zostaje, dopóki filtr nie zadziała na tym komputerze (powrót bez reinstalacji)
                    var t = Filtr.WepnijWszystkie(dll); if (t.Contains("Nie udało się") || t.Contains("nigdzie")) MessageBox.Show(t, "Velivo – filtr dźwięku");
                }
                catch (Exception ex) { Filtr.Raport("błąd: " + ex.Message); MessageBox.Show("Filtr Velivo nie został wpięty: " + ex.Message, "Velivo – filtr dźwięku"); }
                return;
            }
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) => { MessageBox.Show(e.Exception.Message, "Velivo – filtr dźwięku"); e.Handled = true; };
            app.Run(new Okno());
        }
    }

    sealed class Urz { public string Klucz, Nazwa; public override string ToString() => Nazwa; }

    static class Filtr
    {
        internal const string Clsid = "{373FF687-DF27-456F-8B4A-D4CB287AD4D1}";
        const string IidApo = "{FD7F2B29-24D0-4B5C-B177-592C39F9CA10}";   // IAudioProcessingObject
        const string Render = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
        const string Fx = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}";   // PKEY_FX_*: 5 = strumień (SFX), 6 = tryb (MFX), 7 = urządzenie (EFX)
        const string Tryby = "{d3993a3f-99c2-4402-b5ec-a92a0367664b}";   // PKEY_*_ProcessingModes_Supported_For_Streaming (5 SFX, 7 EFX)
        const string BezEfektow = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";   // „Wyłącz wszystkie efekty dźwięku” w Windows (1 = filtry nie działają)
        const string TrybDomyslny = "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}";
        internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo", "APO");
        static string Kopie => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "APO");

        // głośniki, słuchawki, HDMI - aktywne urządzenia odtwarzania (bez wirtualnych kabli)
        internal static List<Urz> Urzadzenia()
        {
            var l = new List<Urz>();
            using (var r = Registry.LocalMachine.OpenSubKey(Render))
                foreach (var k in r?.GetSubKeyNames() ?? new string[0])
                    try
                    {
                        using (var d = r.OpenSubKey(k))
                        {
                            if (!(d?.GetValue("DeviceState") is int st) || st != 1) continue;
                            string n1, n2; using (var p = d.OpenSubKey("Properties")) { n1 = p?.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2") as string; n2 = p?.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") as string; }
                            var n = (n1 ?? "?") + (string.IsNullOrEmpty(n2) ? "" : " (" + n2 + ")");
                            l.Add(new Urz { Klucz = k, Nazwa = n });
                        }
                    }
                    catch (Exception) { }
            return l;
        }
        internal static bool JestKabel(Urz u) => u.Nazwa.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0 || u.Nazwa.IndexOf("VB-Audio", StringComparison.OrdinalIgnoreCase) >= 0;
        internal static bool Wpiety(Urz u) { using (var k = Registry.LocalMachine.OpenSubKey(Render + "\\" + u.Klucz + "\\FxProperties")) return k?.GetValueNames().Any(n => string.Equals(k.GetValue(n) as string, Clsid, StringComparison.OrdinalIgnoreCase)) == true; }

        // ---------- wpięcie ----------
        // 🎚 wszystkie prawdziwe wyjścia naraz (Audio Balance: „Włącz filtr Velivo”) - jedno ponowne uruchomienie dźwięku na końcu
        // 🔓 usługa dźwięku Windows wczytuje filtry bez podpisu Microsoftu tylko z tym ustawieniem (tak samo robi Equalizer APO); kopia - przywracana, gdy filtr zniknie ze wszystkich urządzeń
        const string AudioKlucz = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Audio";
        internal static void Odblokuj()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(AudioKlucz))
            {
                var kopia = Path.Combine(Kopie, "audio.txt");
                if (!File.Exists(kopia)) { Directory.CreateDirectory(Kopie); File.WriteAllText(kopia, Zapis(k.GetValue("DisableProtectedAudioDG"))); }
                k.SetValue("DisableProtectedAudioDG", 1, RegistryValueKind.DWord);
            }
        }
        static void Zablokuj()
        {
            var kopia = Path.Combine(Kopie, "audio.txt"); if (!File.Exists(kopia)) return;
            using (var k = Registry.LocalMachine.CreateSubKey(AudioKlucz)) Przywroc(k, "DisableProtectedAudioDG", File.ReadAllText(kopia).Trim());
            try { File.Delete(kopia); } catch (Exception) { }
        }
        internal static string WepnijWszystkie(string dllObok)
        {
            var l = Urzadzenia().Where(u => !JestKabel(u)).ToList(); var ok = new List<string>(); var zle = new List<string>();
            foreach (var u in l) try { Wepnij(u, dllObok, false); ok.Add(u.Nazwa); } catch (Exception ex) { zle.Add(u.Nazwa + " (" + ex.Message + ")"); Raport(u.Nazwa + ": NIE wpięty – " + ex.Message); }
            if (l.Count == 0) Raport("nie znaleziono żadnych głośników ani słuchawek");
            if (ok.Count > 0) { Restart(); Raport("usługi dźwięku uruchomione od nowa – teraz Windows powinien wczytać filtr (wpis „plik filtra załadowany”)"); }
            return "Filtr wpięty: " + (ok.Count > 0 ? string.Join(", ", ok) : "nigdzie") + (zle.Count > 0 ? ". Nie udało się: " + string.Join(", ", zle) : "") + ".";
        }
        internal static string Wepnij(Urz u, string dllObok, bool restart = true)
        {
            // 1) plik filtra w Program Files (usługa dźwięku Windows go czyta)
            Directory.CreateDirectory(Folder); var dll = Path.Combine(Folder, "VelivoApo.dll");
            try
            {   // 🔬 dziennik filtra: usługa dźwięku Windows (LOCAL SERVICE) zapisuje, użytkownik (Audio Balance) czyta
                var dz = Directory.CreateDirectory(Kopie); var acl = dz.GetAccessControl();
                foreach (var sid in new[] { WellKnownSidType.LocalServiceSid, WellKnownSidType.BuiltinUsersSid }) acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                dz.SetAccessControl(acl);
            }
            catch (Exception) { }
            if (!File.Exists(dllObok)) throw new IOException("Brak pliku VelivoApo.dll obok instalatora – zbuduj filtr (zbuduj-apo.ps1).");
            if (!File.Exists(dll) || !File.ReadAllBytes(dll).SequenceEqual(File.ReadAllBytes(dllObok)))
                try { File.Copy(dllObok, dll, true); }
                catch (IOException)
                {   // stara wersja wczytana przez usługę dźwięku Windows - zatrzymuję ją na chwilę, podmieniam plik (start - przy ponownym uruchomieniu dźwięku)
                    using (var sv = new ServiceController("Audiosrv")) { if (sv.Status == ServiceControllerStatus.Running) { sv.Stop(); sv.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); } }
                    foreach (var pr in Process.GetProcessesByName("audiodg")) try { pr.WaitForExit(5000); } catch (Exception) { }
                    File.Copy(dllObok, dll, true);
                }
            try { var ja = Process.GetCurrentProcess().MainModule.FileName; var tu = Path.Combine(Folder, "VelivoApoInstalator.exe"); if (!string.Equals(ja, tu, StringComparison.OrdinalIgnoreCase)) File.Copy(ja, tu, true); } catch (Exception) { }   // Audio Balance znajdzie instalator w Program Files
            Odblokuj();
            // 2) rejestracja COM i w silniku dźwięku
            using (var c = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\CLSID\" + Clsid)) { c.SetValue("", "Velivo Audio Balance"); using (var s = c.CreateSubKey("InprocServer32")) { s.SetValue("", dll); s.SetValue("ThreadingModel", "Both"); } }
            using (var a = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\" + Clsid))
            {
                a.SetValue("FriendlyName", "Velivo Audio Balance"); a.SetValue("Copyright", "Velivo");
                foreach (var (n, v) in new[] { ("MajorVersion", 1), ("MinorVersion", 0), ("Flags", 0xF), ("MinInputConnections", 1), ("MaxInputConnections", 1), ("MinOutputConnections", 1), ("MaxOutputConnections", 1), ("NumAPOInterfaces", 1) }) a.SetValue(n, v, RegistryValueKind.DWord);
                a.SetValue("MaxInstances", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord); a.SetValue("APOInterface0", IidApo);
            }
            // 3) urządzenie: kopia wszystkiego, co zmieniam, potem filtr jako efekt urządzenia (EFX), a gdy zajęty - efekt strumienia (SFX)
            var sciezka = Render + "\\" + u.Klucz; Udostepnij(sciezka); Udostepnij(sciezka + "\\FxProperties", true); Udostepnij(sciezka + "\\Properties");
            var kopia = Path.Combine(Kopie, u.Klucz + ".txt");
            string slot;
            using (var fx = Registry.LocalMachine.CreateSubKey(sciezka + "\\FxProperties"))
            using (var pr = Registry.LocalMachine.OpenSubKey(sciezka + "\\Properties", true))
            {
                if (!File.Exists(kopia))
                {   // pierwsza kopia zostaje (ponowne wpięcie nie nadpisze stanu sprzed Velivo)
                    Directory.CreateDirectory(Kopie);
                    var linie = new List<string>();
                    foreach (var n in new[] { Fx + ",0", Fx + ",1", Fx + ",2", Fx + ",5", Fx + ",6", Fx + ",7", Fx + ",13", Fx + ",14", Fx + ",15", Tryby + ",5", Tryby + ",7" }) linie.Add("FX|" + n + "|" + Zapis(fx.GetValue(n)));
                    linie.Add("PR|" + BezEfektow + "|" + Zapis(pr?.GetValue(BezEfektow)));
                    File.WriteAllLines(kopia, linie);
                }
                // 🎚 miejsce filtra - efekty producenta nigdy nie są usuwane, tylko uzupełniane:
                //  1) sterownik z listami efektów (Windows 11, np. Realtek UAD: {…},13/14/15) - Windows czyta TYLKO listy; filtr dopisany do listy efektów urządzenia (15)
                //  2) wolne miejsce efektu urządzenia (7), 3) wolne miejsce efektu strumienia (5), 4) zajęte oba - lista (15) z efektem producenta i filtrem
                string Jest(string n) => fx.GetValue(n) is string v ? v : fx.GetValue(n) is string[] a && a.Length > 0 ? string.Join(",", a) : "";
                string[] Lista(string n) => fx.GetValue(n) is string[] a ? a : fx.GetValue(n) is string v && v.Length > 0 ? new[] { v } : new string[0];
                bool listy = fx.GetValue(Fx + ",13") != null || fx.GetValue(Fx + ",14") != null || fx.GetValue(Fx + ",15") != null;
                string jak;
                if (listy || (Jest(Fx + ",7").Length > 0 && !Jest(Fx + ",7").Equals(Clsid, StringComparison.OrdinalIgnoreCase) && Jest(Fx + ",5").Length > 0 && !Jest(Fx + ",5").Equals(Clsid, StringComparison.OrdinalIgnoreCase)))
                {
                    var l = Lista(Fx + ",15").ToList(); if (!listy && Jest(Fx + ",7").Length > 0) l.Insert(0, Jest(Fx + ",7"));
                    if (!l.Any(x => x.Equals(Clsid, StringComparison.OrdinalIgnoreCase))) l.Add(Clsid);
                    fx.SetValue(Fx + ",15", l.ToArray(), RegistryValueKind.MultiString); jak = "lista efektów urządzenia (" + (listy ? "sterownik z listami efektów" : "obok efektu producenta") + ")";
                }
                else if (Jest(Fx + ",7").Length == 0 || Jest(Fx + ",7").Equals(Clsid, StringComparison.OrdinalIgnoreCase)) { fx.SetValue(Fx + ",7", Clsid); fx.SetValue(Tryby + ",7", new[] { TrybDomyslny }, RegistryValueKind.MultiString); jak = "efekt urządzenia"; }
                else { fx.SetValue(Fx + ",5", Clsid); fx.SetValue(Tryby + ",5", new[] { TrybDomyslny }, RegistryValueKind.MultiString); jak = "efekt strumienia (efekt urządzenia ma producent)"; }
                if (fx.GetValue(Fx + ",0") == null) fx.SetValue(Fx + ",0", "{00000000-0000-0000-0000-000000000000}");   // powiązanie efektów (KSNODETYPE_ANY) - bez niego Windows pomija efekty urządzenia
                if (pr != null && pr.GetValue(BezEfektow) is int b && b == 1) pr.SetValue(BezEfektow, 0, RegistryValueKind.DWord);   // „wyłącz efekty” blokowałoby filtr
                Raport(u.Nazwa + ": wpięty – " + jak + " (było: 5=" + Jest(Fx + ",5") + " 6=" + Jest(Fx + ",6") + " 7=" + Jest(Fx + ",7") + " listy=" + (listy ? "tak" : "nie") + ")");
                if (restart) Restart();
                return "Filtr wpięty: " + jak + ".";
            }
        }

        // ---------- usunięcie: wszystko jak przed wpięciem ----------
        internal static string Usun(Urz u)
        {
            var sciezka = Render + "\\" + u.Klucz; var kopia = Path.Combine(Kopie, u.Klucz + ".txt");
            Udostepnij(sciezka); Udostepnij(sciezka + "\\FxProperties", true); Udostepnij(sciezka + "\\Properties");
            using (var fx = Registry.LocalMachine.CreateSubKey(sciezka + "\\FxProperties"))
            using (var pr = Registry.LocalMachine.OpenSubKey(sciezka + "\\Properties", true))
            {
                if (File.Exists(kopia))
                    foreach (var l in File.ReadAllLines(kopia))
                    {
                        var c = l.Split(new[] { '|' }, 3); if (c.Length < 3) continue; var k = c[0] == "FX" ? fx : pr; if (k == null) continue;
                        Przywroc(k, c[1], c[2]);
                    }
                else foreach (var n in fx.GetValueNames().Where(n => string.Equals(fx.GetValue(n) as string, Clsid, StringComparison.OrdinalIgnoreCase)).ToList()) fx.DeleteValue(n, false);
            }
            try { File.Delete(kopia); } catch (Exception) { }
            // rejestracja zostaje, póki filtr jest wpięty gdzie indziej
            if (!Urzadzenia().Any(Wpiety)) { Zablokuj(); try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\" + Clsid, false); Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\CLSID\" + Clsid, false); } catch (Exception) { } }
            Restart();
            return "Filtr usunięty – ustawienia dźwięku tego urządzenia jak przed wpięciem.";
        }

        // 🔬 raport instalatora w dzienniku filtra - Audio Balance pokazuje ostatnią linię (gdy filtr sam nic nie zapisał, widać przynajmniej, co i jak wpięto)
        internal static void Raport(string t) { try { Directory.CreateDirectory(Kopie); File.AppendAllText(Path.Combine(Kopie, "filtr.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " instalator: " + t + "\r\n"); } catch (Exception) { } }
        static string Zapis(object v) => v == null ? "-" : v is string s ? "S:" + s : v is int i ? "D:" + i : v is string[] m ? "M:" + string.Join("\u0001", m) : "-";
        static void Przywroc(RegistryKey k, string n, string z)
        {
            if (z == "-") { k.DeleteValue(n, false); return; }
            var t = z.Substring(2);
            if (z.StartsWith("S:")) k.SetValue(n, t); else if (z.StartsWith("D:")) k.SetValue(n, int.Parse(t), RegistryValueKind.DWord); else if (z.StartsWith("M:")) k.SetValue(n, t.Split('\u0001'), RegistryValueKind.MultiString);
        }

        // klucze urządzeń dźwięku należą do systemu - administrator przejmuje je (jak Equalizer APO), żeby móc zapisać
        static void Udostepnij(string sciezka, bool utworz = false)
        {
            Uprawnienie("SeTakeOwnershipPrivilege"); Uprawnienie("SeRestorePrivilege");
            var admini = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            using (var k = Registry.LocalMachine.OpenSubKey(sciezka, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.TakeOwnership))
            {
                if (k == null) { if (utworz) return; else return; }
                var acl = k.GetAccessControl(AccessControlSections.None); acl.SetOwner(admini); k.SetAccessControl(acl);
            }
            using (var k = Registry.LocalMachine.OpenSubKey(sciezka, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions | RegistryRights.ReadPermissions))
            {
                var acl = k.GetAccessControl(); acl.AddAccessRule(new RegistryAccessRule(admini, RegistryRights.FullControl, InheritanceFlags.ContainerInherit, PropagationFlags.None, AccessControlType.Allow)); k.SetAccessControl(acl);
            }
        }
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr h, int acc, out IntPtr tok);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string sys, string name, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr tok, bool disAll, ref TokPriv tp, int len, IntPtr prev, IntPtr ret);
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct TokPriv { public int Count; public long Luid; public int Attr; }
        static void Uprawnienie(string n)
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x20 | 0x8, out var t)) return;
            var tp = new TokPriv { Count = 1, Attr = 2 }; if (LookupPrivilegeValue(null, n, out tp.Luid)) AdjustTokenPrivileges(t, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }

        // usługa dźwięku od nowa - Windows wczytuje filtry przy starcie urządzenia
        // obie usługi dźwięku od nowa: „Konstruktor punktów końcowych audio” trzyma ustawienia urządzeń (efekty) w pamięci - sam Audiosrv ich nie odświeża
        static void Restart()
        {
            using (var a = new ServiceController("Audiosrv")) using (var b = new ServiceController("AudioEndpointBuilder"))
            {
                if (a.Status == ServiceControllerStatus.Running) { a.Stop(); a.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); }
                b.Refresh(); if (b.Status == ServiceControllerStatus.Running) { b.Stop(); b.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); }
                b.Start(); b.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                a.Refresh(); a.Start(); a.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
            }
        }

        // ✅ czy usługa dźwięku Windows naprawdę wczytała nasz filtr (dopiero, gdy coś gra)
        internal static bool? Wczytany()
        {
            try
            {
                foreach (var p in Process.GetProcessesByName("audiodg"))
                    foreach (ProcessModule m in p.Modules) if (string.Equals(m.ModuleName, "VelivoApo.dll", StringComparison.OrdinalIgnoreCase)) return true;
                return Process.GetProcessesByName("audiodg").Length == 0 ? (bool?)null : false;
            }
            catch (Exception) { return null; }   // brak dostępu do listy modułów - nie wiadomo
        }

        // ---------- VB-CABLE: odinstalowanie (najpierw dźwięk na prawdziwe głośniki - bez ciszy) ----------
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(); [PreserveSig] int GetDeviceFormat(); [PreserveSig] int ResetDeviceFormat(); [PreserveSig] int SetDeviceFormat();
            [PreserveSig] int GetProcessingPeriod(); [PreserveSig] int SetProcessingPeriod(); [PreserveSig] int GetShareMode(); [PreserveSig] int SetShareMode();
            [PreserveSig] int GetPropertyValue(); [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            [PreserveSig] int SetEndpointVisibility();
        }
        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient { }
        // domyślne wyjście Windows (IMMDeviceEnumerator) - klucz urządzenia jak w rejestrze
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(); [PreserveSig] int OpenPropertyStore(); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        static string DomyslnyKlucz()
        {
            try { var e = (IMMDeviceEnumerator)new MMDeviceEnumerator(); if (e.GetDefaultAudioEndpoint(0, 1, out var d) != 0 || d == null) return null; d.GetId(out var id); return id?.Substring(id.LastIndexOf('.') + 1); } catch (Exception) { return null; }
        }
        // Windows gra na kablu VB → na urządzenie, na które grał Audio Balance (jego ustawienia), inaczej słuchawki, inaczej pierwsze prawdziwe
        internal static void ZKabla()
        {
            var l = Urzadzenia(); var dk = DomyslnyKlucz(); var dom = l.FirstOrDefault(u => u.Klucz == dk);
            if (dom != null && !JestKabel(dom)) return;
            string zUstawien = null;
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Audio Balance for Windows", "ustawienia.json");
                if (File.Exists(f)) { var t = File.ReadAllText(f); foreach (var k in new[] { "wyjscie", "poprzednie" }) { var m = System.Text.RegularExpressions.Regex.Match(t, "\"" + k + "\"\\s*:\\s*\"[^\"]*?\\.(\\{[0-9a-fA-F\\-]+\\})\""); if (m.Success) { zUstawien = m.Groups[1].Value; break; } } }
            }
            catch (Exception) { }
            var cel = l.FirstOrDefault(u => !JestKabel(u) && string.Equals(u.Klucz, zUstawien, StringComparison.OrdinalIgnoreCase))
                ?? l.FirstOrDefault(u => !JestKabel(u) && (u.Nazwa.IndexOf("Słuchawki", StringComparison.OrdinalIgnoreCase) >= 0 || u.Nazwa.IndexOf("Headphones", StringComparison.OrdinalIgnoreCase) >= 0))
                ?? l.FirstOrDefault(u => !JestKabel(u));
            if (cel != null) Domyslne(cel);
        }
        // VB-CABLE jeszcze zainstalowany - jego własny deinstalator po cichu (bez pobierania)
        internal static void UsunVbPoCichu()
        {
            foreach (var widok in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, widok)) using (var u = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                        foreach (var n in u?.GetSubKeyNames() ?? new string[0])
                            using (var k = u.OpenSubKey(n))
                            {
                                if (!((k?.GetValue("DisplayName") as string) ?? "").StartsWith("VBCABLE", StringComparison.OrdinalIgnoreCase)) continue;
                                var s = (k.GetValue("UninstallString") as string ?? "").Trim(); var exe = s.StartsWith("\"") ? s.Substring(1, s.IndexOf('"', 1) - 1) : s.Split(new[] { ".exe" }, StringSplitOptions.None)[0] + ".exe";
                                if (!File.Exists(exe)) continue;
                                using (var p = Process.Start(new ProcessStartInfo(exe, "-u -h") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) })) p?.WaitForExit(90000);
                                return;
                            }
                }
                catch (Exception) { }
        }
        internal static void Domyslne(Urz u) { var pc = (IPolicyConfig)new PolicyConfigClient(); for (int r = 0; r < 3; r++) pc.SetDefaultEndpoint("{0.0.0.00000000}." + u.Klucz, r); }

        internal static async Task<string> UsunVb(Urz glosniki, Action<string> postep)
        {
            foreach (var p in Process.GetProcessesByName("VelivoAudioBalance")) try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }   // inaczej od razu przestawiłby dźwięk z powrotem na kabel
            if (glosniki != null) { Domyslne(glosniki); postep("Dźwięk przełączony na: " + glosniki.Nazwa); }
            var dir = Path.Combine(Path.GetTempPath(), "Velivo-vbcable-usun"); var zip = dir + ".zip"; byte[] data = null; string why = "";
            postep("Pobieram deinstalator VB-CABLE z serwera VB-Audio…");
            using (var h = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(3) })
                foreach (var u in new[] { "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack45.zip", "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack43.zip" })
                    try { data = await h.GetByteArrayAsync(u); break; } catch (Exception ex) { why += " " + ex.Message; }
            if (data == null) return "❌ Nie udało się pobrać deinstalatora VB-CABLE:" + why;
            await Task.Run(() => { File.WriteAllBytes(zip, data); if (Directory.Exists(dir)) Directory.Delete(dir, true); System.IO.Compression.ZipFile.ExtractToDirectory(zip, dir); });
            var setup = Path.Combine(dir, "VBCABLE_Setup_x64.exe"); if (!File.Exists(setup)) return "❌ W paczce VB-Audio nie ma VBCABLE_Setup_x64.exe.";
            postep("Odinstalowuję VB-CABLE…");
            var pr = Process.Start(new ProcessStartInfo(setup, "-u -h") { UseShellExecute = true, WorkingDirectory = dir }); await Task.Run(() => pr?.WaitForExit());
            bool jest = Urzadzenia().Any(JestKabel);
            return jest ? "✔ Deinstalator zakończył – urządzenie „CABLE” zniknie po ponownym uruchomieniu komputera." : "✅ VB-CABLE odinstalowany.";
        }
    }

    sealed class Okno : Window
    {
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        static readonly Brush Fg = Velivo.VelivoTlo.Tekst, Dim = Velivo.VelivoTlo.Szary, Karta = Velivo.VelivoTlo.Karta, Hover = Velivo.VelivoTlo.Najechane, Sel = Velivo.VelivoTlo.Zaznaczone,
            Accent = B(0x6A, 0x3B, 0xE0), Ok = B(0x86, 0xEF, 0xAC), Bad = B(0xFC, 0xA5, 0xA5), Warn = B(0xFC, 0xD3, 0x4D);
        readonly StackPanel lista = new StackPanel(); readonly TextBlock stan; Urz wybrane; readonly List<Button> przyciski = new List<Button>();

        public Okno()
        {
            Title = "Velivo – filtr dźwięku (próba)"; Width = 640; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Velivo.VelivoTlo.Tlo(); Foreground = Fg; FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
            var sp = new StackPanel { Margin = new Thickness(18) };
            sp.Children.Add(T("🎚 Velivo Audio Balance – własny filtr dźwięku (próba)", 17, Fg, true));
            sp.Children.Add(T("Filtr Velivo wpina się w prawdziwe głośniki – bez VB-CABLE i bez przekierowania. Etap 1: filtr tylko przepuszcza dźwięk (sprawdzamy, czy Windows go przyjmie). Wszystko z kopią – „Usuń filtr” przywraca ustawienia sprzed wpięcia.", 12, Dim));
            sp.Children.Add(T("\n1. Wybierz głośniki / słuchawki:", 13, Fg, true));
            sp.Children.Add(new Border { Background = Karta, CornerRadius = new CornerRadius(9), Padding = new Thickness(6), Margin = new Thickness(0, 6, 0, 0), Child = lista });
            var wp = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; sp.Children.Add(wp);
            wp.Children.Add(Btn("🎚 Wepnij we wszystkie (zalecane)", () => Zrob(() => Filtr.WepnijWszystkie(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VelivoApo.dll")), true), Accent));
            wp.Children.Add(Btn("🎚 Tylko w wybrane", () => Zrob(() => Filtr.Wepnij(wybrane, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VelivoApo.dll")), true)));
            wp.Children.Add(Btn("↩ Usuń filtr – przywróć jak było", () => Zrob(() => Filtr.Usun(wybrane), false)));
            wp.Children.Add(Btn("🗑 Odinstaluj VB-CABLE", UsunVb, B(0x7F, 0x1D, 0x1D)));
            stan = T("", 12.5, Dim); stan.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(stan);
            sp.Children.Add(T("\nJak sprawdzić: po „Wepnij” włącz muzykę albo film – dźwięk ma grać jak dotąd. Gdy jest cisza albo trzaski: „Usuń filtr” (wszystko wraca).", 11.5, Dim));
            Content = sp; Wypelnij();
        }
        void Wypelnij()
        {
            lista.Children.Clear(); var l = Filtr.Urzadzenia();
            if (l.Count == 0) lista.Children.Add(T("Nie znalazłem aktywnych głośników.", 12.5, Bad));
            wybrane = l.FirstOrDefault(u => u.Klucz == wybrane?.Klucz) ?? l.FirstOrDefault(u => !Filtr.JestKabel(u));
            foreach (var u in l)
            {
                var uu = u; bool kabel = Filtr.JestKabel(u), wp = Filtr.Wpiety(u);
                var w = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Cursor = kabel ? Cursors.Arrow : Cursors.Hand, Background = u == wybrane ? Sel : Brushes.Transparent };
                w.Child = new StackPanel { Children = { T((u == wybrane ? "◉ " : "○ ") + u.Nazwa, 13, kabel ? Dim : Fg, u == wybrane), T(kabel ? "wirtualny kabel VB-CABLE – filtr nie jest na nim potrzebny" : wp ? "✅ filtr Velivo wpięty" : "bez filtra Velivo", 11.5, wp ? Ok : Dim) } };
                if (!kabel) { w.MouseEnter += (a, e) => { if (uu != wybrane) w.Background = Hover; }; w.MouseLeave += (a, e) => { if (uu != wybrane) w.Background = Brushes.Transparent; }; w.MouseLeftButtonUp += (a, e) => { wybrane = uu; Wypelnij(); }; }
                lista.Children.Add(w);
            }
        }
        async void Zrob(Func<string> co, bool sprawdz)
        {
            if (wybrane == null) { Pisz("Najpierw wybierz głośniki.", Warn); return; }
            Zajete(true); Pisz("Pracuję… (usługa dźwięku Windows uruchamia się od nowa – chwila ciszy)", Dim);
            try
            {
                var t = await Task.Run(co); Pisz("✅ " + t, Ok);
                if (sprawdz)
                {
                    Pisz(stan.Text + "\nWłącz teraz dźwięk (muzyka, film) – sprawdzam przez 30 s, czy Windows wczytał filtr…", Ok);
                    bool? w = null; for (int i = 0; i < 30 && w != true; i++) { await Task.Delay(1000); w = Filtr.Wczytany(); }
                    Pisz(w == true ? "✅ Windows wczytał filtr Velivo – działa! Dźwięk powinien grać jak dotąd." : w == false ? "⚠ Windows NIE wczytał filtra Velivo (dźwięk gra bez niego). Napisz mi – sprawdzę, czy ten sterownik dźwięku przyjmuje obce filtry." : "Nie wiem, czy Windows wczytał filtr (brak dostępu do usługi dźwięku albo nic nie gra) – posłuchaj, czy dźwięk gra normalnie.", w == true ? Ok : w == false ? Warn : Dim);
                }
            }
            catch (Exception ex) { Pisz("❌ " + ex.Message, Bad); }
            finally { Zajete(false); Wypelnij(); }
        }
        async void UsunVb()
        {
            if (wybrane == null || Filtr.JestKabel(wybrane)) { Pisz("Najpierw wybierz prawdziwe głośniki – na nie przełączę dźwięk przed usunięciem VB-CABLE.", Warn); return; }
            if (MessageBox.Show(this, "Odinstalować VB-CABLE?\n\nDźwięk Windows przełączę na: " + wybrane.Nazwa + "\nAudio Balance (z kablem) zostanie zamknięte.\nDo pełnego usunięcia może być potrzebne ponowne uruchomienie komputera.", "Velivo", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Zajete(true);
            try { var t = await Filtr.UsunVb(wybrane, x => Dispatcher.Invoke(() => Pisz(x, Dim))); Pisz(t, t.StartsWith("❌") ? Bad : Ok); }
            catch (Exception ex) { Pisz("❌ " + ex.Message, Bad); }
            finally { Zajete(false); Wypelnij(); }
        }
        void Pisz(string t, Brush c) { stan.Text = t; stan.Foreground = c; }
        void Zajete(bool z) { foreach (var b in przyciski) b.IsEnabled = !z; }

        static TextBlock T(string t, double s, Brush c, bool b = false) => new TextBlock { Text = t, FontSize = s, Foreground = c, FontWeight = b ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        Button Btn(string t, Action a, Brush bg = null)
        {
            // własny szablon: najechanie i wyłączenie w kolorach Velivo (nigdy biały Windows)
            var tp = new ControlTemplate(typeof(Button)); var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.PaddingProperty, new Thickness(13, 7, 13, 7));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); bd.AppendChild(cp); tp.VisualTree = bd;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "bd")); tp.Triggers.Add(h);
            var o = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; o.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4)); tp.Triggers.Add(o);
            var b = new Button { Content = t, Foreground = Fg, Background = bg ?? Hover, BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand, Template = tp };
            b.Click += (s, e) => a(); przyciski.Add(b); return b;
        }
    }
}
