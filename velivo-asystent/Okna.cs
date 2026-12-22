using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // ✖ „zamknij przeglądarkę”, „zamknij Worda”, „zamknij to okno”: okno na wierzchu pasujące do nazwy (tytuł, nazwa programu, opis pliku) dostaje zwykłe
    // polecenie zamknięcia, jak ✕ - program sam zapyta o zapis; nic nie jest zabijane. Bez nazwy = okno, w którym ostatnio pracowałeś.
    partial class App
    {
        delegate bool OknoFn(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(OknoFn f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);

        static readonly string[] Przegladarki = { "velivoprzegladarka", "velivo", "msedge", "chrome", "firefox", "opera", "brave" };

        static List<(IntPtr h, string tytul, string prog)> OtwarteOkna()
        {
            var l = new List<(IntPtr, string, string)>(); uint moj = (uint)Process.GetCurrentProcess().Id;
            EnumWindows((h, _) =>   // kolejność od wierzchu
            {
                if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return true;
                if (DwmGetWindowAttribute(h, 14, out int ukryte, 4) == 0 && ukryte != 0) return true;   // uśpione aplikacje ze Sklepu - „widoczne”, choć ich nie widać
                var t = new StringBuilder(512); GetWindowText(h, t, 512); var kl = new StringBuilder(64); GetClassName(h, kl, 64);
                if (t.Length == 0 || kl.ToString() == "Progman" || kl.ToString() == "Shell_TrayWnd") return true;
                GetWindowThreadProcessId(h, out var pid); if (pid == moj) return true;
                try { using (var p = Process.GetProcessById((int)pid)) l.Add((h, t.ToString(), p.ProcessName)); } catch (Exception) { }
                return true;
            }, IntPtr.Zero);
            return l;
        }

        void ZamknijOkno(string nazwa)
        {
            var okna = OtwarteOkna(); (IntPtr h, string tytul, string prog) o = default;
            if (string.IsNullOrWhiteSpace(nazwa)) o = okna.FirstOrDefault(x => x.h == poprzednie);
            else
            {
                var n = Velivo.Dopasowanie.Norm(nazwa);
                if (n == "przegladarka" || n == "browser") o = okna.FirstOrDefault(x => Przegladarki.Contains(x.prog.ToLowerInvariant()));
                else
                {
                    if (n == "poczta" || n == "poczte") n = "poczta";
                    double Ile((IntPtr h, string tytul, string prog) x)
                    {
                        string opis = ""; try { uint pid; GetWindowThreadProcessId(x.h, out pid); using (var p = Process.GetProcessById((int)pid)) opis = p.MainModule.FileVersionInfo.FileDescription ?? ""; } catch (Exception) { }   // program z prawami administratora - zostaje tytuł i nazwa
                        return new[] { x.tytul, x.prog, opis }.Max(s => Velivo.Dopasowanie.Podobne(n, Velivo.Dopasowanie.Norm(s)));
                    }
                    var naj = okna.Select(x => (x, w: Ile(x))).OrderByDescending(x => x.w).FirstOrDefault();
                    if (naj.w >= 0.72) o = naj.x;
                }
            }
            if (o.h == IntPtr.Zero) { Dymek(string.IsNullOrWhiteSpace(nazwa) ? T("Nie wiem, które okno zamknąć. Powiedz nazwę, na przykład: zamknij przeglądarkę.") : T("Nie widzę otwartego okna: ") + nazwa + ".", false, true); return; }
            PostMessage(o.h, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE
            Mowa.Dziennik("zamykam: " + o.prog + " – " + o.tytul); Dymek(T("Zamykam: ") + (string.IsNullOrWhiteSpace(nazwa) ? o.tytul : nazwa) + ".", false, true);
        }
    }
}
