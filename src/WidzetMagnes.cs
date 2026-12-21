using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Velivo
{
    // 🧲 magnes widżetów Velivo (makieta dokumentacja/makieta-procesor-widzety-magnes.html): przy przeciąganiu widżet bliżej niż 16 px od innego widżetu Velivo
    // (także z innego programu: Monitor, Audio Balance, Procesor, Velivo) albo krawędzi ekranu / paska zadań doskakuje - obok (styk, równe góry) albo pod spodem
    // (styk, równe lewe krawędzie). Widżet oznaczony znacznikiem okna Windows „VelivoWidzet” - inne programy Velivo go znajdują.
    static class WidzetMagnes
    {
        const string Znak = "VelivoWidzet"; const double M = 16;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        // podłącza przeciąganie z magnesem; zapisz(left, top) po puszczeniu; dwuklik - opcjonalnie; pomin(e) = true - nie przeciągaj (np. klik z menu)
        internal static void Podlacz(Window w, Action<double, double> zapisz, Action dwuklik = null, Func<MouseButtonEventArgs, bool> pomin = null)
        {
            w.SourceInitialized += (a, e) => { try { SetProp(new WindowInteropHelper(w).Handle, Znak, (IntPtr)1); } catch (Exception) { } };
            w.Closed += (a, e) => { try { RemoveProp(new WindowInteropHelper(w).Handle, Znak); } catch (Exception) { } };
            Point chw = default; bool ciagnie = false;
            w.MouseLeftButtonDown += (a, e) =>
            {
                if (pomin != null && pomin(e)) return;
                if (e.ClickCount == 2) { dwuklik?.Invoke(); return; }
                var c = Kursor(w); chw = new Point(c.X - w.Left, c.Y - w.Top); ciagnie = w.CaptureMouse(); e.Handled = ciagnie;
            };
            w.MouseMove += (a, e) => { if (!ciagnie) return; var c = Kursor(w); var q = Magnes(w, c.X - chw.X, c.Y - chw.Y); w.Left = q.X; w.Top = q.Y; };
            w.MouseLeftButtonUp += (a, e) => { if (!ciagnie) return; ciagnie = false; w.ReleaseMouseCapture(); zapisz?.Invoke(w.Left, w.Top); };
            w.LostMouseCapture += (a, e) => { if (ciagnie) { ciagnie = false; zapisz?.Invoke(w.Left, w.Top); } };
        }

        // kursor w jednostkach WPF (powiększenie ekranu Windows)
        static Matrix Dip(Visual v) { var s = PresentationSource.FromVisual(v); return s?.CompositionTarget != null ? s.CompositionTarget.TransformFromDevice : Matrix.Identity; }
        static Point Kursor(Window w) { GetCursorPos(out var p); return Dip(w).Transform(new Point(p.X, p.Y)); }

        // inne widoczne widżety Velivo (wszystkie programy) - prostokąty w jednostkach WPF
        static List<Rect> Inne(Window w)
        {
            var l = new List<Rect>(); var ja = new WindowInteropHelper(w).Handle; var m = Dip(w);
            EnumWindows((h, p) =>
            {
                if (h != ja && IsWindowVisible(h) && GetProp(h, Znak) != IntPtr.Zero && GetWindowRect(h, out var r))
                    l.Add(new Rect(m.Transform(new Point(r.L, r.T)), m.Transform(new Point(r.R, r.B))));
                return true;
            }, IntPtr.Zero);
            return l;
        }

        static Point Magnes(Window w, double l, double t)
        {
            double ww = w.ActualWidth, hh = w.ActualHeight, bl = M + 1, bt = M + 1, nl = l, nt = t;
            void X(double cel, double obecna) { var d = Math.Abs(cel - obecna); if (d < bl) { bl = d; nl = l + cel - obecna; } }
            void Y(double cel, double obecna) { var d = Math.Abs(cel - obecna); if (d < bt) { bt = d; nt = t + cel - obecna; } }
            var wa = SystemParameters.WorkArea;
            X(wa.Left, l); X(wa.Right, l + ww); Y(wa.Top, t); Y(wa.Bottom, t + hh);   // krawędzie ekranu i pasek zadań
            foreach (var o in Inne(w))
            {
                bool obok = t < o.Bottom + M && t + hh > o.Top - M, nadPod = l < o.Right + M && l + ww > o.Left - M;
                if (obok) { X(o.Right, l); X(o.Left, l + ww); if (Math.Abs(l - o.Right) < M || Math.Abs(l + ww - o.Left) < M) Y(o.Top, t); }   // obok: styk i równe góry
                if (nadPod) { Y(o.Bottom, t); Y(o.Top, t + hh); if (Math.Abs(t - o.Bottom) < M || Math.Abs(t + hh - o.Top) < M) X(o.Left, l); }   // pod / nad: styk i równe lewe krawędzie
            }
            return new Point(nl, nt);
        }
    }
}
