using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Interop;
using System.Windows.Threading;
using static VelivoAsystent.Jezyk;

namespace VelivoAsystent
{
    // 📖 czytanie głosem Velivo: zaznaczony tekst w dowolnym programie (kopia przez schowek, poprzednia zawartość schowka wraca),
    // a gdy nic nie zaznaczono - tekst pod myszą (UI Automation). „przeczytaj”, kafelek 📖 albo Ctrl + Alt + R z każdego okna.
    partial class App
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        IntPtr poprzednie; HwndSource skrot;

        // okno, w którym użytkownik był przed Asystentem (tam jest zaznaczenie) - sprawdzane co 0,4 s, bez haków systemowych
        void CzytajStart()
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            t.Tick += (s, e) => { var h = GetForegroundWindow(); if (h != IntPtr.Zero && GetWindowThreadProcessId(h, out var pid) != 0 && pid != (uint)Process.GetCurrentProcess().Id) poprzednie = h; };
            t.Start();
            skrot = new HwndSource(new HwndSourceParameters("VelivoAsystentSkrot") { ParentWindow = new IntPtr(-3) });   // okno tylko na wiadomości (bez widoku)
            skrot.AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool obsl) => { if (msg == 0x0312 && wp.ToInt32() == 1) { poprzednie = GetForegroundWindow(); CzytajTekst(); obsl = true; } return IntPtr.Zero; });
            if (!RegisterHotKey(skrot.Handle, 1, 0x0002 | 0x0001 | 0x4000, 0x52)) Mowa.Dziennik("skrót Ctrl+Alt+R zajęty przez inny program");   // Ctrl + Alt + R, bez powtarzania
        }

        async void CzytajTekst()
        {
            try
            {
                if (await CzytajPoczte(true)) return;   // otwarty list w Gmailu / Outlook.com - nadawca, temat i treść
                var t = await Zaznaczony();
                if (string.IsNullOrWhiteSpace(t)) t = await PodMysza();
                if (string.IsNullOrWhiteSpace(t)) { Dymek(T("Nie widzę tekstu – zaznacz tekst myszą albo najedź na niego i powiedz „przeczytaj” (albo Ctrl + Alt + R)."), false, true); return; }
                t = t.Trim(); if (t.Length > 20000) t = t.Substring(0, 20000);
                Dymek("📖 " + (t.Length > 160 ? t.Substring(0, 160) + "…" : t), false, false);
                Powiedz(t);
            }
            catch (Exception ex) { Mowa.Dziennik("czytanie: " + ex.Message); }
        }

        // Ctrl + C w poprzednim oknie; schowek zapamiętany i przywrócony (tekst, obraz albo pliki), z ponawianiem przy zajętym schowku
        async Task<string> Zaznaczony()
        {
            if (poprzednie == IntPtr.Zero) return null;
            var kl = new System.Text.StringBuilder(64); GetClassName(poprzednie, kl, 64);
            if (kl.ToString() == "ConsoleWindowClass" || kl.ToString() == "CASCADIA_HOSTING_WINDOW_CLASS") return null;   // w konsoli Ctrl + C przerywa program - tam tylko tekst pod myszą
            string staryTekst = null; System.Windows.Media.Imaging.BitmapSource staryObraz = null; System.Collections.Specialized.StringCollection stare = null;
            for (int i = 0; i < 5; i++)
                try
                {
                    if (Clipboard.ContainsText()) staryTekst = Clipboard.GetText(); else if (Clipboard.ContainsImage()) staryObraz = Clipboard.GetImage(); else if (Clipboard.ContainsFileDropList()) stare = Clipboard.GetFileDropList();
                    Clipboard.Clear(); break;
                }
                catch (COMException) { await Task.Delay(60); }
            SetForegroundWindow(poprzednie); await Task.Delay(150);
            foreach (byte k in new byte[] { 0x12, 0x10, 0x5B, 0x11 }) keybd_event(k, 0, 2, UIntPtr.Zero);   // puszczone Alt, Shift, Win, Ctrl (skrót mógł je trzymać)
            keybd_event(0x11, 0, 0, UIntPtr.Zero); keybd_event(0x43, 0, 0, UIntPtr.Zero); keybd_event(0x43, 0, 2, UIntPtr.Zero); keybd_event(0x11, 0, 2, UIntPtr.Zero);
            string t = null;
            for (int i = 0; i < 10 && string.IsNullOrEmpty(t); i++) { await Task.Delay(60); try { if (Clipboard.ContainsText()) t = Clipboard.GetText(); } catch (COMException) { } }
            for (int i = 0; i < 5; i++)
                try
                {
                    if (staryTekst != null) Clipboard.SetText(staryTekst); else if (staryObraz != null) Clipboard.SetImage(staryObraz); else if (stare != null) Clipboard.SetFileDropList(stare); else if (t != null) Clipboard.Clear();
                    break;
                }
                catch (COMException) { await Task.Delay(60); }
            return t;
        }

        // tekst pod myszą: akapit z pola tekstowego / strony, a gdy program go nie udostępnia - nazwa elementu (przycisk, pozycja listy); najwyżej 2 s
        static Task<string> PodMysza()
        {
            if (!GetCursorPos(out var p)) return Task.FromResult<string>(null);
            var zad = Task.Run(() =>
            {
                try
                {
                    var el = AutomationElement.FromPoint(new Point(p.X, p.Y)); if (el == null) return null;
                    if (el.TryGetCurrentPattern(TextPattern.Pattern, out var tp))
                    {
                        var r = ((TextPattern)tp).RangeFromPoint(new Point(p.X, p.Y)); r.ExpandToEnclosingUnit(TextUnit.Paragraph);
                        var t = r.GetText(5000); if (!string.IsNullOrWhiteSpace(t)) return t;
                    }
                    return el.Current.Name;
                }
                catch (Exception) { return null; }
            });
            return Task.WhenAny(zad, Task.Delay(2000)).ContinueWith(x => zad.IsCompleted ? zad.Result : null);
        }
    }
}
