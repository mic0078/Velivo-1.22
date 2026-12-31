using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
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

        // Bez uprawnienia unvirtualizedResources (Microsoft go nie dał, 2026-12-31) Windows odkłada wszystko, co paczka zapisze w AppData i rejestrze, do jej prywatnego schowka
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFamilyName(ref int ile, StringBuilder s);
        static readonly string _appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData") + "\\";
        internal static Func<string> Rodzina = () => { if (!Jest) return null; int n = 256; var s = new StringBuilder(n); return GetCurrentPackageFamilyName(ref n, s) == 0 ? s.ToString() : null; };   // w próbach podstawiane
        // zmiana w AppData zostałaby tylko w Orbicie, a program, dla którego jest, by jej nie zobaczył: lepiej powiedzieć to od razu. null = można
        internal static string Prywatne(params string[] gdzie) { if (Rodzina() == null) return null; foreach (var p in gdzie) if (((p ?? "").TrimEnd('\\') + "\\").StartsWith(_appData, StringComparison.OrdinalIgnoreCase)) return Tr("To ukryty folder z danymi programów. Orbit ze sklepu może tu tylko oglądać. Zmiany zrobisz w Eksploratorze plików Windows."); return null; }
        // prawdziwe miejsce pliku zapisanego przez Orbita: pod zwykłym adresem widzi go tylko paczka, a nie Harmonogram zadań ani pomocnik z uprawnieniami
        internal static string Naprawde(string p)
        {
            string r = Rodzina(), l = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\"; if (r == null || !p.StartsWith(l, StringComparison.OrdinalIgnoreCase)) return p;
            var q = Path.Combine(l, "Packages", r, @"LocalCache\Local", p.Substring(l.Length)); return File.Exists(q) ? q : p;
        }
    }
}
