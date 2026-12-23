using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoPulpit
{
    // 🎨 prawdziwa ikona Windows w dużej rozdzielczości (ostra także na 4K), także dla programów ze sklepu, z przezroczystością
    static class Ikony
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IObraz { [PreserveSig] int GetImage(Rozmiar r, int fl, out IntPtr bmp); }
        [StructLayout(LayoutKind.Sequential)] struct Rozmiar { internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct Naglowek { internal int Size, Width, Height; internal short Planes, Bits; internal int Comp, SizeImage, Xp, Yp, Used, Imp; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Plik { internal IntPtr Ikona; internal int Nr; internal uint At; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Nazwa; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] internal string Typ; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string s, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string s, uint at, ref Plik i, int cb, uint fl);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, int od, int ile, byte[] b, ref Naglowek n, int uz);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        const int Px = 128;
        internal static ImageSource Pobierz(Rzecz r)
        {
            try { var i = Duza(r.Otworz); if (i != null) return i; } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotImplementedException || ex is EntryPointNotFoundException) { }
            foreach (var s in new[] { r.Otworz, r.Cel }) if (!string.IsNullOrEmpty(s) && s.Length > 2 && s[1] == ':') { var i = Mala(s); if (i != null) return i; }
            return null;   // zostaje litera
        }

        static ImageSource Duza(string s)
        {
            if (s == "ms-settings:") s = @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
            if (SHCreateItemFromParsingName(s, IntPtr.Zero, typeof(IObraz).GUID, out var o) != 0 || o == null) return null;
            var bmp = IntPtr.Zero;
            try
            {
                if (((IObraz)o).GetImage(new Rozmiar { X = Px, Y = Px }, 4, out bmp) != 0 || bmp == IntPtr.Zero) return null;   // 4 = ikona, nie miniatura pliku (miniatura filmu trwa długo)
                var n = new Naglowek { Size = 40 }; var dc = GetDC(IntPtr.Zero);
                try
                {
                    if (GetDIBits(dc, bmp, 0, 0, null, ref n, 0) == 0) return null;
                    int w = n.Width, h = Math.Abs(n.Height); if (w <= 0 || h <= 0 || w > 1024 || h > 1024) return null;
                    n = new Naglowek { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 }; var b = new byte[w * h * 4];
                    if (GetDIBits(dc, bmp, 0, h, b, ref n, 0) == 0) return null;
                    bool alfa = false; for (int k = 3; k < b.Length && !alfa; k += 4) alfa = b[k] != 0;   // stare ikony bez przezroczystości mają same zera
                    if (!alfa && Array.TrueForAll(b, x => x == 0)) return null;   // pusty obraz - zapasowa droga zamiast czarnego kwadratu
                    var i = BitmapSource.Create(w, h, 96, 96, alfa ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, b, w * 4); i.Freeze(); return i;
                }
                finally { ReleaseDC(IntPtr.Zero, dc); }
            }
            finally { if (bmp != IntPtr.Zero) DeleteObject(bmp); Marshal.ReleaseComObject(o); }
        }

        static ImageSource Mala(string s)
        {
            var p = new Plik(); if (SHGetFileInfo(s, 0, ref p, Marshal.SizeOf(typeof(Plik)), 0x100) == IntPtr.Zero || p.Ikona == IntPtr.Zero) return null;
            try { var i = Imaging.CreateBitmapSourceFromHIcon(p.Ikona, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); i.Freeze(); return i; } catch (Exception ex) when (ex is COMException || ex is ArgumentException) { return null; } finally { DestroyIcon(p.Ikona); }
        }
    }
}
