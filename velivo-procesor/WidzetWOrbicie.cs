using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace VelivoProcesor
{
    // 🧩 miejsce na widżety w Velivo Orbit: Procesor działa zwykle jako administrator, a wtedy Windows nie pozwala zwykłemu programowi ruszać jego okien. Widżet przyjmuje więc od Orbita dwa polecenia i sam staje na miejscu:
    // „VelivoWidzetMiejsce” (x, y w punktach ekranu) i „VelivoWidzetWierzch” (1 = na wierzchu, 2 = zwyczajnie). Znacznik okna o tej samej nazwie mówi Orbitowi, że widżet to umie
    static class WidzetWOrbicie
    {
        const string Miejsce = "VelivoWidzetMiejsce", Wierzch = "VelivoWidzetWierzch";
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint m, uint co, IntPtr s);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint f);

        internal static void Podlacz(Window w)
        {
            w.SourceInitialized += (a, e) =>
            {
                var h = new WindowInteropHelper(w).Handle; uint m = RegisterWindowMessage(Miejsce), n = RegisterWindowMessage(Wierzch); ChangeWindowMessageFilterEx(h, m, 1, IntPtr.Zero); ChangeWindowMessageFilterEx(h, n, 1, IntPtr.Zero);
                HwndSource.FromHwnd(h).AddHook((IntPtr o, int co, IntPtr x, IntPtr y, ref bool ok) =>
                {
                    if (co == (int)m && m != 0) { ok = true; SetWindowPos(o, IntPtr.Zero, (int)x.ToInt64(), (int)y.ToInt64(), 0, 0, 0x1 | 0x4 | 0x10); }
                    else if (co == (int)n && n != 0) { ok = true; SetWindowPos(o, new IntPtr(x.ToInt64() == 1 ? -1 : -2), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
                    return IntPtr.Zero;
                });
                SetProp(h, Miejsce, (IntPtr)1);
            };
            w.Closed += (a, e) => RemoveProp(new WindowInteropHelper(w).Handle, Miejsce);
        }
    }
}
