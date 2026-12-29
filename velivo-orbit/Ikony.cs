using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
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
        // Małą ikonę Windows wkłada w środek dużego przezroczystego kwadratu z cienką obwódką i w kuli zostaje z niej drobinka (właściciel 2026-12-28: „popraw, zauważyłem to wcześniej”). Wtedy okładka gry ze Steam, a gdy jej nie ma, sam środek bez ramki
        internal static ImageSource Pobierz(Rzecz r) { var i = ZWindows(r); return BezRamki(i) is ImageSource s ? IkonaGry.Okladka(r.Otworz + " " + r.Cel) ?? s : i; }
        // null = ikona nie jest w ramce i zostaje, jaka była
        internal static ImageSource BezRamki(ImageSource i)
        {
            if (!(i is BitmapSource b) || b.PixelWidth != b.PixelHeight || b.PixelWidth < 64 || b.PixelWidth > 1024 || b.Format == PixelFormats.Bgr32) return null; int n = b.PixelWidth, brzeg = Math.Max(2, n / 32), x0 = n, y0 = n, x1 = -1, y1 = -1; var d = new byte[n * n * 4]; new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0).CopyPixels(d, n * 4, 0); byte A(int x, int y) => d[(y * n + x) * 4 + 3];
            // obwódka biegnie wzdłuż wszystkich czterech brzegów
            for (int bok = 0; bok < 4; bok++) { int jest = 0; for (int j = 0; j < n; j++) for (int g = 0; g < brzeg; g++) { int k = bok % 2 == 0 ? g : n - 1 - g; if ((bok < 2 ? A(k, j) : A(j, k)) >= 8) { jest++; break; } } if (jest < n * 0.7) return null; }
            for (int y = brzeg; y < n - brzeg; y++) for (int x = brzeg; x < n - brzeg; x++) if (A(x, y) > 20) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            int m = Math.Max(x1 - x0, y1 - y0) + 1; if (x1 < 0 || m < 8 || m > n * 0.6) return null; m += 2; int l = Math.Max(0, Math.Min(n - m, (x0 + x1 + 1 - m) / 2)), t = Math.Max(0, Math.Min(n - m, (y0 + y1 + 1 - m) / 2)); var s = new byte[m * m * 4]; for (int y = 0; y < m; y++) Buffer.BlockCopy(d, ((t + y) * n + l) * 4, s, y * m * 4, m * 4); var w = BitmapSource.Create(m, m, 96, 96, PixelFormats.Pbgra32, null, s, m * 4); w.Freeze(); return w;
        }
        static ImageSource ZWindows(Rzecz r)
        {
            string z = r.IkonaZ; if (z != null && Directory.Exists(z)) z = IkonaGry.Program(z, r.Nazwa);
            if (z != null) try { var i = Duza(z) ?? Mala(z); if (i != null) return i; } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotImplementedException) { }
            if (r.IkonaZ != null && IkonaGry.Okladka(r.Otworz + " " + r.Cel) is ImageSource o) return o; if (r.Otworz.Contains("://") && !r.Otworz.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || IkonaGry.Biala(r.Otworz)) return null;   // sam adres nie ma ikony, tylko białą kartkę; litera mówi więcej
            try { var i = Duza(r.Otworz); if (i != null) return i; } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotImplementedException || ex is EntryPointNotFoundException) { }
            foreach (var s in new[] { r.Otworz, r.Cel }) if (!string.IsNullOrEmpty(s) && s.Length > 2 && s[1] == ':') { var i = Mala(s); if (i != null) return i; }
            return null;   // zostaje litera
        }

        // 🖼 zdjęcie pokazuje samo siebie zamiast ikony: gotowa miniatura Windows, a gdy jej nie ma - odczyt z pliku. Miniatury nie idą na dysk (Windows ma swoje)
        static readonly ConditionalWeakTable<ImageSource, object> _miniatury = new ConditionalWeakTable<ImageSource, object>();
        internal static bool Miniatura(ImageSource i) => i != null && _miniatury.TryGetValue(i, out _);
        internal static ImageSource Zdjecie(Rzecz r)
        {
            if (r.Folder || r.Program) return null; string p = r.Otworz, e; if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && r.Cel != "") p = r.Cel; if (p.Length < 4 || p[1] != ':' && !p.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            try { e = Path.GetExtension(p).ToLowerInvariant(); } catch (ArgumentException) { return null; }
            if (Array.IndexOf(_zdjecia, e) < 0) return null; ImageSource i = null;
            try { i = Duza(p, 256, 8); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotImplementedException || ex is EntryPointNotFoundException) { }   // 8 = tylko miniatura, bez ikony
            try { if (i == null && ((int)File.GetAttributes(p) & 0x401000) == 0) i = Okno.Zdjecie(p, 320); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException || ex is COMException || ex is OverflowException) { }   // plik tylko w chmurze - nie ściągamy; uszkodzony - zwykła ikona
            if (i != null && Math.Max(i.Width, i.Height) >= 96) _miniatury.Add(i, null); return i;   // drobny obrazek (ikonka) zostaje mały i ostry
        }
        // klatka filmu, którą robi i pamięta Windows; null = nie zna tego formatu
        internal static ImageSource Klatka(string p) { try { return Duza(p, 256, 8); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotImplementedException || ex is EntryPointNotFoundException) { return null; } }
        internal static bool JestZdjeciem(string rozszerzenie) => Array.IndexOf(_zdjecia, rozszerzenie) >= 0;
        static readonly string[] _zdjecia = { ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif", ".avif" };

        static ImageSource Duza(string s, int px = Px, int co = 4)
        {
            if (s == "ms-settings:") s = @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
            if (SHCreateItemFromParsingName(s, IntPtr.Zero, typeof(IObraz).GUID, out var o) != 0 || o == null) return null;
            var bmp = IntPtr.Zero;
            try
            {
                if (((IObraz)o).GetImage(new Rozmiar { X = px, Y = px }, co, out bmp) != 0 || bmp == IntPtr.Zero) return null;   // 4 = ikona, nie miniatura pliku (miniatura filmu trwa długo)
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

        // Program, którego plik nie ma ikony (OpenOffice działa jako soffice.bin), dostawał od Windows białą kartkę (nagranie właściciela 2026-12-29). Swoją ikonę ma jednak jego okno
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint jak, uint ms, out IntPtr wynik); [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr KlasaOkna64(IntPtr h, int i); [DllImport("user32.dll", EntryPoint = "GetClassLongW")] static extern int KlasaOkna32(IntPtr h, int i);
        internal static ImageSource ZOkna(Rzecz r) => r.Id.StartsWith("okno:", StringComparison.Ordinal) && (!r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !IkonaGry.MaIkone(r.Cel)) ? ZOkna(Win.Otwarte().FirstOrDefault(h => Win.Program(h).Equals(r.Cel, StringComparison.OrdinalIgnoreCase))) : null;
        internal static ImageSource ZOkna(IntPtr h)
        {
            if (h == IntPtr.Zero) return null; var i = IntPtr.Zero; foreach (int jaka in new[] { 1, 2, 0 }) if (i == IntPtr.Zero) SendMessageTimeout(h, 0x7F, new IntPtr(jaka), IntPtr.Zero, 0x2, 300, out i);   // 0x7F = pytanie okna o ikonę: duża, mała od Windows, mała
            foreach (int gdzie in new[] { -14, -34 }) if (i == IntPtr.Zero) i = IntPtr.Size == 8 ? KlasaOkna64(h, gdzie) : new IntPtr(KlasaOkna32(h, gdzie)); if (i == IntPtr.Zero) return null;
            try { var b = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b; } catch (Exception ex) when (ex is ExternalException || ex is ArgumentException) { return null; }   // ikona należy do programu, więc jej nie zwalniamy
        }
        static ImageSource Mala(string s)
        {
            var p = new Plik(); if (SHGetFileInfo(s, 0, ref p, Marshal.SizeOf(typeof(Plik)), 0x100) == IntPtr.Zero || p.Ikona == IntPtr.Zero) return null;
            try { var i = Imaging.CreateBitmapSourceFromHIcon(p.Ikona, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); i.Freeze(); return i; } catch (Exception ex) when (ex is COMException || ex is ArgumentException) { return null; } finally { DestroyIcon(p.Ikona); }
        }
    }
}
