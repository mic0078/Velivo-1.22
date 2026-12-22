using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Velivo
{
    // ▶ start z Windows - jedno miejsce dla wszystkich programów Velivo (było 7 kopii, każda sprawdzała tylko HKCU\...\Run).
    // Windows ma drugi przełącznik: Menedżer zadań → Aplikacje autostartu (HKCU\...\Explorer\StartupApproved\Run, pierwszy bajt nieparzysty = wyłączony).
    // Wpis w Run przy wyłączonym tam przełączniku = program NIE startuje, a okno pokazywało „zaznaczone” (2026-11-25, Komunikator).
    static class StartZWindows
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Zgoda = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        // 🛍 program z Microsoft Store (pakiet MSIX): start z Windows tylko przez zadanie startowe pakietu (desktop:StartupTask, TaskId = nazwa) -
        // wpis w Run nic by nie dał (program w pakiecie nie startuje z samej ścieżki). Zadanie jest tylko w programach budowanych do sklepu (VELIVO_SKLEP).
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int dlugosc, char[] nazwa);
        static int _spakowany = -1;   // tożsamość pakietu nie zmienia się w trakcie działania - pytanie raz
        internal static bool Spakowany { get { if (_spakowany < 0) { try { int n = 0; _spakowany = GetCurrentPackageFullName(ref n, null) != 15700 ? 1 : 0; } catch (Exception) { _spakowany = 0; } } return _spakowany == 1; } }   // 15700 = APPMODEL_ERROR_NO_PACKAGE
#if VELIVO_SKLEP
        static Windows.ApplicationModel.StartupTask Zadanie(string nazwa) => Czekaj(Windows.ApplicationModel.StartupTask.GetAsync(nazwa.Replace(" ", "")));   // TaskId bez spacji („Velivo Komunikator” → VelivoKomunikator)
        // wynik operacji Windows bez „await” - .NET Framework 4.8 (Echo Sync) potrzebowałby do niego dodatkowej biblioteki System.Runtime.WindowsRuntime
        static T Czekaj<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var gotowe = new System.Threading.ManualResetEventSlim();
            op.Completed = (o, stan) => gotowe.Set();   // gdy już zakończona, Windows wywołuje to od razu
            gotowe.Wait();
            return op.GetResults();
        }
        // uruchomiony przez Windows przy logowaniu (zadanie startowe) - odpowiednik „/tray”: od razu przy zegarze, bez okna
        internal static bool ZAutostartu() { try { return Spakowany && Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind == Windows.ApplicationModel.Activation.ActivationKind.StartupTask; } catch (Exception) { return false; } }
#else
        internal static bool ZAutostartu() => false;
#endif

        // prawda tylko, gdy Windows naprawdę uruchomi program: wpis jest i nie jest wyłączony w Menedżerze zadań
        internal static bool Wlaczony(string nazwa)
        {
#if VELIVO_SKLEP
            if (Spakowany) { try { var st = Zadanie(nazwa).State; return st == Windows.ApplicationModel.StartupTaskState.Enabled || st == Windows.ApplicationModel.StartupTaskState.EnabledByPolicy; } catch (Exception) { return false; } }
#endif
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Run)) if (k?.GetValue(nazwa) == null) return false;
                using (var z = Registry.CurrentUser.OpenSubKey(Zgoda)) return !(z?.GetValue(nazwa) is byte[] b && b.Length > 0 && (b[0] & 1) == 1);
            }
            catch (Exception) { return false; }
        }
        internal static string Polecenie(string nazwa) { try { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k?.GetValue(nazwa) as string; } catch (Exception) { return null; } }

        // „Uruchamiaj zminimalizowany” (właściciel 2026-12-22, domyślnie tak): przy starcie z Windows bez okna, tylko ikona przy zegarze; uruchomienie ręczne zawsze otwiera okno
        const string Mini = @"Software\Velivo\Zminimalizowany";
        internal static bool Zminimalizowany(string nazwa) { try { using (var k = Registry.CurrentUser.OpenSubKey(Mini)) return !(k?.GetValue(nazwa) is string v && v == "0"); } catch (Exception) { return true; } }
        internal static void UstawZminimalizowany(string nazwa, bool tak) { try { using (var k = Registry.CurrentUser.CreateSubKey(Mini)) k.SetValue(nazwa, tak ? "1" : "0"); } catch (Exception) { } }

        // polecenie = null - wyłączenie; inaczej wpis z tym poleceniem i zdjęta blokada z Menedżera zadań (włączenie w programie ma działać)
        internal static void Ustaw(string nazwa, string polecenie)
        {
#if VELIVO_SKLEP
            // wyłączenie przez użytkownika w Ustawieniach Windows (DisabledByUser) program może tylko poprosić odwrócić - Wlaczony() po tym mówi prawdę
            if (Spakowany) { try { var z = Zadanie(nazwa); if (polecenie == null) z.Disable(); else Czekaj(z.RequestEnableAsync()); } catch (Exception) { } return; }
#endif
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run)) { if (polecenie != null) k.SetValue(nazwa, polecenie); else k.DeleteValue(nazwa, false); }
                using (var z = Registry.CurrentUser.OpenSubKey(Zgoda, true)) if (z?.GetValue(nazwa) != null) { if (polecenie != null) z.SetValue(nazwa, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary); else z.DeleteValue(nazwa, false); }
            }
            catch (Exception) { }
        }
    }
}
