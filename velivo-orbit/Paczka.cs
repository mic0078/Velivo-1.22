using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Velivo;

namespace VelivoOrbit
{
    // 🛍 Orbit z Microsoft Store (właściciel 2026-12-29: „przygotuj wersję do sklepu”). Ten sam program co z instalatora; różnicę rozpoznaje w czasie działania, a nie przy budowie.
    // Trzy rzeczy, których paczka nie może robić jak zwykły program: startować z zadania „przy logowaniu”, być uruchamiana wprost ze swojego folderu i otwierać inne programy jako swoje dzieci
    static class Paczka
    {
        internal static bool Jest => StartZWindows.Spakowany;
        // stały adres programu z paczki; prawdziwy folder zmienia się przy każdej aktualizacji i z zewnątrz nie da się z niego nic uruchomić
        static string Alias => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\VelivoOrbit.exe");
        internal static string Ja => Jest ? Alias : System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IOknaPowloki
        {
            int Count { get; } [return: MarshalAs(UnmanagedType.IDispatch)] object Item([In] object i); [return: MarshalAs(UnmanagedType.IUnknown)] object _NewEnum();
            void Register([MarshalAs(UnmanagedType.IDispatch)] object d, int h, int c, out int k); void RegisterPending(int t, [In] ref object m, [In] ref object r, int c, out int k); void Revoke(int k); void OnNavigate(int k, [In] ref object m); void OnActivated(int k, bool a);
            [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object m, [In] ref object r, int rodzaj, out int h, int opcje);
        }
        // Program otwarty wprost przez aplikację ze sklepu należy do jej paczki: Windows zamknąłby go razem z aktualizacją Orbita. Dlatego otwiera go pulpit Windows, tak jak po kliknięciu ikony. false = pulpit nie odpowiada, trzeba otworzyć samemu
        internal static bool PrzezPulpit(string co, string arg, string jak = "")
        {
            if (!Jest) return false;
            try
            {
                object m = 0, r = null; var o = (IOknaPowloki)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); var p = o.FindWindowSW(ref m, ref r, 8, out _, 1); if (p == null) return false;
                object Daj(object x, string n) => x.GetType().InvokeMember(n, BindingFlags.GetProperty, null, x, null); var a = Daj(Daj(p, "Document"), "Application");
                string f = co.Length > 3 && co[1] == ':' && co.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(co) : ""; a.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, a, new object[] { co, arg ?? "", f, jak ?? "", 1 }); return true;
            }
            catch (Exception ex) when (ex is COMException || ex is TargetInvocationException || ex is InvalidCastException || ex is MissingMemberException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "otwieranie przez pulpit"); return false; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentApplicationUserModelId(ref int ile, StringBuilder s);
        // to, co przy zwykłej instalacji wpisuje instalator: najmocniejsza karta graficzna (wyboru zmienionego w Ustawieniach Windows nie ruszamy) i wpis, po którym znajdują Orbita inne programy Velivo
        internal static void Zapisy()
        {
            if (!Jest) return;
            try
            {
                int n = 256; var s = new StringBuilder(n); if (GetCurrentApplicationUserModelId(ref n, s) == 0) using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")) if (k.GetValue(s.ToString()) == null) k.SetValue(s.ToString(), "GpuPreference=2;");
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Programy\VelivoOrbit")) { k.SetValue("Exe", Alias); k.SetValue("Nazwa", "Velivo Orbit"); k.SetValue("Wersja", "1.24"); }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { Dziennik.Blad(ex, "zapisy paczki"); }
        }
    }
}
