// Velivo Echo Sync – start programu.
// Parametry:  /auto            – uruchom wszystkie włączone zadania i zamknij
//             /auto "Nazwa"    – uruchom jedno zadanie i zamknij
//             /tray            – start ukryty przy zegarze (start z Windows)
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MojSync
{
    static class Program
    {
        internal static string ExePath => System.Reflection.Assembly.GetExecutingAssembly().Location;
        internal static int KodWyjscia;
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr h);

        static System.Drawing.Icon ikona;
        internal static System.Drawing.Icon Ikona()
        {
            if (ikona != null) return ikona;
            try { using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) if (s != null) return ikona = new System.Drawing.Icon(s); } catch (Exception) { }
            return ikona = System.Drawing.SystemIcons.Application;
        }
        internal static BitmapSource IkonaWpf()
        {
            var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(new System.Drawing.Icon(Ikona(), 32, 32).Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze(); return b;
        }

        static bool bladPokazany;
        static void Blad(Exception ex)
        {
            string f = System.IO.Path.Combine(Config.AppDir, "blad.log");
            try { System.IO.File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + "\r\n\r\n"); } catch (Exception) { }
            if (bladPokazany) return; bladPokazany = true;
            try { MessageBox.Show(Tr("Velivo Echo Sync – nieoczekiwany błąd:\n\n") + ex?.Message + Tr("\n\nSzczegóły zapisane w:\n") + f, "Velivo Echo Sync", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly); } catch (Exception) { }   // na wierzchu - schowany pod oknem blokował całe okno
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool auto = args.Length > 0 && (args[0].Equals("/auto", StringComparison.OrdinalIgnoreCase) || args[0].Equals("-auto", StringComparison.OrdinalIgnoreCase));
            bool hidden = args.Any(a => a.Equals("/tray", StringComparison.OrdinalIgnoreCase)) || Velivo.StartZWindows.ZAutostartu();   // ze sklepu: start z Windows bez parametru
            string name = auto && args.Length > 1 ? args[1] : null;

            Mutex mutex = null; EventWaitHandle pokaz = null;
            if (!auto)
            {
                // ta sama nazwa co w dawnym Echo Sync - stary i nowy program nie działają naraz
                mutex = new Mutex(true, @"Local\MojSynchronizator_EchoSync", out bool created);
                if (!created)
                {   // drugie uruchomienie: pokaż okno działającego programu zamiast komunikatu
                    if (!hidden) try { using (var ev = EventWaitHandle.OpenExisting(@"Local\VelivoEchoSync.Pokaz")) ev.Set(); } catch (Exception) { }
                    return 0;
                }
                pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoEchoSync.Pokaz");
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            // błąd w oknie nie może zamknąć programu po cichu - zapis do pliku i komunikat z przyczyną
            app.DispatcherUnhandledException += (s, e) => { Blad(e.Exception); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Blad(e.ExceptionObject as Exception);
            S.Zasoby(app.Resources);
            Config.PrzeniesZeStarego(Okno.StartLog.Add);
            Okno okno;
            try { okno = new Okno(auto, name, hidden && Velivo.StartZWindows.Zminimalizowany("VelivoEchoSync")); }
            catch (Exception ex) { Blad(ex); return 3; }   // błąd przy budowie okna - przyczyna w blad.log i na ekranie
            if (pokaz != null) new Thread(() => { while (pokaz.WaitOne()) okno.Dispatcher.BeginInvoke(new Action(okno.PokazZZewnatrz)); }) { IsBackground = true, Name = "Velivo Echo Sync – pokaż okno" }.Start();
            app.Startup += delegate { okno.Uruchom(); };
            int kod = app.Run();
            GC.KeepAlive(mutex);
            return kod != 0 ? kod : KodWyjscia;
        }
    }
}
